using LinkTracker.Bot.Abstractions;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Services;

public class UpdateHandler : IUpdateHandler
{
    private readonly Dictionary<string, IBotCommand> _commands;
    private readonly Dictionary<UserState, IBotCommand> _stateCommands;
    private readonly ILogger<UpdateHandler> _logger;
    private readonly IUserStateManager _stateManager;

    public UpdateHandler(IEnumerable<IBotCommand> commands, ILogger<UpdateHandler> logger, IUserStateManager stateManager)
    {
        _logger = logger;
        _stateManager = stateManager;
        
        _commands = new Dictionary<string, IBotCommand>();
        _stateCommands = new Dictionary<UserState, IBotCommand>();

        foreach (var command in commands)
        {
            if (!_commands.TryAdd(command.Command, command))
            {
                _logger.LogWarning("Обнаружена дублирующаяся команда: {CommandName}.", command.Command);
            }
            
            if (command.HandledStates != null)
            {
                foreach (var state in command.HandledStates)
                {
                    if (!_stateCommands.TryAdd(state, command))
                    {
                        _logger.LogWarning("Состояние {State} уже обрабатывается другой командой!", state);
                    }
                }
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
                return;
            }

            _logger.LogWarning("Пользователь {ChatId} ввел неизвестную команду: {CommandName}", chatId, commandName);
            await botClient.SendMessage(
                chatId,
                "Неизвестная команда. Воспользуйтесь /help, чтобы посмотреть список доступных команд.",
                cancellationToken: cancellationToken);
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

        if (state != UserState.None && _stateCommands.TryGetValue(state, out var stateCommand))
        {
            await stateCommand.ExecuteAsync(botClient, message, cancellationToken);
        }
        else if (state == UserState.None)
        {
            await botClient.SendMessage(
                chatId: chatId,
                text: "Я вас не понимаю. Выберите команду из меню или введите /help.",
                cancellationToken: cancellationToken);
        }
    }

    public Task HandleErrorAsync(ITelegramBotClient botClient, Exception exception, HandleErrorSource source, CancellationToken cancellationToken)
    {
        _logger.LogError(exception, "Произошла ошибка при получении обновлений. Источник: {Source}", source);
        return Task.CompletedTask;
    }
}