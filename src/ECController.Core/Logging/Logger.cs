namespace ECController.Core.Logging;

public static class Logger
{
    private static readonly object Sync = new();

    public static void Info(string message) => Write("INFO", message, null);

    public static void Warn(string message, Exception? ex = null) => Write("WARN", message, ex);

    public static void Error(string message, Exception? ex = null) => Write("ERROR", message, ex);

    private static void Write(string level, string message, Exception? ex)
    {
        try
        {
            string line = LogFormatter.Format(DateTimeOffset.Now, level, message, ex);

            lock (Sync)
            {
                string directory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ECController",
                    "Logs");

                Directory.CreateDirectory(directory);

                string path = Path.Combine(directory, DateTime.Now.ToString("yyyy-MM-dd") + ".log");
                File.AppendAllText(path, line + Environment.NewLine);
            }
        }
        catch
        {
            // 日志失败不能影响主流程。
        }
    }
}
