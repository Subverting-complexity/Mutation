namespace Mutation.Ui.Core;

/// <summary>
/// Which entry of the speech-service list the main window should select.
/// </summary>
/// <param name="Index">The position in the list, or <c>null</c> when the list is empty.</param>
/// <param name="FellBack">
/// True when the saved service is not in the list (or none is saved) and the first one is
/// shown instead. A fallback is shown but never saved: the saved service may only be missing
/// its key, and it should come back as the active one once the key is saved.
/// </param>
public sealed record SpeechServiceSelection(int? Index, bool FellBack);
