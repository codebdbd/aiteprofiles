using System.Collections.Generic;

namespace AiteProfiles.Models;

public sealed class Snippet
{
    public string Name { get; set; } = string.Empty;
    public List<string> Urls { get; set; } = [];
    public List<string> Tags { get; set; } = [];
}
