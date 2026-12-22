using CognitiveSupport;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Mutation.Ui.Core;
using NAudio.Wave;
using System;
using XamlRectangle = Microsoft.UI.Xaml.Shapes.Rectangle;

namespace Mutation.Ui.Services;

internal sealed class MicrophoneVisualizationController : IDisposable
{
	private const int WaveformSampleRate = 16_000;
	private const int WaveformWindowMilliseconds = 40;
	private const int WaveformWindowSampleCount = WaveformSampleRate * WaveformWindowMilliseconds / 1_000;
	private const double WaveformFrameIntervalMilliseconds = 1_000.0 / 30.0;
	private const int WaveformBufferMilliseconds = 15;

	private readonly DispatcherQueue _dispatcherQueue;
	private readonly AudioDeviceManager _audioDeviceManager;
	private readonly Settings _settings;
	private readonly ISettingsManager _settingsManager;
	private readonly Grid _levelBars;
	private readonly XamlRectangle[] _bars = new XamlRectangle[39];
	private readonly TextBlock? _offLabel;
	private readonly XamlRectangle? _pulseOverlay;
	private readonly Action<string, string, InfoBarSeverity> _showStatus;

	private readonly WaveformRenderGate _waveformRenderGate = new();
	private readonly SingleTimerSlot<DispatcherQueueTimer> _waveformTimer;

	// Guards the capture handle and the epoch that decides which start owns it.
	// Capture transitions now arrive from two directions — the UI thread (startup,
	// the visualization toggle, window close) and the background switch worker
	// (issue #267) — so the handle can no longer be a plain field. Held for field
	// access only, never across a device call: a background start blocked on a
	// wedged waveInOpen must not be able to stall a UI-thread caller that takes it.
	private readonly object _captureSync = new();
	private WaveIn? _waveformCapture;
	// Bumped by every start and stop. A start that finds its epoch superseded while
	// it was opening the device closes the handle it just opened rather than
	// publishing it — otherwise a switch that lands after a stop leaves a capture
	// running that nothing owns, and the microphone stays live with no way to
	// release it.
	private int _captureEpoch;
	// Set by Dispose, cleared by Initialize. Separate from the epoch because Dispose
	// also tears down _samples: a start that read _samples just before Dispose ran
	// would otherwise claim a *newer* epoch and publish a handle into a controller
	// that has already been shut down.
	private bool _captureDisposed;


	// Null until Initialize() runs, and again after Dispose() — the capture callback and the
	// render tick both check it rather than inspecting array lengths.
	private WaveformSampleBuffer? _samples;
	private double _waveformPeak;
	private double _waveformRms;
	private double _waveformPulse;

	private bool VisualizationEnabled => _settings.AudioSettings?.EnableMicrophoneVisualization != false;

	public MicrophoneVisualizationController(
		DispatcherQueue dispatcherQueue,
		AudioDeviceManager audioDeviceManager,
		Settings settings,
		ISettingsManager settingsManager,
		Grid levelBars,
		TextBlock? offLabel,
		XamlRectangle? pulseOverlay,
		Action<string, string, InfoBarSeverity> showStatus)
	{
		_dispatcherQueue = dispatcherQueue ?? throw new ArgumentNullException(nameof(dispatcherQueue));
		_audioDeviceManager = audioDeviceManager ?? throw new ArgumentNullException(nameof(audioDeviceManager));
		_settings = settings ?? throw new ArgumentNullException(nameof(settings));
		_settingsManager = settingsManager ?? throw new ArgumentNullException(nameof(settingsManager));
		_levelBars = levelBars ?? throw new ArgumentNullException(nameof(levelBars));
		_offLabel = offLabel;
		_pulseOverlay = pulseOverlay;
		_showStatus = showStatus ?? throw new ArgumentNullException(nameof(showStatus));

		// Initialize() runs again on every Settings-dialog save; the slot guarantees
		// the previous frame timer is stopped and unwired before the next is created,
		// so the saves cannot stack up 30 FPS timers on the UI thread (issue #231).
		_waveformTimer = new SingleTimerSlot<DispatcherQueueTimer>(
			create: () =>
			{
				var timer = _dispatcherQueue.CreateTimer();
				timer.Interval = TimeSpan.FromMilliseconds(WaveformFrameIntervalMilliseconds);
				timer.Tick += WaveformTimer_Tick;
				return timer;
			},
			start: timer => timer.Start(),
			stop: timer =>
			{
				timer.Tick -= WaveformTimer_Tick;
				timer.Stop();
			});
	}

