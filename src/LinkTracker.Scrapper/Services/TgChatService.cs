using LinkTracker.Scrapper.Core.Abstractions;
using LinkTracker.Scrapper.Core.Exceptions;

namespace LinkTracker.Scrapper.Services;

public class TgChatService(ITgChatRepository chatRepository, ILogger<TgChatService> logger) : ITgChatService
{
    public async Task<bool> RegisterChatAsync(long chatId, CancellationToken cancellationToken)
    {
        logger.LogDebug("Начата процедура регистрации чата {ChatId}", chatId);

        var success = await chatRepository.AddAsync(chatId, cancellationToken);
        if (!success)
        {
            logger.LogWarning("Регистрация отклонена: чат {ChatId} уже существует в базе данных", chatId);
            throw new ChatAlreadyExistsException(chatId);
        }

        logger.LogDebug("Чат {ChatId} успешно зарегистрирован", chatId);
        return true;
    }

    public async Task<bool> DeleteChatAsync(long chatId, CancellationToken cancellationToken)
    {
        logger.LogDebug("Начато удаление чата {ChatId}", chatId);

        var success = await chatRepository.RemoveAsync(chatId, cancellationToken);
        if (!success)
        {
            logger.LogWarning("Удаление невозможно: чат {ChatId} не найден в системе", chatId);
            throw new ChatNotFoundException(chatId);
        }

        logger.LogDebug("Чат {ChatId} и все связанные данные успешно удалены", chatId);
        return true;
    }

    public async Task<bool> CheckChatExistsAsync(long chatId, CancellationToken cancellationToken)
    {
        logger.LogDebug("Запрос проверки существования чата {ChatId}", chatId);

        var exists = await chatRepository.ExistsAsync(chatId, cancellationToken);

        logger.LogDebug("Результат проверки чата {ChatId}: {Exists}", chatId, exists);
        return exists;
    }
}
