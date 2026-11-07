using ECController.Core.Startup;

namespace ECController.Core.Tests;

public class StartupCommandTests
{
    [Fact]
    public void Build_quotes_exe_and_arguments()
    {
        string command = StartupCommand.Build(@"C:\Program Files\EC\Controller.exe", "--apply-only");

        Assert.Equal("\"C:\\Program Files\\EC\\Controller.exe\" --apply-only", command);
    }

    [Fact]
    public void Build_does_not_add_trailing_space_when_arguments_are_empty()
    {
        string command = StartupCommand.Build("C:\\app.exe", string.Empty);

        Assert.Equal("\"C:\\app.exe\"", command);
    }

    [Fact]
    public void Build_escapes_embedded_quotes()
    {
        string command = StartupCommand.Build("C:\\app.exe", "--name \"a b\"");

        Assert.Equal("\"C:\\app.exe\" --name \\\"a b\\\"", command);
    }

    [Fact]
    public void Same_compares_trimmed_and_case_insensitive()
    {
        Assert.True(StartupCommand.Same(" \"C:\\App.exe\" --apply-only ", " \"c:\\app.exe\" --apply-only "));
        Assert.False(StartupCommand.Same("C:\\app.exe --apply-only", "C:\\app.exe --show-ui"));
    }
}
