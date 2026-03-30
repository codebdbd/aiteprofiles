namespace AiteProfiles.Domain.Chrome;

public sealed record ProfileScanRow
{
    public required string Folder { get; init; }
    public required string Name { get; init; }
    public required string Email { get; init; }
    public required long LastTs { get; init; }
    public required string Path { get; init; }
    public string Sig { get; init; } = string.Empty;
    public int Passwords { get; init; } = -1;
    public int Bookmarks { get; init; } = -1;
    public double DiskMb { get; init; } = -1.0;
    public double DiskMbTs { get; init; }
}
