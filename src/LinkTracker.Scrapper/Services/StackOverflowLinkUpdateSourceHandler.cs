using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Core.Utilities;

namespace LinkTracker.Scrapper.Services;

public class StackOverflowLinkUpdateSourceHandler(IStackOverflowClient stackOverflowClient, ILogger<StackOverflowLinkUpdateSourceHandler> logger) : ILinkUpdateSourceHandler
{
    public bool CanHandle(Uri uri)
    {
        return NormalizeHost(uri.Host) == "stackoverflow.com";
    }

    public async Task<LinkUpdate[]> GetUpdatesAsync(TrackedLink link, CancellationToken cancellationToken)
    {
        logger.LogDebug("Запрос событий из StackOverflow API для вопроса: {Url}", link.Url);
        var updates = new List<LinkUpdate>();

        var questionResponse = await stackOverflowClient.GetQuestionAsync(link.Url, cancellationToken);
        var questionTitle = questionResponse?.Items.FirstOrDefault()?.Title ?? "Вопрос";

        var threshold = link.LastCheckedAt ?? link.LastUpdatedAt;
        var answers = await stackOverflowClient.GetAnswersAsync(link.Url, threshold, cancellationToken);

        foreach (var answer in answers)
        {
            var answerDate = DateTimeOffset.FromUnixTimeSeconds(answer.CreationDate);
            if (answerDate <= threshold)
            {
                continue;
            }

            var body = TextFormatter.Normalize(answer.BodyMarkdown);
            var createdAt = TextFormatter.FormatTimestamp(answerDate);
            var description = $"Новый ответ от {answer.Owner?.DisplayName} к вопросу: {questionTitle}\n" + $"Дата: {createdAt}\n" + $"Текст: {body}";

            logger.LogDebug("Новый ответ в StackOverflow от {Author} к вопросу: {Title}", answer.Owner?.DisplayName, questionTitle);

            updates.Add(
                new LinkUpdate
                {
                    Id = link.Id,
                    Url = link.Url,
                    Description = description,
                    Author = answer.Owner?.DisplayName ?? LinkUpdate.SystemAuthor,
                }
            );
        }

        var questionComments = await stackOverflowClient.GetQuestionCommentsAsync(link.Url, threshold, cancellationToken);
        foreach (var comment in questionComments)
        {
            var commentDate = DateTimeOffset.FromUnixTimeSeconds(comment.CreationDate);
            if (commentDate <= threshold)
            {
                continue;
            }

            var body = TextFormatter.Normalize(comment.BodyMarkdown);
            var createdAt = TextFormatter.FormatTimestamp(commentDate);
            var description = $"Новый комментарий от {comment.Owner?.DisplayName} к вопросу: {questionTitle}\n" + $"Дата: {createdAt}\n" + $"Текст: {body}";

            logger.LogDebug("Новый комментарий в StackOverflow от {Author} к вопросу: {Title}", comment.Owner?.DisplayName, questionTitle);

            updates.Add(
                new LinkUpdate
                {
                    Id = link.Id,
                    Url = link.Url,
                    Description = description,
                    Author = comment.Owner?.DisplayName ?? LinkUpdate.SystemAuthor,
                }
            );
        }

        var answerIds = answers.Select(a => a.AnswerId).ToArray();
        if (answerIds.Length > 0)
        {
            var answerComments = await stackOverflowClient.GetAnswersCommentsAsync(answerIds, threshold, cancellationToken);
            foreach (var comment in answerComments)
            {
                var commentDate = DateTimeOffset.FromUnixTimeSeconds(comment.CreationDate);
                if (commentDate <= threshold)
                {
                    continue;
                }

                var body = TextFormatter.Normalize(comment.BodyMarkdown);
                var createdAt = TextFormatter.FormatTimestamp(commentDate);
                updates.Add(
                    new LinkUpdate
                    {
                        Id = link.Id,
                        Url = link.Url,
                        Author = comment.Owner?.DisplayName ?? LinkUpdate.SystemAuthor,
                        Description = $"Новый комментарий к ответу в '{questionTitle}' от {comment.Owner?.DisplayName}\nДата: {createdAt}\nТекст: {body}",
                    }
                );
            }
        }

        if (updates.Count > 0)
        {
            logger.LogInformation("Обнаружено {Count} новых событий StackOverflow для {Url}", updates.Count, link.Url);
        }

        return updates.ToArray();
    }

    private static string NormalizeHost(string host)
    {
        return host.ToLowerInvariant().Replace("www.", "");
    }
}
