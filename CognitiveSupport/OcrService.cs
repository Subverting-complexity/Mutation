using CognitiveSupport.Extensions;
using Azure;
using Azure.AI.Vision.ImageAnalysis;
using Azure.Core.Pipeline;
using Polly;
using Polly.Timeout;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CognitiveSupport;

public class OcrService : IOcrService, IDisposable
{
        private const int MinimumImageWidth = 50;
        private const int MinimumImageHeight = 50;
        private const int MaxTimeoutSeconds = 60;

        private string SubscriptionKey { get; }
        private string Endpoint { get; }
        private ImageAnalysisClient ImageAnalysisClient { get; }
        private readonly int _timeoutSeconds;
	private readonly TimeProvider _timeProvider;
	private readonly Action<int> _announceAttempt;
	// Holds no call state, so one pipeline serves every read, concurrent or not. Built per
	// instance rather than shared statically only so the clock behind it can be replaced;
	// the app makes one of these, so that costs nothing.
	private readonly ResiliencePipeline _retryPipeline;
	private static RequestRateLimiter SharedRateLimiter = new(20, TimeSpan.FromMinutes(1));

	/// <param name="imageAnalysisClient">
	/// Test seam only; null in production, where the client is built from the endpoint and
	/// key above. Substituting one is what lets a test drive a read to completion — and so
	/// exercise the retry ladder around it — without an Azure account, the way
	/// <see cref="AnthropicLlmService"/>'s injected HttpClient already allows (issue #311).
	/// </param>
	/// <param name="timeProvider">
	/// Test seam only; null in production. Drives both the retry backoff and each
	/// attempt's deadline, so a test can read back the waits that were armed instead of
	/// sitting through them.
	/// </param>
	/// <param name="announceAttempt">
	/// Test seam only; null in production, where it beeps. Substituting it is what lets a
	/// test assert the attempt number the listener is told about — and, just as usefully,
	/// keeps a suite that drives real retries from playing sounds at whoever ran it.
	/// </param>
	public OcrService(
		string? subscriptionKey,
		string? endpoint,
		int timeoutSeconds = 30,
		ImageAnalysisClient? imageAnalysisClient = null,
		TimeProvider? timeProvider = null,
		Action<int>? announceAttempt = null)
	{
		SubscriptionKey = subscriptionKey ?? throw new ArgumentNullException(nameof(subscriptionKey));
		Endpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
		ImageAnalysisClient = imageAnalysisClient ?? CreateImageAnalysisClient(Endpoint, SubscriptionKey);
		_timeoutSeconds = Math.Max(1, Math.Min(timeoutSeconds, MaxTimeoutSeconds));
		_timeProvider = timeProvider ?? TimeProvider.System;
		_announceAttempt = announceAttempt ?? (attempt => this.Beep(attempt));
		_retryPipeline = TransientRetry.Pipeline(
			retryCount: 3,
			TransientRetry.Transient()
				.Handle<RequestFailedException>(ex => ex.Status == 429 || ex.Status >= 500),
			timeProvider);
	}

	public Task<string> ExtractText(
		OcrReadingOrder ocrReadingOrder,
		Stream imageStream,
		CancellationToken overallCancellationToken)
	{
		return Read(ocrReadingOrder, imageStream, overallCancellationToken);
	}

	// The shared transport races IPv6 and IPv4 and drops stale connections after a network
	// change (issue #471). Its client has no timeout of its own, as Azure's default one does
	// not: Azure's pipeline and this service's per-attempt deadlines decide.
	private static ImageAnalysisClient CreateImageAnalysisClient(string endpoint, string key) =>
		 new(new Uri(endpoint), new AzureKeyCredential(key), new ImageAnalysisClientOptions
		 {
			 Transport = new HttpClientTransport(SharedHttp.CreateClient()),
		 });

	/// <summary>
	/// How long attempt <paramref name="attempt"/> waits: the configured timeout multiplied
	/// by the attempt number, never more than <see cref="MaxTimeoutSeconds"/>.
	/// <para>
	/// The multiplication is the shape all five retrying services share, and it is here for
	/// the reason it is there: the first call after a reboot pays for DNS, TLS and JIT warmup
	/// all at once, and three more attempts of exactly the same length are no likelier to fit
	/// than the first was. This one used to arm every attempt with the same flat value, which
	/// issue #311 assumed was already false and issue #315 settled.
	/// </para>
	/// <para>
	/// The ceiling is what keeps that from running away. It is a cap on each attempt rather
	/// than on the first, so an OCR batch — many reads against a 20-a-minute limit — cannot
	/// have one wedged image hold it up for longer and longer: with the default 30 seconds
	/// the ladder is 30, 60, 60, 60, so the worst case is three and a half minutes rather
	/// than the five an uncapped 30/60/90/120 would cost.
	/// </para>
	/// </summary>
	private TimeSpan GetPerRequestTimeout(int attempt) =>
		TimeSpan.FromSeconds(Math.Clamp((long)_timeoutSeconds * Math.Max(1, attempt), 1, MaxTimeoutSeconds));

