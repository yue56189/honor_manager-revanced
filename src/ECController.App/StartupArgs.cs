namespace ECController.App;

public sealed class StartupArgs
{
    public bool ApplyOnly { get; init; }

    public bool ShowUi { get; init; }

    public static StartupArgs Parse(string[] args)
    {
        bool applyOnly = Has(args, "--apply-only");
        bool showUi = Has(args, "--show-ui");

        return new StartupArgs
        {
            ApplyOnly = applyOnly && !showUi,
            ShowUi = showUi
        };
    }

    private static bool Has(string[] args, string name)
    {
        return args.Any(arg => string.Equals(arg, name, StringComparison.OrdinalIgnoreCase));
    }
}
