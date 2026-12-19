using CognitiveSupport;
using System;

namespace Mutation.Ui.Services;

/// <summary>
/// Builds the OCR service from the Azure Computer Vision key, endpoint and timeout as they
/// are now. Called at startup and again after every Settings save that changes one of
/// them (issue #475).
/// </summary>
public static class OcrServiceFactory
{
	public static IOcrService Create(Settings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		var vision = settings.AzureComputerVisionSettings;
		return new OcrService(
			vision?.ApiKey,
			vision?.Endpoint,
			vision?.TimeoutSeconds ?? 10);
	}
}
