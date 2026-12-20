using System;
using System.Collections.ObjectModel;
using System.Linq;
using CognitiveSupport;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Mutation.Ui.Core.VoiceSettings;
using Mutation.Ui.Views.SettingsUi.Controls;

namespace Mutation.Ui.Views.SettingsUi.Pages;

public sealed partial class LlmSettingsPage : UserControl
{
	private readonly Settings _settings;
	private bool _suppressEvents;

	public ObservableCollection<LlmModelEntry> ModelEntries { get; } = new();

	public LlmSettingsPage(Settings settings)
	{
		_settings = settings;
		InitializeComponent();
		LoadValues();
	}

	private void LoadValues()
	{
		_suppressEvents = true;
		try
		{
			var llm = _settings.LlmSettings ??= new LlmSettings();
			NbTimeout.Value = llm.TimeoutSeconds > 0 ? llm.TimeoutSeconds : SettingsDefaults.Llm.TimeoutSeconds;
			NbRetryCount.Value = llm.RetryCount >= 0 ? llm.RetryCount : SettingsDefaults.Llm.RetryCount;

			ModelEntries.Clear();
			foreach (var model in llm.Models)
				ModelEntries.Add(new LlmModelEntry(model));
		}
		finally { _suppressEvents = false; }

		FillSettingsCommandModels();
	}

	/// <summary>
	/// Fills the <b>Voice settings command model</b> box with the configured models and selects the
	/// one the voice settings command will use (issue #478). A saved name that is no longer
	/// configured shows the default model, because that is what the command falls back to.
	/// The saved value is not changed here; only a choice the user makes changes it.
	/// </summary>
	private void FillSettingsCommandModels()
	{
		_suppressEvents = true;
		try
		{
			var llm = _settings.LlmSettings ??= new LlmSettings();
			var options = VoiceSettingsModelChoice.Options(llm).Select(name => new VoiceSettingsModelOption(name)).ToList();
			string inUse = VoiceSettingsModelChoice.Resolve(llm);

			CmbSettingsCommandModel.ItemsSource = options;
			CmbSettingsCommandModel.SelectedItem = options.FirstOrDefault(o => string.Equals(o.Name, inUse, StringComparison.Ordinal))
				?? options.FirstOrDefault();
		}
		finally { _suppressEvents = false; }
	}

	private void CmbSettingsCommandModel_GotFocus(object sender, RoutedEventArgs e)
	{
		// Only when the names changed, so a screen reader is not sent a new list each time
		// focus returns from the open drop-down.
		var current = (CmbSettingsCommandModel.ItemsSource as System.Collections.Generic.IEnumerable<VoiceSettingsModelOption>)?.Select(o => o.Name);
		var fresh = VoiceSettingsModelChoice.Options(_settings.LlmSettings);
		if (current is null || !current.SequenceEqual(fresh, StringComparer.Ordinal))
			FillSettingsCommandModels();
	}

	private void CmbSettingsCommandModel_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_suppressEvents) return;
		if (CmbSettingsCommandModel.SelectedItem is not VoiceSettingsModelOption option) return;
		(_settings.LlmSettings ??= new LlmSettings()).SettingsCommandModelName = option.Name;
	}

	private void BtnAddModel_Click(object sender, RoutedEventArgs e)
	{
		var entry = LlmModelEntry.CreateNew();
		(_settings.LlmSettings ??= new LlmSettings()).Models.Add(entry.Model);
		ModelEntries.Add(entry);
	}

	private void ModelDelete_Click(object sender, RoutedEventArgs e)
	{
		if (sender is not Button { Tag: LlmModelEntry entry }) return;
		_settings.LlmSettings?.Models.Remove(entry.Model);
		ModelEntries.Remove(entry);
	}

	// Opens the picker for one model. Focus goes to its first check box on open and back
	// to this button on close, whichever way it closes: OK, Cancel, Escape, or a click
	// outside. Only OK saves; every other way out leaves the levels as they were.
	private void ModelReasoningLevels_Click(object sender, RoutedEventArgs e)
	{
		if (sender is not Button { Tag: LlmModelEntry entry } button) return;

		var picker = new ReasoningLevelsPicker(entry.ReasoningLevelsHeading, entry.GetReasoningLevelChoices());
		var flyout = new Flyout
		{
			Content = picker,
			Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft,
		};

		picker.Accepted += (_, levels) =>
		{
			entry.SetReasoningLevels(levels);
			flyout.Hide();
		};
		picker.Cancelled += (_, _) => flyout.Hide();
		flyout.Opened += (_, _) => picker.FocusFirstLevel();
		flyout.Closed += (_, _) => button.Focus(FocusState.Programmatic);

		flyout.ShowAt(button);
	}

	private void NbTimeout_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
	{
		if (_suppressEvents) return;
		if (double.IsNaN(args.NewValue)) return;
		(_settings.LlmSettings ??= new LlmSettings()).TimeoutSeconds = (int)args.NewValue;
	}

	private void NbRetryCount_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
	{
		if (_suppressEvents) return;
		if (double.IsNaN(args.NewValue)) return;
		(_settings.LlmSettings ??= new LlmSettings()).RetryCount = (int)args.NewValue;
	}

	private void BtnResetTimeout_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
		NbTimeout.Value = SettingsDefaults.Llm.TimeoutSeconds;

	private void BtnResetRetryCount_Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) =>
		NbRetryCount.Value = SettingsDefaults.Llm.RetryCount;
}
