using Mutation.Ui.Services;

namespace Mutation.Tests;

// Issue #480: the startup notice names each service Mutation could not use, says why, and
// opens Settings on the page that fixes the first one.
public class ServiceStartupNoticeTests
{
	[Fact]
	public void Message_ListsEveryService_WithItsReason()
	{
		var issues = new List<ServiceStartupIssue>
		{
			new("Speech-to-text service \"Whisper proxy\": a web address in its settings, such as Base domain or Endpoint, is not valid.", "speech"),
			new("OCR service: The key is empty.", "ocr"),
		};

		string message = ServiceStartupNotice.Message(issues);

		Assert.Contains("• Speech-to-text service \"Whisper proxy\": a web address", message);
		Assert.Contains("• OCR service: The key is empty.", message);
		Assert.Contains("Everything else works as usual.", message);
		Assert.Contains(ServiceStartupNotice.OpenSettingsButtonText, message);
	}

	[Fact]
	public void Title_IsSingularForOneService_AndPluralForMore()
	{
		var one = new List<ServiceStartupIssue> { new("OCR service: bad.", "ocr") };
		var two = new List<ServiceStartupIssue> { new("OCR service: bad.", "ocr"), new("AI services: bad.", "llm") };

		Assert.Equal("A Service Could Not Start", ServiceStartupNotice.Title(one));
		Assert.Equal("Some Services Could Not Start", ServiceStartupNotice.Title(two));
	}

	[Fact]
	public void SettingsPageKey_IsTheFirstServicesPage()
	{
		var issues = new List<ServiceStartupIssue> { new("AI services: bad.", "llm"), new("OCR service: bad.", "ocr") };

		Assert.Equal("llm", ServiceStartupNotice.SettingsPageKey(issues));
	}

	[Fact]
	public void NothingToReport_Throws()
	{
		Assert.Throws<ArgumentException>(() => ServiceStartupNotice.Message(new List<ServiceStartupIssue>()));
		Assert.Throws<ArgumentException>(() => ServiceStartupNotice.SettingsPageKey(new List<ServiceStartupIssue>()));
	}
}
