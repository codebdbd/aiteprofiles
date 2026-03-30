using AiteProfiles.Application.Refresh;
using AiteProfiles.Application.Workers;
using AiteProfiles.Domain.Chrome.Contracts;
using AiteProfiles.Domain.Profiles;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using Windows.ApplicationModel.DataTransfer;

namespace AiteProfiles.ViewModels;

public sealed partial class MainViewModel : ViewModelBase, IDisposable
{
    private readonly ProfilesStore _store;
    private readonly IBrowserLaunchActions _chrome;
    private readonly RefreshController _refreshController;
    private readonly ILogger<MainViewModel> _logger;
    private readonly DispatcherQueue _dispatcherQueue;
    private readonly object _favoritePersistSync = new();

    private readonly List<ProfileListItemViewModel> _allProfiles = [];
    private List<ProfileListItemViewModel> _selectedProfiles = [];

    private bool _disposed;
    private bool _initialLoadDone;
    private bool _favoritePersistInflight;
    private bool _favoritePersistPending;
    private bool _favoriteTarget = true;
    private string _searchText = string.Empty;
    private string _statusText = string.Empty;
    private bool _isBusy;
    private int _lastSortColumn = 1;
    private bool _lastSortAscending = true;
    private CancellationTokenSource? _searchDebounceCts;

    public MainViewModel(
        ProfilesStore store,
        IBrowserLaunchActions chrome,
        RefreshController refreshController,
        ILogger<MainViewModel> logger)
    {
        _store = store;
        _chrome = chrome;
        _refreshController = refreshController;
        _logger = logger;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread() ?? throw new InvalidOperationException("DispatcherQueue is unavailable.");

        Title = "Chrome Profiles";
        SearchPlaceholder = "Search by profile, name, or email...";

        FilteredProfiles = new ObservableCollection<ProfileListItemViewModel>();
        FilteredProfiles.CollectionChanged += HandleFilteredProfilesChanged;

        _refreshController.BusyChanged += OnRefreshBusyChanged;
        _refreshController.Refreshed += OnRefreshCompleted;
        _refreshController.Failed += OnRefreshFailed;

        ReloadFromStore();
        ApplyFilterAndSort();
    }

    public string Title { get; }
    public string SearchPlaceholder { get; }
    public ObservableCollection<ProfileListItemViewModel> FilteredProfiles { get; }

