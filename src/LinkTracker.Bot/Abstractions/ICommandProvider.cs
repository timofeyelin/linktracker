namespace LinkTracker.Bot.Abstractions;

public interface ICommandProvider
{
    IEnumerable<IBotCommand> GetAvailableCommands();
}
