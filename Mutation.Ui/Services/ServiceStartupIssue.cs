namespace Mutation.Ui.Services;

/// <summary>
/// One service that could not be built from the saved settings when Mutation started, so it
/// is not in use until a save fixes it (issue #480).
/// </summary>
/// <param name="Description">Which service it is and why it could not be used, in words the user can act on.</param>
/// <param name="SettingsPageKey">The Settings page where the value is fixed, such as <c>speech</c>.</param>
public sealed record ServiceStartupIssue(string Description, string SettingsPageKey);
