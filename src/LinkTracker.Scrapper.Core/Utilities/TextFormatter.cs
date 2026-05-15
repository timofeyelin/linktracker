using System.Globalization;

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
        if (trimmed.Length <= maxLength)
        {
            return trimmed;
        }

        if (maxLength <= 3)
        {
            return trimmed[..maxLength];
        }

        return trimmed[..(maxLength - 3)] + "...";
    }

    public static string FormatTimestamp(DateTimeOffset value)
    {
        return value.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);
    }
}
