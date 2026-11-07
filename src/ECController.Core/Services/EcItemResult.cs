namespace ECController.Core.Services;

public sealed class EcItemResult
{
    public byte Address { get; init; }

    public byte Target { get; init; }

    public byte? Actual { get; init; }

    public bool HasActual => Actual.HasValue;

    public bool Matches => HasActual && Actual == Target;

    public string Error { get; init; } = string.Empty;
}
