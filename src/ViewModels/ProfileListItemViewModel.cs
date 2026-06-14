using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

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
        bool isFarm,
        string tagsText,
        int passwords,
        int bookmarks,
        double diskMb,
        string searchKey)
    {
        Folder = folder;
        _name = name;
        _email = email;
        _lastTs = lastTs;
        Path = path;
        _isFavorite = isFavorite;
        _isFarm = isFarm;
        _tagsText = tagsText ?? string.Empty;
        _passwords = passwords;
        _bookmarks = bookmarks;
        _diskMb = diskMb;
        SearchKey = searchKey ?? string.Empty;
        ProfileImagePath = ResolveProfileImagePath(path);
    }

    public string Folder { get; }
    public string Path { get; }
    public string SearchKey { get; private set; }
    public string ProfileImagePath { get; private set; }

    private string _name;
    private string _email;
    private long _lastTs;
    private int _passwords;
    private int _bookmarks;
    private double _diskMb;

    public string Name
    {
        get => _name;
        private set
        {
            if (SetProperty(ref _name, value))
            {
                OnPropertyChanged(nameof(ProfileIconText));
                OnPropertyChanged(nameof(NameLine));
                OnPropertyChanged(nameof(ProfileTooltip));
                OnPropertyChanged(nameof(SortNameKey));
            }
        }
    }

    public string Email
    {
        get => _email;
        private set
        {
            if (SetProperty(ref _email, value))
            {
                OnPropertyChanged(nameof(ProfileIconText));
                OnPropertyChanged(nameof(EmailLocal));
                OnPropertyChanged(nameof(EmailLine));
                OnPropertyChanged(nameof(ProfileTooltip));
                OnPropertyChanged(nameof(SortEmailKey));
            }
        }
    }

    public long LastTs
    {
        get => _lastTs;
        private set
        {
            if (SetProperty(ref _lastTs, value))
            {
                OnPropertyChanged(nameof(NameLine));
                OnPropertyChanged(nameof(LastLaunchLine));
                OnPropertyChanged(nameof(LastLaunchDate));
                OnPropertyChanged(nameof(LastLaunchTime));
            }
        }
    }

    public int Passwords
    {
        get => _passwords;
        private set
        {
            if (SetProperty(ref _passwords, value))
            {
                OnPropertyChanged(nameof(StatsLine));
                OnPropertyChanged(nameof(ActivityLine));
                OnPropertyChanged(nameof(PasswordsDisplay));
                OnPropertyChanged(nameof(PasswordsVisibility));
            }
        }
    }

    public int Bookmarks
    {
        get => _bookmarks;
        private set
        {
            if (SetProperty(ref _bookmarks, value))
            {
                OnPropertyChanged(nameof(StatsLine));
                OnPropertyChanged(nameof(ActivityLine));
                OnPropertyChanged(nameof(BookmarksDisplay));
                OnPropertyChanged(nameof(BookmarksVisibility));
            }
        }
    }

    public double DiskMb
    {
        get => _diskMb;
        private set
        {
            if (SetProperty(ref _diskMb, value))
            {
                OnPropertyChanged(nameof(StatsLine));
                OnPropertyChanged(nameof(ActivityLine));
                OnPropertyChanged(nameof(DiskDisplay));
                OnPropertyChanged(nameof(DiskVisibility));
            }
        }
    }

    public void UpdateFrom(
        string name,
        string email,
        long lastTs,
        bool isFavorite,
        bool isFarm,
        string tagsText,
        int passwords,
        int bookmarks,
        double diskMb,
        string searchKey)
    {
        Name = name;
        Email = email;
        LastTs = lastTs;
        IsFavorite = isFavorite;
        IsFarm = isFarm;
        TagsText = tagsText;
        Passwords = passwords;
        Bookmarks = bookmarks;
        DiskMb = diskMb;
        SearchKey = searchKey ?? string.Empty;
        // Сбрасываем IsSelected при обновлении профиля
        IsSelected = false;
        
        var newImagePath = ResolveProfileImagePath(Path);
        if (newImagePath != ProfileImagePath)
        {
            ProfileImagePath = newImagePath;
            OnPropertyChanged(nameof(ProfileImagePath));
            OnPropertyChanged(nameof(ProfileImageUri));
        }
    }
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
    private bool _isFarm;
    private string _tagsText;
    private bool _isSelected;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                OnPropertyChanged(nameof(SelectionBoxBackground));
                OnPropertyChanged(nameof(SelectionBoxBorderBrush));
                OnPropertyChanged(nameof(SelectionGlyphOpacity));
            }
        }
    }

    public bool IsFavorite
    {
        get => _isFavorite;
        set
        {
            if (SetProperty(ref _isFavorite, value))
            {
                OnPropertyChanged(nameof(FavoriteGlyph));
                OnPropertyChanged(nameof(FavoriteButtonBackground));
            }
        }
    }

    public bool IsFarm
    {
        get => _isFarm;
        set
        {
            if (SetProperty(ref _isFarm, value))
            {
                OnPropertyChanged(nameof(FarmButtonBackground));
            }
        }
    }

    public string TagsText
    {
        get => _tagsText;
        set
        {
            if (SetProperty(ref _tagsText, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(TagsDisplay));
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

    public string LastLaunchDate => FormatTimestampPart(LastTs, CultureInfo.CurrentCulture.DateTimeFormat.ShortDatePattern);

    public string LastLaunchTime => FormatTimestampPart(LastTs, CultureInfo.CurrentCulture.DateTimeFormat.LongTimePattern);

    public string EmailLocal
    {
        get
        {
            var email = (Email ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(email))
            {
                return string.Empty;
            }

            var at = email.IndexOf('@', StringComparison.Ordinal);
            var local = at > 0 ? email[..at] : email;
            if (string.IsNullOrWhiteSpace(local))
            {
                return string.Empty;
            }

            return char.ToUpperInvariant(local[0]) + local[1..];
        }
    }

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

    public string ActivityLine
    {
        get
        {
            var passwords = Passwords >= 0 ? Passwords.ToString() : "-";
            var bookmarks = Bookmarks >= 0 ? Bookmarks.ToString() : "-";
            var disk = DiskMb >= 0 ? FormatSize(DiskMb) : "-";
            return $"{passwords} passwords · {bookmarks} bookmarks · {disk}";
        }
    }

    public string ProfileTooltip
    {
        get
        {
            var lines = new List<string>();

            if (!string.IsNullOrWhiteSpace(Folder))
            {
                lines.Add(Folder.Trim());
            }

            if (!string.IsNullOrWhiteSpace(Name))
            {
                lines.Add(Name.Trim());
            }

            if (!string.IsNullOrWhiteSpace(Email))
            {
                lines.Add(Email.Trim());
            }

            return string.Join(Environment.NewLine, lines);
        }
    }

    public string PasswordsDisplay => Passwords >= 0 ? Passwords.ToString() : "-";
    public string BookmarksDisplay => Bookmarks >= 0 ? Bookmarks.ToString() : "-";
    public string DiskDisplay => DiskMb >= 0 ? FormatSize(DiskMb) : "-";

    public Visibility PasswordsVisibility => Visibility.Visible;
    public Visibility BookmarksVisibility => Visibility.Visible;
    public Visibility DiskVisibility => Visibility.Visible;
    public string TagsDisplay => NormalizeTags(TagsText);
    public SolidColorBrush FavoriteButtonBackground => CreateToggleBrush(IsFavorite);
    public SolidColorBrush FarmButtonBackground => CreateToggleBrush(IsFarm);
    public SolidColorBrush SelectionBoxBackground => IsSelected
        ? new SolidColorBrush(Color.FromArgb(0xFF, 0x4C, 0xC2, 0xFF))
        : new SolidColorBrush(Color.FromArgb(0x00, 0x00, 0x00, 0x00));
    public SolidColorBrush SelectionBoxBorderBrush => IsSelected
        ? new SolidColorBrush(Color.FromArgb(0xFF, 0x4C, 0xC2, 0xFF))
        : new SolidColorBrush(Color.FromArgb(0xFF, 0xA0, 0xA0, 0xA0));
    public double SelectionGlyphOpacity => IsSelected ? 1.0 : 0.0;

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
            return DateTimeOffset.FromUnixTimeSeconds(normalized).ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string FormatTimestampPart(long ts, string format)
    {
        if (ts <= 0)
        {
            return string.Empty;
        }

        try
        {
            var normalized = NormalizeUnixTimestamp(ts);
            return DateTimeOffset.FromUnixTimeSeconds(normalized).ToLocalTime().ToString(format, CultureInfo.CurrentCulture);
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

    private static string NormalizeTags(string tagsText)
    {
        if (string.IsNullOrWhiteSpace(tagsText))
        {
            return string.Empty;
        }

        var tags = tagsText
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(static value => !string.IsNullOrWhiteSpace(value));
        return string.Join(", ", tags);
    }

    private static SolidColorBrush CreateToggleBrush(bool isActive)
    {
        return new SolidColorBrush(isActive
            ? Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF)
            : Color.FromArgb(0x00, 0x00, 0x00, 0x00));
    }
}
