namespace LinkTracker.Tests.IntegrationTests;

internal static class TestContainerImages
{
    public static string Postgres => FromDependencyProxy("postgres:15-alpine");

    public static string Kafka => FromDependencyProxy("confluentinc/cp-kafka:7.4.0");

    public static string Valkey => FromDependencyProxy("valkey/valkey:8-alpine");

    private static string FromDependencyProxy(string image)
    {
        var proxy = Environment.GetEnvironmentVariable("GITLAB_DOCKER_PROXY");

        return string.IsNullOrWhiteSpace(proxy) ? image : $"{proxy.TrimEnd('/')}/{image}";
    }
}
