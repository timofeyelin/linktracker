namespace LinkTracker.Bot.Constants;

public static class ReplyMessages
{
    // Команда /cancel
    public const string CancelSuccess = "Действие отменено.";

    // Команда /start
    // {0} - Имя пользователя
    public const string StartWelcomeTemplate = "Привет, {0}! Я помогу тебе отслеживать обновления по ссылкам. Введи /help для списка команд.";

    //  Команда /help 
    public const string HelpHeader = "Доступные команды:\n";

    //  Команда /list
    public const string ListEmpty = "У вас пока нет отслеживаемых ссылок. Используйте /track, чтобы добавить первую!";

    // {0} - Название тега
    public const string ListEmptyForTagTemplate = "У вас нет ссылок с тегом '{0}'.";

    public const string ListAllLinksHeader = "Все ссылки:";

    // {0} - Название тега
    public const string ListTagLinksHeaderTemplate = "Ссылки с тегом '{0}':";
    public const string ListError = "Произошла ошибка при получении списка ссылок. Возможно, вы еще не зарегистрированы (/start).";

    // Команда /track 
    public const string TrackInvalidUrlFormat = "Некорректный формат ссылки.";
    public const string TrackLinkAlreadyTracked = "Эта ссылка уже отслеживается.";
    public const string TrackEnterTags = "Ссылка принята! Теперь введите теги через запятую (или /skip):";
    public const string TrackEnterUrl = "Пришлите ссылку на ресурс, который хотите отслеживать:";
    public const string TrackEnterFilters = "Теги сохранены! Теперь введите фильтры через запятую (или /skip):";
    public const string TrackSuccess = "Ссылка успешно добавлена в список отслеживаемых!";
    public const string TrackServerError = "Произошла ошибка при сохранении ссылки на сервере.";

    // Команда /untrack 
    public const string UntrackSuccess = "Ссылка успешно удалена.";
    public const string UntrackNotFound = "Такой ссылки нет в вашем списке отслеживаемых.";
    public const string UntrackServerError = "Произошла ошибка при обращении к серверу. Ссылка не была удалена, пожалуйста, попробуйте позже.";
    public const string UntrackEnterUrl = "Пришлите ссылку, которую нужно удалить:";
}