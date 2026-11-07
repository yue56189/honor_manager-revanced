namespace ECController.Core.Models;

public sealed class EcMode
{
    public required string Name { get; init; }

    public List<EcItem> Items { get; } = new();
}