	/// <summary>
	/// Arms this attempt's deadline. It is its own source rather than a <c>CancelAfter</c>
	/// on the linked one because <see cref="CancellationTokenSource"/> accepts a
	/// <see cref="TimeProvider"/> only in its constructor, and routing the deadline through
	/// the injected clock is what lets a test read the deadline back. The caller links it
	/// to the overall token and disposes both.
	/// </summary>
	private CancellationTokenSource CreatePerRequestDeadline(int attempt) =>
		new(GetPerRequestTimeout(attempt), _timeProvider);


	private async Task<string> ExecuteReadInternal(
		OcrReadingOrder ocrReadingOrder,
		Stream imageStream,
		int attempt,
		CancellationToken overallCancellationToken)
	{
		// The default announcer swallows the first, non-retry attempt itself and beeps
		// once per attempt after that; every attempt is reported here regardless.
		_announceAttempt(attempt);

		imageStream.Seek(0, SeekOrigin.Begin);

		return await ReadInternal(ocrReadingOrder, imageStream, attempt, overallCancellationToken).ConfigureAwait(false);
	}


	private async Task<string> Read(
		OcrReadingOrder ocrReadingOrder,
		Stream imageStream,
		CancellationToken overallCancellationToken)
	{
		// Buffer the stream into a byte array so we can create a new stream for each retry
		byte[] imageBytes = BufferImage(imageStream);

		return await _retryPipeline.ExecuteWithAttemptAsync(
			async (attempt, overallToken) =>
			{
				var ms = new MemoryStream(imageBytes, writable: false);
				return await ExecuteReadInternal(ocrReadingOrder, ms, attempt, overallToken).ConfigureAwait(false);
			},
			overallCancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Copies the image into a byte array that holds exactly the image and nothing else.
	/// A <see cref="MemoryStream"/>'s backing array is its <em>capacity</em> buffer, so the
	/// segment's Offset and Count have to be honoured: uploading the raw array would POST
	/// the unused tail as image payload, and would send the wrong region entirely for a
	/// stream built over a slice of a larger array (issue #239).
	/// </summary>
	private static byte[] BufferImage(Stream imageStream)
	{
		if (imageStream is MemoryStream ms && ms.TryGetBuffer(out ArraySegment<byte> buffer) && buffer.Array != null)
			return buffer.ToArray();

		using var tempMs = new MemoryStream();
		imageStream.Seek(0, SeekOrigin.Begin);
		imageStream.CopyTo(tempMs);
		return tempMs.ToArray();
	}

        private Stream EnsureMinimumImageSize(Stream imageStream)
        {
                if (!imageStream.CanSeek)
                        return imageStream;

                imageStream.Seek(0, SeekOrigin.Begin);

                try
                {
                        using var image = Image.FromStream(imageStream);

                        if (image.Width >= MinimumImageWidth && image.Height >= MinimumImageHeight)
                        {
                                imageStream.Seek(0, SeekOrigin.Begin);
                                return imageStream;
                        }

                        int newWidth = Math.Max(MinimumImageWidth, image.Width);
                        int newHeight = Math.Max(MinimumImageHeight, image.Height);

                        using var paddedImage = new Bitmap(newWidth, newHeight);
                        using (var graphics = Graphics.FromImage(paddedImage))
                        {
                                graphics.Clear(Color.White);
                                int offsetX = (newWidth - image.Width) / 2;
                                int offsetY = (newHeight - image.Height) / 2;
                                graphics.DrawImage(image, offsetX, offsetY);
                        }

                        var paddedStream = new MemoryStream();
                        paddedImage.Save(paddedStream, ImageFormat.Png);
                        paddedStream.Seek(0, SeekOrigin.Begin);

                        return paddedStream;
                }
                catch (Exception ex) when (ex is ArgumentException or ExternalException or OutOfMemoryException or InvalidOperationException)
                {
                        imageStream.Seek(0, SeekOrigin.Begin);
                        return imageStream;
                }
        }

	public static OcrRequestWindowState GetSharedRequestWindowState()
	{
		return SharedRateLimiter.GetSnapshot();
	}

	private async Task<string> ReadInternal(
		OcrReadingOrder ocrReadingOrder,
		Stream imageStream,
		int attempt,
		CancellationToken overallCancellationToken)
	{
		imageStream = EnsureMinimumImageSize(imageStream);

		await SharedRateLimiter.WaitAsync(overallCancellationToken).ConfigureAwait(false);

		using var deadline = CreatePerRequestDeadline(attempt);
		using var requestCts = CancellationTokenSource.CreateLinkedTokenSource(overallCancellationToken, deadline.Token);

		var binaryData = BinaryData.FromStream(imageStream);

		ImageAnalysisResult result = await ImageAnalysisClient.AnalyzeAsync(
			binaryData,
			VisualFeatures.Read,
			new ImageAnalysisOptions { },
			cancellationToken: requestCts.Token)
			.ConfigureAwait(false);

		return ExtractTextFromResults(result, ocrReadingOrder);
	}

        // Azure Image Analysis 4.0 exposes no reading-order request option, so the order is
        // applied here to the recognised lines. See OcrReadingOrderSorter (issue #217).
        private static string ExtractTextFromResults(ImageAnalysisResult result, OcrReadingOrder ocrReadingOrder)
        {
                var lines = FlattenLines(result);
                return OcrReadingOrderSorter.ToText(OcrReadingOrderSorter.Sort(lines, ocrReadingOrder));
        }

        private static IReadOnlyList<OcrTextLine> FlattenLines(ImageAnalysisResult result)
        {
                var lines = new List<OcrTextLine>();

                if (result.Read?.Blocks != null)
                {
                        foreach (var block in result.Read.Blocks)
                        {
                                foreach (var line in block.Lines)
                                {
                                        lines.Add(ToTextLine(line));
                                }
                        }
                }

                return lines;
        }

        private static OcrTextLine ToTextLine(DetectedTextLine line)
        {
                var polygon = line.BoundingPolygon;
                if (polygon is null || polygon.Count == 0)
                        return new OcrTextLine(line.Text, 0, 0, 0, 0);

                double left = polygon.Min(p => (double)p.X);
                double top = polygon.Min(p => (double)p.Y);
                double right = polygon.Max(p => (double)p.X);
                double bottom = polygon.Max(p => (double)p.Y);
                return new OcrTextLine(line.Text, left, top, right, bottom);
        }

        public void Dispose()
        {
                // ImageAnalysisClient does not implement IDisposable
        }

		public readonly record struct OcrRequestWindowState(
		int Limit,
		TimeSpan WindowLength,
		int RequestsInWindow,
		long TotalRequestsGranted,
		DateTimeOffset? LastRequestUtc,
		TimeSpan TimeUntilWindowReset);

		private sealed class RequestRateLimiter
		{
			private readonly int _limit;
			private readonly TimeSpan _window;
			private readonly Queue<DateTime> _timestamps = new();
			private readonly object _sync = new();
			private long _totalGranted;
			private DateTime? _lastGrantedUtc;

			public RequestRateLimiter(int limit, TimeSpan window)
			{
				_limit = limit;
				_window = window;
			}

			/// <summary>
		/// Waits asynchronously until a request slot is available within the rate limit window.
		/// Note: This uses a lock-based pattern which is safe here because the lock is only held
		/// for brief synchronous operations (queue manipulation), and all async work (Task.Delay)
		/// occurs outside the lock.
		/// </summary>
		public async Task WaitAsync(CancellationToken token)
			{
				while (true)
				{
					token.ThrowIfCancellationRequested();
					TimeSpan delay = TimeSpan.Zero;

					lock (_sync)
					{
						var now = DateTime.UtcNow;
						RemoveExpired(now);

						if (_timestamps.Count < _limit)
						{
							_timestamps.Enqueue(now);
							_totalGranted++;
							_lastGrantedUtc = now;
							return;
						}

						var oldest = _timestamps.Peek();
						delay = _window - (now - oldest);
						if (delay < TimeSpan.Zero)
						{
							delay = TimeSpan.Zero;
						}
					}

					if (delay > TimeSpan.Zero)
					{
						await Task.Delay(delay, token).ConfigureAwait(false);
					}
				}
			}

			public OcrRequestWindowState GetSnapshot()
			{
				lock (_sync)
				{
					var now = DateTime.UtcNow;
					RemoveExpired(now);

					TimeSpan timeUntilReset = TimeSpan.Zero;
					if (_timestamps.Count > 0)
					{
						var oldest = _timestamps.Peek();
						timeUntilReset = _window - (now - oldest);
						if (timeUntilReset < TimeSpan.Zero)
						{
							timeUntilReset = TimeSpan.Zero;
						}
					}

					DateTimeOffset? lastRequest = _lastGrantedUtc.HasValue
					? new DateTimeOffset(DateTime.SpecifyKind(_lastGrantedUtc.Value, DateTimeKind.Utc))
					: null;

					return new OcrRequestWindowState(
					_limit,
					_window,
					_timestamps.Count,
					_totalGranted,
					lastRequest,
					timeUntilReset);
				}
			}

			private void RemoveExpired(DateTime now)
			{
				while (_timestamps.Count > 0 && now - _timestamps.Peek() >= _window)
				{
					_timestamps.Dequeue();
				}
			}

			// Not dead code: the test suite invokes this reflectively to clear the shared
			// static limiter between runs, which is the only way one test's requests can
			// be kept out of the next one's window. Flagged as unused by issue #239's
			// notes; it is reachable, so it stays.
			private void Reset()
			{
				lock (_sync)
				{
					_timestamps.Clear();
					_totalGranted = 0;
					_lastGrantedUtc = null;
				}
			}
		}
}
