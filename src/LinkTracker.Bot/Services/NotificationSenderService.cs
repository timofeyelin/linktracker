using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Types.Enums;

namespace LinkTracker.Bot.Services;

public class NotificationSenderService(NotificationQueue queue, ITelegramBotClient botClient, ILogger<NotificationSenderService> logger) : BackgroundService
{
    private static readonly TimeSpan BatchWindow = TimeSpan.FromSeconds(5);
    private const int MaxTelegramMessageLength = 4000;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Запущена фоновая служба отправки уведомлений");
        try
        {
            while (await queue.Reader.WaitToReadAsync(stoppingToken))
            {
                await Task.Delay(BatchWindow, stoppingToken);

                var batch = new List<NotificationMessage>();

                while (queue.Reader.TryRead(out var message))
                {
                    batch.Add(message);
                }

                if (batch.Count == 0)
                {
                    continue;
                }

                var groupedMessages = batch.GroupBy(m => m.ChatId);

                foreach (var group in groupedMessages)
                {
                    var chatId = group.Key;
                    var messagesForUser = group.ToList();

                    if (messagesForUser.Count == 1)
                    {
                        await SendWithRetryAsync(chatId, messagesForUser[0].MessageText, stoppingToken);
                        continue;
                    }

                    var currentChunk = new System.Text.StringBuilder();
                    currentChunk.AppendLine($"<b>Обновление! (Уведомлений: {messagesForUser.Count})</b>\n");

                    for (var i = 0; i < messagesForUser.Count; i++)
                    {
                        const string separator = "\n\n";
                        var msgText = messagesForUser[i].MessageText;

                        if (currentChunk.Length + msgText.Length + separator.Length > MaxTelegramMessageLength)
                        {
                            await SendWithRetryAsync(chatId, currentChunk.ToString(), stoppingToken);
                            currentChunk.Clear();
                            currentChunk.AppendLine("<b>Продолжение обновлений...</b>\n");
                        }

                        currentChunk.Append(msgText);

                        if (i < messagesForUser.Count - 1)
                        {
                            currentChunk.Append(separator);
                        }
                    }

                    if (currentChunk.Length > 0)
                    {
                        await SendWithRetryAsync(chatId, currentChunk.ToString(), stoppingToken);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            logger.LogInformation("Служба отправки уведомлений останавливается...");
        }
    }

    private async Task SendWithRetryAsync(long chatId, string text, CancellationToken stoppingToken)
    {
        var isProcessed = false;

        while (!isProcessed && !stoppingToken.IsCancellationRequested)
        {
            try
            {
                await botClient.SendMessage(chatId: chatId, text: text, parseMode: ParseMode.Html, cancellationToken: stoppingToken);

                isProcessed = true;
            }
            catch (ApiRequestException ex) when (ex.ErrorCode == 429)
            {
                var retryAfter = ex.Parameters?.RetryAfter ?? 1;
                logger.LogWarning("Превысили лимиты Telegram для чата {ChatId}. Ждем {Seconds} сек...", chatId, retryAfter);
                await Task.Delay(retryAfter * 1000, stoppingToken);
            }
            catch (ApiRequestException ex) when (ex.ErrorCode == 403)
            {
                logger.LogWarning("Пользователь {ChatId} заблокировал бота. Сообщение пропущено.", chatId);
                isProcessed = true;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Критическая ошибка при отправке уведомления в чат {ChatId}", chatId);
                isProcessed = true;
            }
        }
    }
}
