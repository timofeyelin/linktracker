namespace LinkTracker.Messaging.Contracts;

public static class DeadLetterHeaders
{
    public const string Reason = "x-dead-letter-reason";
    public const string Error = "x-dead-letter-error";
}

public static class DeadLetterReasons
{
    public const string DeserializationError = "Deserialization Error";
    public const string ValidationError = "Validation Error";
    public const string ProcessingMaxRetriesExceeded = "Processing Max Retries Exceeded";
    public const string BusinessLogicMaxRetriesExceeded = "Business Logic Max Retries Exceeded";
}

public static class DeadLetterPayloads
{
    public const string Null = "null";
}
