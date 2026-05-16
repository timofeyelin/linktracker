using LinkTracker.AiAgent.Models;
using LinkTracker.Messaging.Contracts;

namespace LinkTracker.AiAgent.Abstractions;

public interface IUpdateValidator
{
    RawUpdateValidationResult Validate(RawLinkUpdateEvent? update);
}
