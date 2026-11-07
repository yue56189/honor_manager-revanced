namespace ECController.Core.Driver;

public sealed class DriverLoadException : Exception
{
    public IReadOnlyList<string> Details { get; }

    public DriverLoadException(string message, IEnumerable<string>? details = null)
        : base(message)
    {
        Details = details?.ToArray() ?? Array.Empty<string>();
    }
}
