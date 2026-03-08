using LinkTracker.Bot.Abstractions;

namespace LinkTracker.Bot.Services;

public class CommandProvider : ICommandProvider
{
    private readonly IServiceProvider _serviceProvider;

    public CommandProvider(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public IEnumerable<IBotCommand> GetAvailableCommands()
    {
        return _serviceProvider.GetServices<IBotCommand>();
    }
}