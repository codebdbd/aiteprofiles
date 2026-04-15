using Microsoft.Extensions.Logging;
using AiteProfiles.Core.Configuration;
using System;
using System.IO;
using System.Text;

namespace AiteProfiles.Core.Diagnostics;

public sealed class FileLoggerProvider : ILoggerProvider
{
    public ILogger CreateLogger(string categoryName) => new FileLogger(categoryName);

    public void Dispose() { }

    private sealed class FileLogger : ILogger
    {
        private readonly string _categoryName;
        private static readonly object _lock = new();

        public FileLogger(string categoryName)
        {
            _categoryName = categoryName;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;

            var message = formatter(state, exception);
            var logEntry = $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff}] [{logLevel}] [{_categoryName}] {message}";

            if (exception != null)
            {
                logEntry += Environment.NewLine + exception;
            }

            lock (_lock)
            {
                try
                {
                    Directory.CreateDirectory(AppConfig.AppDataDir);
                    File.AppendAllText(AppConfig.LogFile, logEntry + Environment.NewLine, Encoding.UTF8);
                }
                catch
                {
                    // Ignore logging errors
                }
            }
        }
    }
}
