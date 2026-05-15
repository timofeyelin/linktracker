using System.Net;
using LinkTracker.Bot.DTO;

namespace LinkTracker.Bot.Services;

public static class UpdateMessageFormatter
{
    public static string Format(LinkUpdate update)
    {
        var safeDescription = WebUtility.HtmlEncode(update.Description);
        var linkLine = FormatUrl(update.Url);

        return $"<b>Обновление по отслеживаемой ссылке!</b>\n\n{linkLine}\n\n<i>{safeDescription}</i>";
    }

    private static string FormatUrl(string url)
    {
        var safeUrl = WebUtility.HtmlEncode(url);

        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return $"<a href=\"{safeUrl}\">{safeUrl}</a>";
        }

        return $"<code>{safeUrl}</code>";
    }
}