	public void Initialize()
	{
		// Re-opens the controller after a Dispose that was really an "off" switch
		// (ApplyEnabledStateFromSettings), so capture can be published again.
		lock (_captureSync)
			_captureDisposed = false;

		_samples = new WaveformSampleBuffer(WaveformWindowSampleCount);

		if (_levelBars.Children.Count == 0)
		{
			for (int i = 0; i < _bars.Length; i++)
			{
				_levelBars.ColumnDefinitions.Add(new ColumnDefinition());
				var bar = new XamlRectangle
				{
					Height = 3,
					MaxWidth = 10,
					Margin = new Thickness(2, 0, 2, 0),
					RadiusX = 4,
					RadiusY = 4,
					VerticalAlignment = VerticalAlignment.Bottom
				};
				bar.Fill = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["PrimaryBrush"];
				Grid.SetColumn(bar, i);
				_levelBars.Children.Add(bar);
				_bars[i] = bar;
			}
		}
		foreach (var bar in _bars)
			bar.Height = 3;
		_levelBars.Visibility = VisualizationEnabled ? Visibility.Visible : Visibility.Collapsed;
		if (_offLabel != null)
			_offLabel.Visibility = VisualizationEnabled ? Visibility.Collapsed : Visibility.Visible;

		_waveformTimer.Restart();
	}

	/// <summary>
	/// Opens capture on the currently-selected device. Safe to call from the
	/// background switch worker as well as the UI thread: everything it touches is
	/// either thread-safe on its own (the sample ring, the render gate) or published
	/// under <c>_captureSync</c>, and the status messages it raises are marshalled
	/// back to the UI thread.
	/// </summary>
	public void StartCapture()
	{
		// Taken once into a local rather than re-read further down: this method blocks
		// on the device in between, and a Dispose on the UI thread nulls the field
		// while it does. Re-reading it would throw, and the switch coordinator would
		// dress that up as "could not switch to this microphone" — a failure message
		// about a device that was fine, for a visualization the user had just switched
		// off.
		var samples = _samples;
		if (samples is null)
			return;

		int epoch;
		WaveIn? superseded;
		lock (_captureSync)
		{
			if (_captureDisposed)
				return;

			epoch = ++_captureEpoch;
			superseded = _waveformCapture;
			_waveformCapture = null;
		}

		// Outside the lock: closing a handle is a winmm call into the driver and is
		// exactly the kind of work that must never be held over a lock the UI thread
		// can take.
		CloseCapture(superseded);

		samples.Reset();

		// Render the reset-to-flat state once even before the first samples arrive.
		_waveformRenderGate.MarkDataArrived();

		int deviceIndex = _audioDeviceManager.MicrophoneDeviceIndex;
		if (deviceIndex < 0)
		{
			_dispatcherQueue.TryEnqueue(() =>
				_showStatus("Microphone", "Unable to start waveform monitor (device not resolved)", InfoBarSeverity.Warning));
			return;
		}

		WaveIn? capture = null;
		try
		{
			capture = new WaveIn
			{
				DeviceNumber = deviceIndex,
				WaveFormat = new WaveFormat(WaveformSampleRate, 16, 1),
				BufferMilliseconds = WaveformBufferMilliseconds
			};
			capture.DataAvailable += OnWaveformDataAvailable;
			capture.StartRecording();
		}
		catch (Exception ex)
		{
			CloseCapture(capture);
			_dispatcherQueue.TryEnqueue(() =>
				_showStatus("Microphone", $"Unable to monitor audio: {ex.Message}", InfoBarSeverity.Error));
			return;
		}

		bool stillCurrent;
		lock (_captureSync)
		{
			stillCurrent = !_captureDisposed && _captureEpoch == epoch;
			if (stillCurrent)
				_waveformCapture = capture;
		}

		// Someone stopped, disposed, or started a newer capture while this one was
		// opening. Release the handle here rather than leave the microphone live with
		// nothing holding a reference to close it.
		if (!stillCurrent)
			CloseCapture(capture);
	}

	public void RestartCapture()
	{
		StopCapture();
		StartCapture();
	}

