namespace LinkTracker.Bot.Domain;

public enum UserState
{
    None = 0,
    WaitingForUntrackUrl,
    WaitingForTrackUrl,
    WaitingForTrackTags,
    WaitingForTrackFilters
}