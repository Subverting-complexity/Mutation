using Mutation.Ui.Core;

namespace Mutation.Tests;

// Issue #475: a saved change to the microphone moves the main window's selection at once,
// but only to a microphone that is plugged in.
public class MicrophoneSettingsSyncPlannerTests
{
	private static readonly CaptureDeviceInfo Headset = new("{headset}", "Headset Microphone");
	private static readonly CaptureDeviceInfo Webcam = new("{webcam}", "Webcam Microphone");
	private static readonly CaptureDeviceInfo[] Devices = [Headset, Webcam];

	[Fact]
	public void SavedMicrophoneIsTheOneInUse_ChangesNothing()
	{
		Assert.Null(MicrophoneSettingsSyncPlanner.Plan(Devices, "Headset Microphone", Headset.Id));
	}

	[Fact]
	public void SavedMicrophoneIsAnotherPluggedInDevice_SelectsIt()
	{
		Assert.Same(Webcam, MicrophoneSettingsSyncPlanner.Plan(Devices, "Webcam Microphone", Headset.Id));
	}

	[Fact]
	public void SavedMicrophoneIsNotPluggedIn_ChangesNothing()
	{
		Assert.Null(MicrophoneSettingsSyncPlanner.Plan(Devices, "USB Desk Microphone", Headset.Id));
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("  ")]
	public void NoSavedMicrophone_ChangesNothing(string? saved)
	{
		Assert.Null(MicrophoneSettingsSyncPlanner.Plan(Devices, saved, Headset.Id));
	}

	[Fact]
	public void NothingSelectedYet_SelectsTheSavedMicrophone()
	{
		Assert.Same(Webcam, MicrophoneSettingsSyncPlanner.Plan(Devices, "Webcam Microphone", null));
	}

	[Fact]
	public void TwoDevicesShareTheSavedName_AndOneIsInUse_ChangesNothing()
	{
		var second = new CaptureDeviceInfo("{headset-2}", "Headset Microphone");

		Assert.Null(MicrophoneSettingsSyncPlanner.Plan([Headset, second], "Headset Microphone", second.Id));
	}

	[Fact]
	public void SelectedIdDiffersOnlyInCase_IsTheSameDevice()
	{
		Assert.Null(MicrophoneSettingsSyncPlanner.Plan(Devices, "Headset Microphone", "{HEADSET}"));
	}

	[Fact]
	public void NoDevices_ChangesNothing()
	{
		Assert.Null(MicrophoneSettingsSyncPlanner.Plan([], "Headset Microphone", null));
	}
}
