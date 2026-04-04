namespace AiteProfiles.Domain.Profiles;

public sealed record Profile
{
    public required string Folder { get; init; }
    public required string Name { get; init; }
    public required string Email { get; init; }
    public required long LastTs { get; init; }
    public required string Path { get; init; }
    public bool IsFavorite { get; init; }
    public bool IsFarm { get; init; }
    public string TagsText { get; init; } = string.Empty;
    public int Passwords { get; init; } = -1;
    public int Bookmarks { get; init; } = -1;
    public double DiskMb { get; init; } = -1.0;
    public string SearchKey { get; init; } = string.Empty;
}
