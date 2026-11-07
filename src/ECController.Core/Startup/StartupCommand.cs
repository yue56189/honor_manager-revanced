namespace ECController.Core.Startup;

public static class StartupCommand
{
    public static string Build(string exePath, string arguments)
    {
        string result = Quote(exePath);

        if (!string.IsNullOrEmpty(arguments))
            result += " " + QuoteArguments(arguments);

        return result;
    }

    public static bool Same(string expected, string actual)
    {
        return string.Equals(
            (expected ?? string.Empty).Trim(),
            (actual ?? string.Empty).Trim(),
            StringComparison.OrdinalIgnoreCase);
    }

    private static string Quote(string value)
    {
        return "\"" + value.Replace("\"", "\\\"") + "\"";
    }

    private static string QuoteArguments(string arguments)
    {
        return arguments.Replace("\"", "\\\"");
    }
}
