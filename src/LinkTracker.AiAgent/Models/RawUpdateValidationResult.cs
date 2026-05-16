namespace LinkTracker.AiAgent.Models;

public sealed record RawUpdateValidationResult(RawUpdateValidationError? Error)
{
    public static RawUpdateValidationResult Valid { get; } = new((RawUpdateValidationError?)null);

    public bool IsValid => Error == null;

    public string? Message => Error?.ToMessage();

    public static RawUpdateValidationResult Invalid(RawUpdateValidationError error)
    {
        return new RawUpdateValidationResult(error);
    }
}
