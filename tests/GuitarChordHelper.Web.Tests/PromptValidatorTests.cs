using GuitarChordHelper.Web;

namespace GuitarChordHelper.Web.Tests;

public sealed class PromptValidatorTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  \t ")]
    public void ValidateRejectsMissingPrompt(string? prompt)
    {
        Assert.Equal("Enter a question or prompt.", PromptValidator.Validate(prompt));
    }

    [Fact]
    public void ValidateAcceptsPromptAtMaximumLength()
    {
        var prompt = new string('a', PromptValidator.MaximumPromptLength);

        Assert.Null(PromptValidator.Validate(prompt));
    }

    [Fact]
    public void ValidateRejectsPromptAboveMaximumLength()
    {
        var prompt = new string('a', PromptValidator.MaximumPromptLength + 1);

        Assert.Equal(
            $"Prompts must be {PromptValidator.MaximumPromptLength} characters or fewer.",
            PromptValidator.Validate(prompt));
    }
}
