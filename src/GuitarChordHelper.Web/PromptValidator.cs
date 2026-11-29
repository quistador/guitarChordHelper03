namespace GuitarChordHelper.Web;

public static class PromptValidator
{
    public const int MaximumPromptLength = 2000;

    public static string? Validate(string? prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return "Enter a question or prompt.";
        }

        if (prompt.Length > MaximumPromptLength)
        {
            return $"Prompts must be {MaximumPromptLength} characters or fewer.";
        }

        return null;
    }
}
