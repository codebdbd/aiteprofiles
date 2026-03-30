using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;

namespace AiteProfiles.ViewModels;

public sealed class ProfileListItemViewModel : ViewModelBase
{
    private const string ChromeProfilePictureFileName = "Google Profile Picture.png";

    public ProfileListItemViewModel(
        string folder,
        string name,
        string email,
        long lastTs,
        string path,
        bool isFavorite,
        int passwords,
        int bookmarks,
        double diskMb,
        string searchKey)
    {
        Folder = folder;
        Name = name;
        Email = email;
        LastTs = lastTs;
        Path = path;
        _isFavorite = isFavorite;
        Passwords = passwords;
        Bookmarks = bookmarks;
        DiskMb = diskMb;
        SearchKey = searchKey ?? string.Empty;
        ProfileImagePath = ResolveProfileImagePath(path);
    }

    public string Folder { get; }
    public string Name { get; }
    public string Email { get; }
    public long LastTs { get; }
    public string Path { get; }
    public int Passwords { get; }
    public int Bookmarks { get; }
    public double DiskMb { get; }
    public string SearchKey { get; }
    public string ProfileImagePath { get; }
    public string ProfileImageUri
    {
        get
        {
            if (string.IsNullOrWhiteSpace(ProfileImagePath))
            {
                return string.Empty;
            }

            return Uri.TryCreate(ProfileImagePath, UriKind.Absolute, out var uri)
                ? uri.AbsoluteUri
                : string.Empty;
        }
    }

    private bool _isFavorite;
    public bool IsFavorite
    {
        get => _isFavorite;
        set
        {
            if (SetProperty(ref _isFavorite, value))
            {
                OnPropertyChanged(nameof(FavoriteGlyph));
            }
        }
    }

    public string FavoriteGlyph => IsFavorite ? "\u2605" : "\u2606";
    public string ProfileIconText
    {
        get
        {
            var folder = (Folder ?? string.Empty).Trim();
            if (folder.Equals("Default", StringComparison.Ordinal))
            {
                return "D";
            }

            var source = (Name ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(source))
            {
                source = (Email ?? string.Empty).Trim();
            }

            if (string.IsNullOrWhiteSpace(source))
            {
                source = folder;
            }

            if (string.IsNullOrWhiteSpace(source))
            {
                return "?";
            }

            return source[..1].ToUpperInvariant();
        }
    }

    public string NameLine
    {
        get
        {
            var primary = (Name ?? string.Empty).Trim();
            var dt = FormatTimestamp(LastTs);
            if (string.IsNullOrWhiteSpace(primary))
            {
                return dt;
            }

            if (string.IsNullOrWhiteSpace(dt))
            {
                return primary;
            }

            return $"{primary}\n{dt}";
        }
    }

    public string LastLaunchLine => FormatTimestamp(LastTs);

    public string EmailLine
    {
        get
        {
            var folder = (Folder ?? string.Empty).Trim();
            var email = (Email ?? string.Empty).Trim();
            var emailLocal = string.Empty;
            if (!string.IsNullOrWhiteSpace(email))
            {
                var at = email.IndexOf('@', StringComparison.Ordinal);
                emailLocal = at > 0 ? email[..at] : email;
            }

            if (string.IsNullOrWhiteSpace(folder))
            {
                return emailLocal;
            }

            if (string.IsNullOrWhiteSpace(emailLocal))
            {
                return folder;
            }

            return $"{folder}\n{emailLocal}";
        }
    }

    public string StatsLine
    {
        get
        {
            var passwords = Passwords >= 0 ? Passwords.ToString() : "-";
            var bookmarks = Bookmarks >= 0 ? Bookmarks.ToString() : "-";
            var disk = DiskMb >= 0 ? FormatSize(DiskMb) : "-";
            return $"Passwords: {passwords}   Bookmarks: {bookmarks}   Disk: {disk}";
        }
    }

    public string PasswordsDisplay => Passwords >= 0 ? Passwords.ToString() : "-";
    public string BookmarksDisplay => Bookmarks >= 0 ? Bookmarks.ToString() : "-";
    public string DiskDisplay => DiskMb >= 0 ? FormatSize(DiskMb) : "-";

    public string SortNameKey => (Name ?? string.Empty).Trim().ToLowerInvariant();
    public string SortFolderKey => (Folder ?? string.Empty).Trim().ToLowerInvariant();
    public string SortEmailKey => (Email ?? string.Empty).Trim().ToLowerInvariant();

    private static string FormatTimestamp(long ts)
    {
        if (ts <= 0)
        {
            return string.Empty;
        }

        try
        {
            var normalized = NormalizeUnixTimestamp(ts);
            return DateTimeOffset.FromUnixTimeSeconds(normalized).ToLocalTime().ToString("dd.MM.yy | HH:mm:ss");
        }
        catch
        {
            return string.Empty;
        }
    }

    private static long NormalizeUnixTimestamp(long raw)
    {
        // Accept both seconds and milliseconds timestamps from mixed cache/runtime sources.
        return raw > 9_999_999_999L ? raw / 1000L : raw;
    }

    private static string FormatSize(double mb)
    {
        if (mb >= 1024)
        {
            return $"{mb / 1024.0:0.0} GB";
        }

        return $"{mb:0} MB";
    }

    private static string ResolveProfileImagePath(string profilePath)
    {
        if (string.IsNullOrWhiteSpace(profilePath))
        {
            return string.Empty;
        }

        try
        {
            var picturePath = System.IO.Path.Combine(profilePath, ChromeProfilePictureFileName);
            return File.Exists(picturePath) ? picturePath : string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }
}
