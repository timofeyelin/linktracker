using LinkTracker.Bot.Abstractions;
using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Requests;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;

namespace LinkTracker.Bot.Services;

public class UpdateHandler:IUpdateHandler
{
    private readonly Dictionary<string, IBotCommand> _commands;

    public UpdateHandler(IEnumerable<IBotCommand> commands)
    {
        _commands = commands.ToDictionary(c=>c.Command, c=>c);
    }
    public async Task HandleUpdateAsync(ITelegramBotClient botClient, Update update, CancellationToken cancellationToken)
    {
        if (update.Message is not { Text: { } messageText } message)
        {
            return;
        }
        var chatId = message.Chat.Id;

        if (messageText.StartsWith('/'))
        {
            var commandName = messageText.Split(' ')[0];
            if (_commands.TryGetValue(commandName, out var command))
            {
                await command.ExecuteAsync(botClient, message, cancellationToken);
            }
            else
            {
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
        return Task.CompletedTask;
    }
}