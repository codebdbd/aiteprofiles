namespace AiteProfiles.Domain.Chrome;

public sealed record CacheProfileEntry
{
    public string Folder { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public long LastTs { get; init; }
    public string Path { get; init; } = string.Empty;
    public string Sig { get; init; } = string.Empty;
    public int Passwords { get; init; } = -1;
    public int Bookmarks { get; init; } = -1;
    public double DiskMb { get; init; } = -1.0;
    public double DiskMbTs { get; init; }
}
