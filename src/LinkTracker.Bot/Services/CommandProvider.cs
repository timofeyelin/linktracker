using LinkTracker.Bot.Abstractions;

namespace LinkTracker.Bot.Services;

public class CommandProvider(IServiceProvider serviceProvider) : ICommandProvider
{
    public IEnumerable<IBotCommand> GetAvailableCommands()
    {
        return serviceProvider.GetServices<IBotCommand>();
    }
}
