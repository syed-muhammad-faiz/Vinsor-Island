namespace VinsorIsland.Core.Diagnostics;

public interface IAppLogger
{
    void Info(string message);
    void Warn(string message);
    void Error(string message, Exception? exception = null);
}

public static class AppLog
{
    private static IAppLogger _logger = new NullLogger();

    public static void Attach(IAppLogger logger) => _logger = logger;

    public static void Info(string message) => _logger.Info(message);
    public static void Warn(string message) => _logger.Warn(message);
    public static void Error(string message, Exception? exception = null) => _logger.Error(message, exception);

    private sealed class NullLogger : IAppLogger
    {
        public void Info(string message) { }
        public void Warn(string message) { }
        public void Error(string message, Exception? exception = null) { }
    }
}
