namespace ECController.Core.Models;

public sealed class ParseResult
{
    public List<EcGroup> Groups { get; } = new();

    public List<string> Warnings { get; } = new();

    public bool FileFound { get; set; }
}
