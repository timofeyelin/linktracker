using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class StartCommand : IBotCommand
{
    private readonly IUserRepository _userRepository;
    private readonly ILogger<StartCommand> _logger;

    public StartCommand(IUserRepository userRepository, ILogger<StartCommand> logger)
    {
        _userRepository = userRepository;
        _logger = logger;
    }
    public string Command => "/start";
    public string Description => "Запуск бота";
    public UserState[] HandledStates => Array.Empty<UserState>();
    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var chatId = message.Chat.Id;

        var existingUser = await _userRepository.GetByTelegramIdAsync(chatId, cancellationToken);

        if (existingUser != null)
        {
            // Обновляем данные пользователя, так как они могли измениться
            existingUser.FirstName = message.From?.FirstName;
            existingUser.LastName = message.From?.LastName;
            existingUser.Username = message.From?.Username;
            await _userRepository.AddAsync(existingUser, cancellationToken);
            _logger.LogInformation("Пользователь {TelegramId} ({Username}) обновил профиль",
                chatId, existingUser.Username ?? "без юзернейма");
            await botClient.SendMessage(
                chatId: chatId,
                text: $"С возвращением, {existingUser.FirstName}! \nНапиши /help, чтобы вспомнить команды.",
                cancellationToken: cancellationToken);
            return;
        }
        var appUser = new AppUser
        {
            TelegramId = chatId,
            FirstName = message.From?.FirstName,
            LastName = message.From?.LastName,
            Username = message.From?.Username
        };
        await _userRepository.AddAsync(appUser, cancellationToken);
        _logger.LogInformation("Зарегистрирован новый пользователь: {TelegramId} ({FirstName})",
            chatId, appUser.FirstName);
        await botClient.SendMessage(
            chatId: chatId,
            text: $"Привет, {appUser.FirstName}! \nРегистрация прошла успешно.\nНапиши /help, чтобы узнать, что я умею.",
            cancellationToken: cancellationToken);
    }
}