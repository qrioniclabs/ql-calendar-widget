using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;

namespace Qrionic.CalendarWidget.Core.Logging;

/// <summary>
/// Minimal, dependency-free rolling file logger: one file per day, size-capped, old files pruned.
/// Never log secrets or event contents – use <see cref="Security.Redaction"/> for URLs.
/// </summary>
public sealed class FileLoggerProvider : ILoggerProvider
{
    private readonly string _directory;
    private readonly LogLevel _minLevel;
    private readonly long _maxBytesPerFile;
    private readonly int _retainDays;
    private readonly Lock _gate = new();
    private StreamWriter? _writer;
    private string? _currentPath;

    public FileLoggerProvider(string directory, LogLevel minLevel = LogLevel.Information, long maxBytesPerFile = 2 * 1024 * 1024, int retainDays = 7)
    {
        _directory = directory;
        _minLevel = minLevel;
        _maxBytesPerFile = maxBytesPerFile;
        _retainDays = retainDays;
        Prune();
    }

    public string Directory => _directory;

    public ILogger CreateLogger(string categoryName) => new FileLogger(this, ShortCategory(categoryName));

    public void Dispose()
    {
        lock (_gate)
        {
            _writer?.Dispose();
            _writer = null;
        }
    }

    internal void Write(LogLevel level, string category, string message, Exception? exception)
    {
        if (level < _minLevel)
        {
            return;
        }

        var line = new StringBuilder()
            .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture))
            .Append(' ').Append(LevelTag(level))
            .Append(' ').Append(category)
            .Append(": ").Append(message);
        if (exception is not null)
        {
            // Type and stack only – exception messages may contain URLs.
            line.AppendLine().Append("    ").Append(exception.GetType().FullName).AppendLine()
                .Append(exception.StackTrace);
        }

        lock (_gate)
        {
            try
            {
                EnsureWriter();
                _writer!.WriteLine(line.ToString());
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Logging must never crash the app.
            }
        }
    }

    private void EnsureWriter()
    {
        var path = Path.Combine(_directory, $"app-{DateTime.Now:yyyyMMdd}.log");
        if (_writer is not null && path == _currentPath && _writer.BaseStream.Length < _maxBytesPerFile)
        {
            return;
        }

        _writer?.Dispose();
        System.IO.Directory.CreateDirectory(_directory);
        if (File.Exists(path) && new FileInfo(path).Length >= _maxBytesPerFile)
        {
            File.Move(path, path + ".old", overwrite: true);
        }

        _writer = new StreamWriter(new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite), Encoding.UTF8) { AutoFlush = true };
        _currentPath = path;
    }

    private void Prune()
    {
        try
        {
            if (!System.IO.Directory.Exists(_directory))
            {
                return;
            }

            var cutoff = DateTime.Now.AddDays(-_retainDays);
            foreach (var file in System.IO.Directory.EnumerateFiles(_directory, "app-*.log*"))
            {
                if (File.GetLastWriteTime(file) < cutoff)
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best effort.
        }
    }

    private static string LevelTag(LogLevel level) => level switch
    {
        LogLevel.Trace => "TRC",
        LogLevel.Debug => "DBG",
        LogLevel.Information => "INF",
        LogLevel.Warning => "WRN",
        LogLevel.Error => "ERR",
        LogLevel.Critical => "CRT",
        _ => "---",
    };

    private static string ShortCategory(string category)
    {
        var idx = category.LastIndexOf('.');
        return idx >= 0 ? category[(idx + 1)..] : category;
    }

    private sealed class FileLogger(FileLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= provider._minLevel;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
            {
                provider.Write(logLevel, category, formatter(state, exception), exception);
            }
        }
    }
}
