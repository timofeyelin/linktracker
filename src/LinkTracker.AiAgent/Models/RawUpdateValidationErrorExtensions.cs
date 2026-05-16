namespace LinkTracker.AiAgent.Models;

public static class RawUpdateValidationErrorExtensions
{
    public static string ToMessage(this RawUpdateValidationError error)
    {
        return error switch
        {
            RawUpdateValidationError.EmptyMessage => "сообщение пустое",
            RawUpdateValidationError.NegativeId => "id не может быть отрицательным",
            RawUpdateValidationError.EmptyUrl => "url не должен быть пустым",
            RawUpdateValidationError.EmptyDescription => "description не должен быть пустым",
            RawUpdateValidationError.EmptyAuthor => "author не должен быть пустым",
            RawUpdateValidationError.EmptyChatIds => "tgChatIds не должен быть пустым",
            _ => "неизвестная ошибка валидации",
        };
    }
}