	/// <summary>
	/// Releases capture. Callable from either thread; see <see cref="StartCapture"/>.
	/// </summary>
	public void StopCapture()
	{
		WaveIn? capture;
		lock (_captureSync)
		{
			// Bumped even when there is no handle to close: a start that is mid-
			// waveInOpen right now has to learn that its result is no longer wanted.
			_captureEpoch++;
			capture = _waveformCapture;
			_waveformCapture = null;
		}

		CloseCapture(capture);
	}

	// Shuts a capture handle down and releases it, treating any failure as nothing to
	// act on — the handle is being abandoned either way, and a throw from the teardown
	// of the device being replaced must not be reported as a failure to switch to the
	// new one.
	private void CloseCapture(WaveIn? capture)
	{
		if (capture is null)
			return;

		try
		{
			capture.DataAvailable -= OnWaveformDataAvailable;
			capture.StopRecording();
		}
		catch
		{
			// Ignore failures that occur while shutting down capture.
		}

		// Disposed even when stopping threw, so a device that faults on the way down
		// does not leak its handle.
		try
		{
			capture.Dispose();
		}
		catch
		{
			// Ignore failures that occur while shutting down capture.
		}
	}

	// Sets the visualization to a specific on/off state, persists it, and applies it.
	// Driven by the in-place ToggleButton (IsChecked), whose two-state value is the
	// authority — unlike a stateless flip, this keeps the setting in lockstep with
	// the control even if the two ever diverged. No-ops when already in that state.
	public void SetEnabled(bool enabled)
	{
		if (_settings.AudioSettings == null)
			return;

		if (_settings.AudioSettings.EnableMicrophoneVisualization == enabled)
			return;

		_settings.AudioSettings.EnableMicrophoneVisualization = enabled;
		_settingsManager.SaveSettingsToFile(_settings);
		ApplyEnabledStateFromSettings();
	}

	// Applies the EnableMicrophoneVisualization flag from _settings without writing it back.
	// Used by the Settings dialog post-save pipeline so a toggle change in the dialog takes
	// effect immediately without re-toggling.
	public void ApplyEnabledStateFromSettings()
	{
		bool enabled = _settings.AudioSettings?.EnableMicrophoneVisualization ?? true;
		if (enabled)
		{
			Initialize();
			StartCapture();
		}
		else
		{
			Dispose();
			_levelBars.Visibility = Visibility.Collapsed;
			if (_offLabel != null)
				_offLabel.Visibility = Visibility.Visible;
		}
	}

	public void Dispose()
	{
		// Set before the stop, so a start already running on the switch worker cannot
		// slip a freshly-opened handle past the epoch check and leave the microphone
		// live after the window has closed.
		lock (_captureSync)
			_captureDisposed = true;

		StopCapture();

		_waveformTimer.Stop();

		_samples = null;
	}

	private void WaveformTimer_Tick(DispatcherQueueTimer sender, object args)
	{
		if (!VisualizationEnabled || !_waveformRenderGate.ConsumeShouldRender() || _samples is null)
			return;

		int validSamples = _samples.Snapshot();
		var levels = WaveformSampleBuffer.MeasureLevels(_samples.RenderBuffer, validSamples);
		_waveformRms = levels.Rms;
		_waveformPeak = levels.Peak;

		double height = Math.Max(3, _levelBars.ActualHeight);
		for (int i = 0; i < _bars.Length; i++)
		{
			int start = i * _samples.RenderBuffer.Length / _bars.Length;
			int end = (i + 1) * _samples.RenderBuffer.Length / _bars.Length;
			double peak = 0;
			for (int sample = start; sample < end; sample++)
				peak = Math.Max(peak, Math.Abs(_samples.RenderBuffer[sample]));
			_bars[i].Height = Math.Max(3, Math.Min(height, height * peak));
		}

		_waveformPulse = Math.Max(_waveformPulse * 0.85, Math.Min(1.0, levels.Peak));
		if (_pulseOverlay != null)
			_pulseOverlay.Opacity = _waveformPulse * 0.35;
	}

	private void OnWaveformDataAvailable(object? sender, WaveInEventArgs e)
	{
		// One read into a local, for the same reason as StartCapture: this runs on the
		// capture device's own thread, and Dispose can null the field between a
		// null-check and a use of it.
		var samples = _samples;
		if (samples is null || samples.Write(e.Buffer, e.BytesRecorded) == 0)
			return;

		// New samples are in the ring buffer — let the next render tick draw them.
		_waveformRenderGate.MarkDataArrived();
	}
}
