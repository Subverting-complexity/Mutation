using Mutation.Ui.Core.VoiceSettings;

namespace Mutation.Tests;

/// <summary>Reading the JSON object out of an AI model's reply (issue #478).</summary>
public class ModelReplyJsonTests
{
	[Fact]
	public void A_bare_object_is_read()
	{
		Assert.True(ModelReplyJson.TryParseObject("{\"paths\": [\"A.B\"]}", out var parsed));
		Assert.Equal("A.B", (string?)parsed["paths"]![0]);
	}

	[Fact]
	public void An_object_in_a_code_fence_or_after_a_sentence_is_read()
	{
		Assert.True(ModelReplyJson.TryParseObject("```json\n{\"paths\": []}\n```", out _));
		Assert.True(ModelReplyJson.TryParseObject("Here you go: {\"changes\": []}", out var parsed));
		Assert.NotNull(parsed["changes"]);
	}

	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("I cannot help with that.")]
	[InlineData("[1, 2, 3]")]
	[InlineData("{\"paths\": [")]
	public void Anything_else_is_not_valid(string? reply)
	{
		Assert.False(ModelReplyJson.TryParseObject(reply, out _));
	}
}
