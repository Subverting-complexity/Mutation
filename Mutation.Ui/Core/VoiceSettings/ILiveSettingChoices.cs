using System.Collections.Generic;

namespace Mutation.Ui.Core.VoiceSettings;

/// <summary>
/// The option lists that only the running app knows (issue #476). The voice settings engine
/// asks for them through this interface, so it holds no Windows code and its tests run
/// without a microphone or an installed voice.
/// </summary>
internal interface ILiveSettingChoices
{
	/// <summary>
	/// The microphones, in the order the main window lists them, each spelled the way
	/// <c>AudioSettings.ActiveCaptureDeviceFullName</c> stores it.
	/// </summary>
	IReadOnlyList<string> GetMicrophones();

	/// <summary>The installed text-to-speech voices, each spelled the way <c>TextToSpeechSettings.VoiceName</c> stores it.</summary>
	IReadOnlyList<string> GetInstalledVoices();
}
