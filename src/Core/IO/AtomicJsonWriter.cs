using System;
using System.Text.Json;
using System.Text.Encodings.Web;

namespace AiteProfiles.Core.IO;

public static class AtomicJsonWriter
{
    private static readonly JsonSerializerOptions CompactJsonOptions = new()
    {
        WriteIndented = false,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static void Write<T>(string path, T payload)
    {
        var json = JsonSerializer.Serialize(payload, CompactJsonOptions);
        AtomicFileWriter.WriteText(path, json);
    }
}
