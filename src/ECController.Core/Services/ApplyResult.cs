namespace ECController.Core.Services;

public sealed class ApplyResult
{
    public bool Success { get; init; }

    public IReadOnlyList<EcItemResult> Items { get; init; } = Array.Empty<EcItemResult>();

    public string Message { get; init; } = string.Empty;
}
