namespace LinkTracker.Tests.IntegrationTests;

internal static class TestChatIds
{
    private static long _next = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000;

    public static long Next()
    {
        return Interlocked.Increment(ref _next);
    }
}
