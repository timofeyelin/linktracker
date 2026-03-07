using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace LinkTracker.Bot.Services;

public class UpdateHandler : IUpdateHandler
{
    private readonly Dictionary<string, IBotCommand> _commands;
    private readonly Dictionary<UserState, IBotCommand> _stateCommands;
    private readonly ILogger<UpdateHandler> _logger;
    private readonly IUserStateManager _stateManager;
    public UpdateHandler(IEnumerable<IBotCommand> commands, ILogger<UpdateHandler> logger)
    {
        _commands = new Dictionary<string, IBotCommand>();
        _logger = logger;
        foreach (var command in commands)
        {
            if (!_commands.TryAdd(command.Command, command))
            {
                _logger.LogWarning(
                    "Обнаружена дублирующаяся команда: {CommandName}. Вторая версия проигнорирована.",
                    command.Command);
            }
        }
    }

    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        if (update.Message is not { Text: { } messageText } message)
        {
            return;
        }

        var chatId = message.Chat.Id;
        _logger.LogInformation("Получено сообщение от {ChatId}: {Text}", chatId, messageText);

        var stateTuple = _stateManager.GetState(chatId);
        var state = stateTuple.State;
        var isSkipInTags = messageText == "/skip" && state == UserState.WaitingForTrackTags;
        if (messageText.StartsWith('/') && !isSkipInTags)
        {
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
        }

    }

    public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource source, CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Произошла ошибка при получении обновлений. Источник: {Source}", source);
        return Task.CompletedTask;
    }
}