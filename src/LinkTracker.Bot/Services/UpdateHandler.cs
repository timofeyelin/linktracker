using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Services;

public class UpdateHandler : IUpdateHandler
{
    private readonly Dictionary<string, IBotCommand> _commands;
    private readonly ILogger<UpdateHandler> _logger;
    private readonly IUserStateManager _stateManager;

    public UpdateHandler(IEnumerable<IBotCommand> commands, ILogger<UpdateHandler> logger, IUserStateManager stateManager)
    {
        _commands = commands.ToDictionary(c => c.Command, c => c);
        _logger = logger;
        _stateManager = stateManager;
    }

    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        if (update.Message is not { Text: { } messageText } message)
        {
            return;
        }

        var chatId = message.Chat.Id;
        _logger.LogInformation("Получено сообщение от {ChatId}: {Text}", chatId, messageText);

        var state = _stateManager.GetState(chatId);

        if (messageText.StartsWith('/'))
        {
            _stateManager.ClearState(chatId);

            var commandName = messageText.Split(' ')[0];
            if (_commands.TryGetValue(commandName, out var command))
            {
                await command.ExecuteAsync(botClient, message, cancellationToken);
            }
            else
            {
                _logger.LogWarning("Пользователь {ChatId} ввел неизвестную команду: {CommandName}", chatId, commandName);
                await botClient.SendMessage(
                    chatId: chatId,
                    text: "Неизвестная команда. Воспользуйтесь /help, чтобы посмотреть список доступных команд.",
                    cancellationToken: cancellationToken
                );
            }
            return;
        }

        if (state == UserState.WaitingForUntrackUrl)
        {
            if (_commands.TryGetValue("/untrack", out var untrackCommand))
            {
                await untrackCommand.ExecuteAsync(botClient, message, cancellationToken);
            }
        }
    }

    public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource source, CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Произошла ошибка при получении обновлений. Источник: {Source}", source);
        return Task.CompletedTask;
    }
}