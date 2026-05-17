using System.Globalization;

namespace LinkTracker.Scrapper.Core.Utilities;

public static class TextFormatter
{

    public static string Normalize(string? text)
    {
        return string.IsNullOrWhiteSpace(text) ? "Нет описания" : text.Trim();
    }

    public static string FormatTimestamp(DateTimeOffset value)
    {
        return value.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);
    }
}
