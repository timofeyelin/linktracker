namespace LinkTracker.Bot.Domain;

public enum UserState
{
    None = 0,
    WaitingForUntrackUrl = 1,
    WaitingForTrackUrl = 2,
    WaitingForTrackTags = 3,
    WaitingForTrackFilters = 4,
}
