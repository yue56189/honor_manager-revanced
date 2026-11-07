namespace ECController.Core.Logging;

public static class LogFormatter
{
    public static string Format(DateTimeOffset timestamp, string level, string message, Exception? ex)
    {
        string line = $"{timestamp:yyyy-MM-ddTHH:mm:ss.fffzzz} [{level}] {message}";

        if (ex is not null)
            line += $" 异常: {ex.GetType().Name}: {ex.Message}";

        return line;
    }
}
