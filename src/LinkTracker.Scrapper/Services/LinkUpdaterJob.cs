using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Domain;
using LinkTracker.Scrapper.Core.DTO;
using LinkTracker.Scrapper.Options;
using Microsoft.Extensions.Options;
using Quartz;

namespace LinkTracker.Scrapper.Services;

[DisallowConcurrentExecution]
public class LinkUpdaterJob(
    ILogger<LinkUpdaterJob> logger,
    ILinkService linkService,
    IGithubClient githubClient,
    IStackOverflowClient stackOverflowClient,
    IMessageSender messageSender,
    IOptions<SchedulerOptions> schedulerOptions)
    : IJob
{
    private readonly int _batchSize = schedulerOptions.Value.BatchSize;

    public async Task Execute(IJobExecutionContext context)
    {
        var ct = context.CancellationToken;
        var limit = _batchSize;
        var offset = 0;

        logger.LogDebug("Запуск фоновой задачи обновления ссылок. Размер страницы: {Limit}", limit);

        while (!ct.IsCancellationRequested)
        {
            logger.LogDebug("Загрузка порции ссылок из базы данных. Offset: {Offset}", offset);
            var allLinks = await linkService.GetAllLinksAsync(limit, offset, ct);

            if (allLinks.Count == 0)
            {
                logger.LogDebug("Список ссылок для обновления исчерпан. Обработка завершена");
                break;
            }

            var groupedLinks = allLinks.GroupBy(link => link.Url).ToList();
            logger.LogDebug("Загружено {Count} записей. Сформировано {GroupCount} уникальных групп для проверки",
                allLinks.Count, groupedLinks.Count);

            foreach (var group in groupedLinks)
            {
                if (ct.IsCancellationRequested)
                {
                    logger.LogWarning("Выполнение задачи прервано системой");
                    break;
                }

                var representativeLink = group.First();
                var chatIds = group.Select(x => x.ChatId).Distinct().ToArray();

                try
                {
                    if (!Uri.TryCreate(representativeLink.Url, UriKind.Absolute, out var uri))
                    {
                        logger.LogWarning("Пропуск невалидного URL в базе данных: {Url}", representativeLink.Url);
                        continue;
                    }

                    var host = uri.Host.ToLowerInvariant().Replace("www.", "");
                    logger.LogDebug("Начата проверка ресурса {Url} на хосте {Host}", representativeLink.Url, host);

                    var (hasUpdate, description, newDate) = host switch
                    {
                        "github.com" => await CheckGithubUpdateAsync(representativeLink, ct),
                        "stackoverflow.com" => await CheckStackOverflowUpdateAsync(representativeLink, ct),
                        _ => (false, null, null)
                    };

                    if (hasUpdate && description != null && newDate != null)
                    {
                        logger.LogInformation("Обнаружено обновление для {Url}. Рассылка уведомлений в {ChatCount} чатов",
                            representativeLink.Url, chatIds.Length);

                        await messageSender.SendAsync(
                            new LinkUpdate { Id = representativeLink.Id, Url = representativeLink.Url, Description = description, ChatIds = chatIds },
                            ct
                        );

                        logger.LogDebug("Фиксация времени последнего обновления в базе данных для группы из {Count} записей", group.Count());
                        foreach (var trackedLink in group)
                        {
                            await linkService.UpdateLinkLastUpdatedAsync(trackedLink.Id, newDate.Value, ct);
                        }
                    }
                    else
                    {
                        logger.LogDebug("Обновления для ссылки {Url} не найдены", representativeLink.Url);
                    }
                }
                catch (OperationCanceledException)
                {
                    logger.LogWarning("Операция проверки для {Url} была отменена", representativeLink.Url);
                    throw;
                }
                catch (HttpRequestException ex)
                {
                    logger.LogWarning("Сетевая ошибка при проверке {Url}: {Message}", representativeLink.Url, ex.Message);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Критический сбой при обработке ссылки {Url}", representativeLink.Url);
                }
            }

            offset += limit;
        }
    }

    private async Task<(bool, string?, DateTimeOffset?)> CheckGithubUpdateAsync(TrackedLink link, CancellationToken ct)
    {
        logger.LogDebug("Запрос данных из GitHub API для репозитория: {Url}", link.Url);
        var response = await githubClient.GetRepositoryAsync(link.Url, ct);

        if (response == null)
        {
            logger.LogWarning("GitHub API вернул пустой ответ для репозитория {Url}", link.Url);
            return (false, null, null);
        }

        if (response.UpdatedAt <= link.LastUpdatedAt)
        {
            return (false, null, null);
        }

        logger.LogDebug("Зафиксировано новое время обновления GitHub для {Url}: {NewDate}", link.Url, response.UpdatedAt);
        var desc = $"Появилось обновление в репозитории {response.FullName}!\nВремя обновления: {response.UpdatedAt:f}";
        return (true, desc, response.UpdatedAt);
    }

    private async Task<(bool, string?, DateTimeOffset?)> CheckStackOverflowUpdateAsync(TrackedLink link, CancellationToken ct)
    {
        logger.LogDebug("Запрос данных из StackOverflow API для вопроса: {Url}", link.Url);
        var response = await stackOverflowClient.GetQuestionAsync(link.Url, ct);
        var question = response?.Items.FirstOrDefault();

        if (question == null)
        {
            logger.LogWarning("StackOverflow API не вернул данных по вопросу {Url}", link.Url);
            return (false, null, null);
        }

        var lastActivityDate = DateTimeOffset.FromUnixTimeSeconds(question.LastActivityDate);
        if (lastActivityDate <= link.LastUpdatedAt)
        {
            return (false, null, null);
        }

        logger.LogDebug("Зафиксировано новое время активности StackOverflow для {Url}: {NewDate}", link.Url, lastActivityDate);
        var desc = $"Обновление в вопросе: {question.Title}!";
        return (true, desc, lastActivityDate);
    }
}
