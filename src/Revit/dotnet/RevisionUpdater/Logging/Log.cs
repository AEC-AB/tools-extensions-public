using LightInject;
using System.IO;

namespace RevisionUpdater.Logging;

public interface ILog
{
    void Error(Exception exception, string message);
    void Error(string message);
    void Trace(Exception exception, string message);
    void Trace(string message);
    void Warn(string message);
    void Warn(Exception exception, string message);
}

public class Log : ILog
{
    private readonly NLog.Logger _logger = NLog.LogManager.GetCurrentClassLogger();

    public void Error(Exception exception, string message)
    {
        _logger.Error(exception, message);
    }

    public void Error(string message)
    {
        _logger.Error(message);
    }

    public void Trace(Exception exception, string message)
    {
        _logger.Trace(exception, message);
    }

    public void Trace(string message)
    {
        _logger.Trace(message);
    }

    public void Warn(string message)
    {
        _logger.Warn(message);
    }

    public void Warn(Exception exception, string message)
    {
        _logger.Warn(exception, message);
    }
}

public static class ServiceLoggerExtensions
{
    public static void AddLogging(this ServiceContainer services)
    {
        ConfigureLogging();
        services.Register<ILog, Log>();

        try
        {
            NLog.LogManager.GetCurrentClassLogger().Info($"RevisionUpdater log path: {GetLogFilePath()}");
        }
        catch
        {
            // Ignore startup logging failures.
        }
    }

    private static void ConfigureLogging()
    {
        if (NLog.LogManager.Configuration is not null)
            return;

        var config = new NLog.Config.LoggingConfiguration();

        var fileTarget = new NLog.Targets.FileTarget("revisionupdater-file")
        {
            FileName = GetLogFilePath(),
            Layout = "${longdate}|${level:uppercase=true}|${logger}|${message}${onexception:${newline}${exception:format=tostring}}",
            ArchiveAboveSize = 5_000_000,
            MaxArchiveFiles = 5,
            ConcurrentWrites = true,
            KeepFileOpen = false,
            CreateDirs = true,
        };

        config.AddTarget(fileTarget);
        config.AddRule(NLog.LogLevel.Trace, NLog.LogLevel.Fatal, fileTarget);
        NLog.LogManager.Configuration = config;
    }

    public static string GetLogFilePath()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localAppData, "RevisionUpdater", "Logs", "revisionupdater.log");
    }
}