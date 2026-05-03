namespace LinkTracker.Scrapper.Core.Utilities;

public static class TextFormatter
{
    public static string Truncate(string? text, int maxLength = 200)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "Нет описания";
        }

        var trimmed = text.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength] + "...";
    }
}
