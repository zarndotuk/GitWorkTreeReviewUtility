namespace WorktreeReviewTool.Utilities;

public enum LogLevel
{
    Info,
    Command,
    Success,
    Warning,
    Error
}

public sealed class AppLogger
{
    public event Action<LogLevel, string>? Logged;

    public void Command(string message) => Write(LogLevel.Command, message);

    public void Success(string message) => Write(LogLevel.Success, message);

    public void Warning(string message) => Write(LogLevel.Warning, message);

    public void Error(string message) => Write(LogLevel.Error, message);

    public void Info(string message) => Write(LogLevel.Info, message);

    private void Write(LogLevel level, string message) => Logged?.Invoke(level, message.Trim('\r', '\n'));
}
