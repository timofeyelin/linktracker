using LinkTracker.Bot.Abstractions;
using LinkTracker.Bot.Domain;
using Microsoft.Extensions.Logging;
using Telegram.Bot;
using Telegram.Bot.Types;

namespace LinkTracker.Bot.Commands;

public class TrackCommand : IBotCommand
{
    private readonly ILinkRepository _linkRepository;
    private readonly ILogger<TrackCommand> _logger;
    private readonly IUserStateManager _stateManager;
    private readonly string[] _supportedSchemes = new[] { Uri.UriSchemeHttps, Uri.UriSchemeHttp };
    public TrackCommand(ILinkRepository linkRepository, ILogger<TrackCommand> logger, IUserStateManager stateManager)
    {
        _linkRepository = linkRepository;
        _logger = logger;
        _stateManager = stateManager;
    }

    public string Command => "/track";
    public string Description => "Начать отслеживание ссылки";
    public UserState[] HandledStates => new[]
    {
        UserState.WaitingForTrackUrl,
        UserState.WaitingForTrackTags,
        UserState.WaitingForTrackFilters
    };

    private bool IsUrlValid(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }
        if (!_supportedSchemes.Contains(uri.Scheme))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(uri.Host) || !uri.Host.Contains('.'))
        {
            return false;
        }

        return true;
    }
    public async Task ExecuteAsync(ITelegramBotClient botClient, Message message, CancellationToken cancellationToken)
    {
        var text = message.Text ?? string.Empty;
        var chatId = message.Chat.Id;
        var currentState = _stateManager.GetState(chatId);


        if (text.StartsWith("/track"))
        {
            var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length > 1) // Если сразу ввели /track https://...
            {
                var url = parts[1];
                _logger.LogInformation("Пользователь {ChatId} инициировал /track сразу с URL: {Url}", chatId, url);
                if (!IsUrlValid(url))
                {
                    _logger.LogWarning("Пользователь {ChatId} прислал невалидный формат ссылки: {Url}", chatId, url);
                    await botClient.SendMessage(
                        chatId: chatId,
                        text: "Некорректный формат ссылки. Пожалуйста, пришлите валидный URL (например, https://example.com/...)",
                        cancellationToken: cancellationToken);

                    _stateManager.ClearState(chatId);
                    return;
                }
                if (await _linkRepository.ExistsAsync(chatId, url, cancellationToken))
                {
                    _logger.LogWarning("Пользователь {ChatId} пытался добавить дубликат URL: {Url}", chatId, url);
                    await botClient.SendMessage(chatId, "Эта ссылка уже отслеживается.", cancellationToken: cancellationToken);
                    return;
                }
                _stateManager.SetState(chatId, UserState.WaitingForTrackTags, url);
                await botClient.SendMessage(chatId, "Ссылка принята! Теперь введите теги через запятую (например: работа, баг) или отправьте /skip, чтобы пропустить этот шаг.", cancellationToken: cancellationToken);
                return;
            }

            // Если ввели просто /track
            _logger.LogInformation("Пользователь {ChatId} начал процесс /track (ожидание URL)", chatId);
            _stateManager.SetState(chatId, UserState.WaitingForTrackUrl);
            await botClient.SendMessage(chatId, "Пришлите ссылку на ресурс, который хотите отслеживать:", cancellationToken: cancellationToken);
            return;
        }

        if (currentState.State == UserState.WaitingForTrackUrl)
        {
            var url = text.Trim();
            _logger.LogInformation("Пользователь {ChatId} прислал URL для отслеживания: {Url}", chatId, url);
            if (!IsUrlValid(url))
            {
                _logger.LogWarning("Пользователь {ChatId} прислал невалидный формат ссылки: {Url}", chatId, url);
                await botClient.SendMessage(
                    chatId: chatId,
                    text: "Некорректный формат ссылки. Пожалуйста, пришлите валидный URL (например, https://example.com/...)",
                    cancellationToken: cancellationToken);

                _stateManager.ClearState(chatId);
                return;
            }
            if (await _linkRepository.ExistsAsync(chatId, url, cancellationToken))
            {
                _logger.LogWarning("Пользователь {ChatId} пытался добавить дубликат URL: {Url}", chatId, url);
                await botClient.SendMessage(chatId, "Эта ссылка уже отслеживается.", cancellationToken: cancellationToken);
                _stateManager.ClearState(chatId);
                return;
            }
            _stateManager.SetState(chatId, UserState.WaitingForTrackTags, url);
            await botClient.SendMessage(chatId, "Ссылка принята! Теперь введите теги через запятую (например: работа, баг) или отправьте /skip, чтобы пропустить этот шаг.", cancellationToken: cancellationToken);
            return;
        }

        if (currentState.State == UserState.WaitingForTrackTags)
        {
            var url = currentState.Data!;
            var tags = new List<string>();
            if (text == "/skip")
            {
                _logger.LogInformation("Пользователь {ChatId} пропустил ввод тегов для URL: {Url}", chatId, url);
            }
            else
            {
                tags = text.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(t => t.Trim())
                    .ToList();
                _logger.LogInformation("Пользователь {ChatId} указал теги: {Tags} для URL: {Url}",
                    chatId, string.Join(", ", tags), url);
            }
            var tagsJoined = string.Join(",", tags);
            var nextData = $"{url}\n{tagsJoined}";

            _stateManager.SetState(chatId, UserState.WaitingForTrackFilters, nextData);
            await botClient.SendMessage(chatId, "Теги сохранены! Теперь введите фильтры через запятую или отправьте /skip:", cancellationToken: cancellationToken);
            return;
        }

        if (currentState.State == UserState.WaitingForTrackFilters)
        {
            _logger.LogInformation("Пользователь {ChatId} прислал данные для фильтров: {Text}", chatId, text);

            if (string.IsNullOrEmpty(currentState.Data))
            {
                _logger.LogError("Критическая ошибка: Данные состояния (URL/Tags) потеряны для пользователя {ChatId}", chatId);
                await botClient.SendMessage(chatId, "Произошла ошибка сессии. Пожалуйста, попробуйте начать заново с команды /track.", cancellationToken: cancellationToken);
                _stateManager.ClearState(chatId);
                return;
            }

            var dataParts = currentState.Data.Split('\n');
            var url = dataParts[0];

            var tags = dataParts.Length > 1 && !string.IsNullOrEmpty(dataParts[1])
                ? dataParts[1].Split(',').ToList()
                : new List<string>();

            var filters = text == "/skip"
                ? new List<string>()
                : text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()).ToList();

            if (text == "/skip")
            {
                _logger.LogInformation("Пользователь {ChatId} пропустил ввод фильтров для {Url}", chatId, url);
            }
            else
            {
                _logger.LogInformation("Пользователь {ChatId} указал фильтры: {Filters} для {Url}", chatId, string.Join(", ", filters), url);
            }

            var success = await _linkRepository.AddAsync(chatId, url, tags, filters, cancellationToken);

            if (success)
            {
                _logger.LogInformation("Ссылка {Url} успешно сохранена для {ChatId}. Теги: [{Tags}], Фильтры: [{Filters}]",
                    url,
                    chatId,
                    string.Join(", ", tags),
                    string.Join(", ", filters));

                await botClient.SendMessage(chatId, "Ссылка успешно добавлена в список отслеживаемых!", cancellationToken: cancellationToken);
            }
            else
            {
                _logger.LogWarning("Не удалось сохранить ссылку {Url} для {ChatId}", chatId, url);
                await botClient.SendMessage(chatId, "Не удалось сохранить ссылку.", cancellationToken: cancellationToken);
            }

            _stateManager.ClearState(chatId);
        }
    }
}