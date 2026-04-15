using AiteProfiles.Core.Configuration;
using System;
using System.IO;
using System.Text;

namespace AiteProfiles.Core.Diagnostics;

internal static class StartupDiagnostics
{
    public static void RotateLogs(long maxSizeInBytes = 10 * 1024 * 1024)
    {
        try
        {
            if (File.Exists(AppConfig.LogFile))
            {
                var info = new FileInfo(AppConfig.LogFile);
                if (info.Length > maxSizeInBytes)
                {
                    var backupFile = AppConfig.LogFile + ".bak";
                    if (File.Exists(backupFile))
                    {
                        File.Delete(backupFile);
                    }
                    File.Move(AppConfig.LogFile, backupFile);
                }
            }
        }
        catch
        {
            // Logging rotation should never crash the app.
        }
    }

    public static void Write(string stage, Exception? ex = null, string? message = null)
    {
        try
        {
            Directory.CreateDirectory(AppConfig.AppDataDir);

            var builder = new StringBuilder();
            builder.Append('[')
                .Append(DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz"))
                .Append("] ")
                .Append(stage);

            if (!string.IsNullOrWhiteSpace(message))
            {
                builder.Append(" :: ").Append(message);
            }

            if (ex is not null)
            {
                builder.AppendLine();
                builder.AppendLine(ex.ToString());
            }

            builder.AppendLine();
            File.AppendAllText(AppConfig.LogFile, builder.ToString(), Encoding.UTF8);
        }
        catch
        {
            // Startup diagnostics must never crash the app.
        }
    }
}