    public event Action<string, string>? DialogRequested;
    public event Action? HideWindowRequested;
    public event Action? InitialLoadCompleted;
    public event Action? FocusTableRequested;

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                ScheduleFilterApply();
            }
        }
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                NotifyCommandCanExecuteChanged();
            }
        }
    }

    public bool CanShowOpenSingleActions => !IsBusy && _selectedProfiles.Count > 0;
    public bool CanCopyEmail => !IsBusy && !string.IsNullOrWhiteSpace(GetCurrentProfile()?.Email);
    public bool CanOpenMultiActions => !IsBusy && _selectedProfiles.Count > 1;
    public bool CanToggleFavorite => !IsBusy && _selectedProfiles.Count > 0;

    public string FavoriteMenuText => _favoriteTarget ? "Add to Favorites" : "Remove from Favorites";

    public void RequestInitialRefresh()
    {
        if (_disposed)
        {
            return;
        }

        if (!_initialLoadDone)
        {
            _initialLoadDone = true;
            InitialLoadCompleted?.Invoke();
        }

        // Python parity: run a lightweight startup refresh to update volatile fields
        // (e.g. last launch timestamp) while keeping heavy stats deferred.
        _ = StartRefreshAsync(initial: true);
    }

    public void ApplyFilterAndSort()
    {
        if (_disposed)
        {
            return;
        }

        var query = (SearchText ?? string.Empty).Trim().ToLowerInvariant();
        IEnumerable<ProfileListItemViewModel> source = _allProfiles;

        if (!string.IsNullOrWhiteSpace(query))
        {
            source = source.Where(profile => profile.SearchKey.Contains(query, StringComparison.Ordinal));
        }

        source = _lastSortColumn switch
        {
            2 => SortByTime(source),
            3 => SortByProfile(source),
            4 => SortByEmail(source),
            _ => SortByName(source),
        };

        var sorted = source.ToList();
        ReplaceFilteredCollection(sorted);
        ReconcileSelection();
    }

    public void SetSortColumn(int column)
    {
        if (column == 0)
        {
            return;
        }

        if (_lastSortColumn == column)
        {
            _lastSortAscending = !_lastSortAscending;
        }
        else
        {
            _lastSortColumn = column;
            _lastSortAscending = true;
        }

        ApplyFilterAndSort();
    }

    public void UpdateSelection(IReadOnlyList<ProfileListItemViewModel> selected)
    {
        _selectedProfiles = selected.Where(static item => item is not null).Distinct().ToList();
        UpdateFavoriteTargetForSelection();
        OnPropertyChanged(nameof(CanShowOpenSingleActions));
        OnPropertyChanged(nameof(CanOpenMultiActions));
        OnPropertyChanged(nameof(CanCopyEmail));
        OnPropertyChanged(nameof(CanToggleFavorite));
        OnPropertyChanged(nameof(FavoriteMenuText));
        NotifyCommandCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        await StartRefreshAsync(initial: false).ConfigureAwait(false);
    }

    private bool CanRefresh() => !_disposed && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanHideWindow))]
    private void HideWindow()
    {
        if (IsBusy)
        {
            return;
        }

        HideWindowRequested?.Invoke();
    }

    private bool CanHideWindow() => !_disposed && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenSelectedProfile()
    {
        ExecuteForSelectedProfiles("Failed to Open Profile", static (chrome, folder, _, _) => chrome.OpenProfileInChrome(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenSelectedProfileIncognito()
    {
        ExecuteForSelectedProfiles("Failed to Open Profile", static (chrome, folder, _, _) => chrome.OpenProfileInIncognito(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenSelectedProfiles()
    {
        ExecuteForSelectedProfiles("Failed to Open Profiles", static (chrome, folder, _, _) => chrome.OpenProfileInChrome(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenSelectedFolder()
    {
        ExecuteForSelectedProfiles("Failed to Open Folder", static (chrome, _, path, _) => chrome.OpenFolder(path));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenProfilePicker()
    {
        try
        {
            _chrome.OpenProfilePicker();
            HideWindowRequested?.Invoke();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "OpenProfilePicker failed");
            DialogRequested?.Invoke("Chrome", ex.Message);
        }
    }

    [RelayCommand(CanExecute = nameof(CanCopyEmail))]
    private void CopyEmail()
    {
        var current = GetCurrentProfile();
        if (current is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(current.Email))
        {
            DialogRequested?.Invoke("Email", "This profile has no email address.");
            return;
        }

        var package = new DataPackage();
        package.SetText(current.Email);
        Clipboard.SetContent(package);
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenGemini()
    {
        ExecuteForSelectedProfiles("Failed to Open Profile", static (chrome, folder, _, _) => chrome.OpenGemini(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenGmail()
    {
        ExecuteForSelectedProfiles("Failed to Open Profile", static (chrome, folder, _, _) => chrome.OpenGmail(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenGoogleDrive()
    {
        ExecuteForSelectedProfiles("Failed to Open Profile", static (chrome, folder, _, _) => chrome.OpenGoogleDrive(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenGoogleAccountSettings()
    {
        ExecuteForSelectedProfiles("Failed to Open Profile", static (chrome, folder, _, _) => chrome.OpenGoogleAccountSettings(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void ComposeEmail()
    {
        ExecuteForSelectedProfiles("Failed to Open Profile", static (chrome, folder, _, _) => chrome.OpenGmailCompose(folder));
    }

    [RelayCommand(CanExecute = nameof(CanToggleFavorite))]
    private void ToggleFavoriteForSelection()
    {
        if (IsBusy)
        {
            return;
        }

        var profiles = GetProfilesForAction();
        if (profiles.Count == 0)
        {
            return;
        }

        var errors = new List<string>();
        foreach (var profile in profiles)
        {
            try
            {
                SetFavorite(profile, _favoriteTarget);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to update favorite for {Folder}", profile.Folder);
                errors.Add($"{profile.Folder}: {ex.Message}");
            }
        }

        if (errors.Count > 0)
        {
            DialogRequested?.Invoke("Favorites", string.Join(Environment.NewLine, errors));
        }
    }

    [RelayCommand]
    private void ToggleFavoriteForItem(ProfileListItemViewModel? item)
    {
        if (item is null || IsBusy)
        {
            return;
        }

        var makeFavorite = !item.IsFavorite;
        try
        {
            SetFavorite(item, makeFavorite);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update favorite for {Folder}", item.Folder);
            DialogRequested?.Invoke("Favorites", $"{item.Folder}: {ex.Message}");
        }
    }

    [RelayCommand]
    private void EscapeAction()
    {
        if (!string.IsNullOrWhiteSpace(SearchText))
        {
            SearchText = string.Empty;
            ApplyFilterAndSort();
            return;
        }

        FocusTableRequested?.Invoke();
    }

    private bool CanOpenSingle() => !_disposed && !IsBusy && _selectedProfiles.Count > 0;

    private async Task StartRefreshAsync(bool initial)
    {
        if (_disposed)
        {
            return;
        }

        var started = _refreshController.Start(initial);
        if (!started)
        {
            return;
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    private void OnRefreshBusyChanged(bool busy)
    {
        PostToUi(() =>
        {
            IsBusy = busy;
            StatusText = busy ? "Refreshing profiles..." : string.Empty;
        });
    }

    private void OnRefreshCompleted(bool initial)
    {
        PostToUi(() =>
        {
            ReloadFromStore();
            ApplyFilterAndSort();
            StatusText = string.Empty;

            if (initial && !_initialLoadDone)
            {
                _initialLoadDone = true;
                InitialLoadCompleted?.Invoke();
            }
        });
    }

    private void OnRefreshFailed(string message)
    {
        PostToUi(() =>
        {
            StatusText = string.Empty;
            DialogRequested?.Invoke("Refresh Failed", message);
        });
    }

    private void ReloadFromStore()
    {
        _allProfiles.Clear();

        foreach (var profile in _store.SnapshotProfiles())
        {
            _allProfiles.Add(new ProfileListItemViewModel(
                profile.Folder,
                profile.Name,
                profile.Email,
                profile.LastTs,
                profile.Path,
                profile.IsFavorite,
                profile.Passwords,
                profile.Bookmarks,
                profile.DiskMb,
                profile.SearchKey));
        }
    }

    private void ReplaceFilteredCollection(IReadOnlyList<ProfileListItemViewModel> items)
    {
        FilteredProfiles.CollectionChanged -= HandleFilteredProfilesChanged;
        FilteredProfiles.Clear();
        foreach (var item in items)
        {
            FilteredProfiles.Add(item);
        }

        FilteredProfiles.CollectionChanged += HandleFilteredProfilesChanged;
        OnPropertyChanged(nameof(CanShowOpenSingleActions));
        OnPropertyChanged(nameof(CanOpenMultiActions));
        OnPropertyChanged(nameof(CanCopyEmail));
        OnPropertyChanged(nameof(CanToggleFavorite));
    }

    private void ReconcileSelection()
    {
        if (_selectedProfiles.Count == 0)
        {
            return;
        }

        var selectedKeys = _selectedProfiles
            .Select(static item => BuildKey(item.Folder, item.Path))
            .ToHashSet(StringComparer.Ordinal);

        _selectedProfiles = FilteredProfiles
            .Where(item => selectedKeys.Contains(BuildKey(item.Folder, item.Path)))
            .ToList();

        UpdateFavoriteTargetForSelection();
    }

    private IEnumerable<ProfileListItemViewModel> SortByName(IEnumerable<ProfileListItemViewModel> source)
    {
        if (_lastSortAscending)
        {
            return source
                .OrderByDescending(static profile => profile.IsFavorite)
                .ThenBy(static profile => profile.SortNameKey, StringComparer.Ordinal)
                .ThenBy(static profile => profile.SortFolderKey, StringComparer.Ordinal);
        }

        return source
            .OrderBy(static profile => profile.IsFavorite)
            .ThenByDescending(static profile => profile.SortNameKey, StringComparer.Ordinal)
            .ThenByDescending(static profile => profile.SortFolderKey, StringComparer.Ordinal);
    }

    private IEnumerable<ProfileListItemViewModel> SortByEmail(IEnumerable<ProfileListItemViewModel> source)
    {
        if (_lastSortAscending)
        {
            return source
                .OrderByDescending(static profile => profile.IsFavorite)
                .ThenBy(static profile => profile.SortEmailKey, StringComparer.Ordinal)
                .ThenByDescending(static profile => profile.LastTs);
        }

        return source
            .OrderBy(static profile => profile.IsFavorite)
            .ThenByDescending(static profile => profile.SortEmailKey, StringComparer.Ordinal)
            .ThenBy(static profile => profile.LastTs);
    }

    private IEnumerable<ProfileListItemViewModel> SortByTime(IEnumerable<ProfileListItemViewModel> source)
    {
        if (_lastSortAscending)
        {
            return source
                .OrderByDescending(static profile => profile.IsFavorite)
                .ThenBy(static profile => profile.LastTs)
                .ThenBy(static profile => profile.SortNameKey, StringComparer.Ordinal);
        }

        return source
            .OrderBy(static profile => profile.IsFavorite)
            .ThenByDescending(static profile => profile.LastTs)
            .ThenBy(static profile => profile.SortNameKey, StringComparer.Ordinal);
    }

    private IEnumerable<ProfileListItemViewModel> SortByProfile(IEnumerable<ProfileListItemViewModel> source)
    {
        if (_lastSortAscending)
        {
            return source
                .OrderByDescending(static profile => profile.IsFavorite)
                .ThenBy(static profile => GetProfileSortBucket(profile.Folder))
                .ThenBy(static profile => GetProfileSortNumber(profile.Folder))
                .ThenBy(static profile => profile.SortFolderKey, StringComparer.Ordinal)
                .ThenBy(static profile => profile.SortNameKey, StringComparer.Ordinal);
        }

        return source
            .OrderBy(static profile => profile.IsFavorite)
            .ThenByDescending(static profile => GetProfileSortBucket(profile.Folder))
            .ThenByDescending(static profile => GetProfileSortNumber(profile.Folder))
            .ThenByDescending(static profile => profile.SortFolderKey, StringComparer.Ordinal)
            .ThenBy(static profile => profile.SortNameKey, StringComparer.Ordinal);
    }

    private static int GetProfileSortBucket(string folder)
    {
        var value = (folder ?? string.Empty).Trim();
        if (value.Equals("Default", StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        return TryParseProfileNumber(value, out _) ? 1 : 2;
    }

    private static int GetProfileSortNumber(string folder)
    {
        var value = (folder ?? string.Empty).Trim();
        return TryParseProfileNumber(value, out var number) ? number : int.MaxValue;
    }

    private static bool TryParseProfileNumber(string folder, out int number)
    {
        number = 0;
        if (!folder.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var suffix = folder["Profile ".Length..].Trim();
        return int.TryParse(suffix, out number);
    }

    private void ExecuteForSelectedProfiles(
        string errorTitle,
        Action<IBrowserLaunchActions, string, string, string> action)
    {
        if (IsBusy)
        {
            return;
        }

        var profiles = GetProfilesForAction();
        if (profiles.Count == 0)
        {
            return;
        }

        var errors = new List<string>();
        foreach (var profile in profiles)
        {
            try
            {
                action(_chrome, profile.Folder, profile.Path, profile.Email);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process profile {Folder}", profile.Folder);
                errors.Add($"{profile.Folder}: {ex.Message}");
            }
        }

        if (errors.Count > 0)
        {
            DialogRequested?.Invoke(errorTitle, string.Join(Environment.NewLine, errors));
            return;
        }

        HideWindowRequested?.Invoke();
    }

    private List<ProfileListItemViewModel> GetProfilesForAction()
    {
        if (_selectedProfiles.Count > 0)
        {
            return [.. _selectedProfiles];
        }

        var current = GetCurrentProfile();
        return current is null ? [] : [current];
    }

    private ProfileListItemViewModel? GetCurrentProfile()
    {
        if (_selectedProfiles.Count > 0)
        {
            return _selectedProfiles[0];
        }

        return null;
    }

    private void SetFavorite(ProfileListItemViewModel item, bool value)
    {
        var key = BuildKey(item.Folder, item.Path);
        var previous = item.IsFavorite;
        item.IsFavorite = value;

        try
        {
            _store.MarkFavorite(item.Folder, item.Path, value, persist: false);
            var match = _allProfiles.FirstOrDefault(profile =>
                string.Equals(BuildKey(profile.Folder, profile.Path), key, StringComparison.Ordinal));
            if (match is not null)
            {
                match.IsFavorite = value;
            }

            EnqueueFavoritePersist();
            ApplyFilterAndSort();
        }
        catch
        {
            item.IsFavorite = previous;
            throw;
        }
    }

    private void EnqueueFavoritePersist()
    {
        lock (_favoritePersistSync)
        {
            if (_favoritePersistInflight)
            {
                _favoritePersistPending = true;
                return;
            }

            _favoritePersistInflight = true;
            _favoritePersistPending = false;
        }

        var worker = new AsyncFavoriteWorker(_store, _logger);
        worker.Done += OnFavoritePersistDone;
        worker.Fail += OnFavoritePersistFail;
        _ = worker.RunOnBackgroundAsync();
    }

    private void OnFavoritePersistDone()
    {
        PostToUi(HandleFavoritePersistFinished);
    }

    private void OnFavoritePersistFail(string message)
    {
        PostToUi(() =>
        {
            _logger.LogError("Favorite persistence failed: {Message}", message);
            HandleFavoritePersistFinished();
        });
    }

    private void HandleFavoritePersistFinished()
    {
        var startAnother = false;
        lock (_favoritePersistSync)
        {
            _favoritePersistInflight = false;
            if (_favoritePersistPending)
            {
                _favoritePersistPending = false;
                startAnother = true;
            }
        }

        if (startAnother)
        {
            EnqueueFavoritePersist();
        }
    }

    private void UpdateFavoriteTargetForSelection()
    {
        if (_selectedProfiles.Count == 0)
        {
            _favoriteTarget = true;
            return;
        }

        var allFavorites = _selectedProfiles.All(static profile => profile.IsFavorite);
        _favoriteTarget = !allFavorites;
    }

    private static string BuildKey(string folder, string path) => $"{folder}::{path}";

    private void NotifyCommandCanExecuteChanged()
    {
        RefreshCommand.NotifyCanExecuteChanged();
        HideWindowCommand.NotifyCanExecuteChanged();
        OpenSelectedProfileCommand.NotifyCanExecuteChanged();
        OpenSelectedProfileIncognitoCommand.NotifyCanExecuteChanged();
        OpenSelectedProfilesCommand.NotifyCanExecuteChanged();
        OpenSelectedFolderCommand.NotifyCanExecuteChanged();
        OpenProfilePickerCommand.NotifyCanExecuteChanged();
        CopyEmailCommand.NotifyCanExecuteChanged();
        OpenGeminiCommand.NotifyCanExecuteChanged();
        OpenGmailCommand.NotifyCanExecuteChanged();
        OpenGoogleDriveCommand.NotifyCanExecuteChanged();
        OpenGoogleAccountSettingsCommand.NotifyCanExecuteChanged();
        ComposeEmailCommand.NotifyCanExecuteChanged();
        ToggleFavoriteForSelectionCommand.NotifyCanExecuteChanged();
        ToggleFavoriteForItemCommand.NotifyCanExecuteChanged();
    }

    private void HandleFilteredProfilesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _ = sender;
        _ = e;
        OnPropertyChanged(nameof(CanShowOpenSingleActions));
        OnPropertyChanged(nameof(CanOpenMultiActions));
        OnPropertyChanged(nameof(CanCopyEmail));
        OnPropertyChanged(nameof(CanToggleFavorite));
    }

    private void PostToUi(Action action)
    {
        if (_dispatcherQueue.HasThreadAccess)
        {
            action();
            return;
        }

        _ = _dispatcherQueue.TryEnqueue(() => action());
    }

    private void ScheduleFilterApply()
    {
        _searchDebounceCts?.Cancel();
        _searchDebounceCts?.Dispose();
        _searchDebounceCts = new CancellationTokenSource();
        var token = _searchDebounceCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(220, token).ConfigureAwait(false);
                if (!token.IsCancellationRequested)
                {
                    PostToUi(ApplyFilterAndSort);
                }
            }
            catch (OperationCanceledException)
            {
                // latest search update wins
            }
        }, token);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        FilteredProfiles.CollectionChanged -= HandleFilteredProfilesChanged;
        _refreshController.BusyChanged -= OnRefreshBusyChanged;
        _refreshController.Refreshed -= OnRefreshCompleted;
        _refreshController.Failed -= OnRefreshFailed;
        _searchDebounceCts?.Cancel();
        _searchDebounceCts?.Dispose();
    }
}
