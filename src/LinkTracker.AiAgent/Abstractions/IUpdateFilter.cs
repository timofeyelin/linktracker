using LinkTracker.AiAgent.Models;
using LinkTracker.Messaging.Contracts;

namespace LinkTracker.AiAgent.Abstractions;

public interface IUpdateFilter
{
    FilterResult Check(RawLinkUpdateEvent update);
}
