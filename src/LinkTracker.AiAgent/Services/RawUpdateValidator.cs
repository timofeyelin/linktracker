using LinkTracker.AiAgent.Abstractions;
using LinkTracker.AiAgent.Models;
using LinkTracker.Messaging.Contracts;

namespace LinkTracker.AiAgent.Services;

public sealed class RawUpdateValidator : IUpdateValidator
{
    public RawUpdateValidationResult Validate(RawLinkUpdateEvent? update)
    {
        if (update == null)
        {
            return RawUpdateValidationResult.Invalid(RawUpdateValidationError.EmptyMessage);
        }

        if (update.Id < 0)
        {
            return RawUpdateValidationResult.Invalid(RawUpdateValidationError.NegativeId);
        }

        if (string.IsNullOrWhiteSpace(update.Url))
        {
            return RawUpdateValidationResult.Invalid(RawUpdateValidationError.EmptyUrl);
        }

        if (string.IsNullOrWhiteSpace(update.Description))
        {
            return RawUpdateValidationResult.Invalid(RawUpdateValidationError.EmptyDescription);
        }

        if (string.IsNullOrWhiteSpace(update.Author))
        {
            return RawUpdateValidationResult.Invalid(RawUpdateValidationError.EmptyAuthor);
        }

        if (update.TgChatIds is not { Count: > 0 })
        {
            return RawUpdateValidationResult.Invalid(RawUpdateValidationError.EmptyChatIds);
        }

        return RawUpdateValidationResult.Valid;
    }
}
