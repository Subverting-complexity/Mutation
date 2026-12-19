using System;
using System.Collections.Generic;

namespace Mutation.Ui.Core;

/// <summary>
/// Decides which speech service the main window selects, from the services that were built
/// and the name saved as the active one. Used at startup and after every Settings save, so a
/// change to the active service or to the list itself shows at once (issue #475).
/// </summary>
public static class SpeechServiceSelectionPlanner
{
	/// <param name="serviceNames">The names of the built services, in the order they are shown.</param>
	/// <param name="savedName">The saved active service, matched exactly as it has always been.</param>
	public static SpeechServiceSelection Plan(IReadOnlyList<string> serviceNames, string? savedName)
	{
		ArgumentNullException.ThrowIfNull(serviceNames);

		if (serviceNames.Count == 0)
			return new SpeechServiceSelection(null, FellBack: false);

		if (!string.IsNullOrWhiteSpace(savedName))
		{
			for (int i = 0; i < serviceNames.Count; i++)
			{
				if (string.Equals(serviceNames[i], savedName, StringComparison.Ordinal))
					return new SpeechServiceSelection(i, FellBack: false);
			}
		}

		return new SpeechServiceSelection(0, FellBack: true);
	}
}
