using System;
using System.IO;
using System.Text;

namespace AiteProfiles.Core.IO;

public static class AtomicFileWriter
{
    public static void WriteText(string path, string data, Encoding? encoding = null)
    {
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidOperationException($"Cannot resolve directory for '{path}'.");
        }

        Directory.CreateDirectory(directory);
        var tempPath = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        var textEncoding = encoding ?? new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        try
        {
            using (var stream = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, textEncoding))
            {
                writer.NewLine = "\n";
                writer.Write(data);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            File.Move(tempPath, fullPath, overwrite: true);
        }
        catch
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // best-effort cleanup
            }

            throw;
        }
    }
}
