using ECController.App;

namespace ECController.App.Tests;

public class StartupArgsTests
{
    [Fact]
    public void Parse_defaults_to_ui_when_no_arguments()
    {
        StartupArgs args = StartupArgs.Parse(Array.Empty<string>());

        Assert.False(args.ApplyOnly);
        Assert.False(args.ShowUi);
    }

    [Fact]
    public void Parse_recognizes_apply_only_and_show_ui()
    {
        Assert.True(StartupArgs.Parse(["--apply-only"]).ApplyOnly);
        Assert.True(StartupArgs.Parse(["--show-ui"]).ShowUi);
        Assert.False(StartupArgs.Parse(["--apply-only", "--show-ui"]).ApplyOnly);
    }

    [Fact]
    public void Parse_is_case_insensitive_and_ignores_unknown_args()
    {
        StartupArgs args = StartupArgs.Parse(["--APPLY-ONLY", "--unknown"]);

        Assert.True(args.ApplyOnly);
    }
}
