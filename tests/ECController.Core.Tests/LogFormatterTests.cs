using ECController.Core.Logging;

namespace ECController.Core.Tests;

public class LogFormatterTests
{
    [Fact]
    public void Format_contains_timestamp_level_and_message()
    {
        string line = LogFormatter.Format(
            new DateTimeOffset(2026, 11, 7, 10, 30, 0, TimeSpan.Zero),
            "INFO",
            "hello",
            null);

        Assert.Contains("2026-11-07T10:30:00", line);
        Assert.Contains("[INFO]", line);
        Assert.Contains("hello", line);
    }

    [Fact]
    public void Format_omits_exception_when_null_and_includes_it_when_present()
    {
        string noException = LogFormatter.Format(
            DateTimeOffset.Now,
            "WARN",
            "message",
            null);
        string withException = LogFormatter.Format(
            DateTimeOffset.Now,
            "ERROR",
            "message",
            new InvalidOperationException("boom"));

        Assert.DoesNotContain("异常", noException);
        Assert.Contains("InvalidOperationException", withException);
        Assert.Contains("boom", withException);
    }
}
