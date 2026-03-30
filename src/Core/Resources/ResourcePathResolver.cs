using System;
using System.Collections.Generic;
using System.IO;

namespace AiteProfiles.Core.Resources;

public static class ResourcePathResolver
{
    private const int AncestorProbeDepth = 8;

    public static string Resolve(string relativePath)
    {
        var rel = (relativePath ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(rel))
        {
            return AppContext.BaseDirectory;
        }

        var candidates = new List<string>();
        AddCandidates(candidates, AppContext.BaseDirectory, rel);
        AddCandidates(candidates, Environment.CurrentDirectory, rel);

        foreach (var candidate in candidates)
        {
            if (Directory.Exists(candidate) || File.Exists(candidate))
            {
                return candidate;
            }
        }

        return Path.Combine(AppContext.BaseDirectory, rel);
    }

    private static void AddCandidates(List<string> target, string? start, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(start))
        {
            return;
        }

        var current = new DirectoryInfo(start);
        for (var i = 0; i < AncestorProbeDepth && current is not null; i++)
        {
            var candidate = Path.Combine(current.FullName, relativePath);
            if (!target.Contains(candidate, StringComparer.OrdinalIgnoreCase))
            {
                target.Add(candidate);
            }

            current = current.Parent;
        }
    }
}
