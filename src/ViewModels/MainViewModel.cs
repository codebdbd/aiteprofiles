using AiteProfiles.Application.Refresh;
using AiteProfiles.Application.Workers;
using AiteProfiles.Core.Localization;
using AiteProfiles.Domain.Chrome.Contracts;
using AiteProfiles.Models;
using AiteProfiles.Domain.Profiles;
using AiteProfiles.Services;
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
    private readonly QuickLinkSelectionService _quickLinkSelectionService;
    private readonly RotationStateService _rotationStateService;
    private readonly ILogger<MainViewModel> _logger;
    private readonly DispatcherQueue? _dispatcherQueue;
    private readonly object _favoritePersistSync = new();

    private readonly List<ProfileListItemViewModel> _allProfiles = [];
    private List<ProfileListItemViewModel> _selectedProfiles = [];
    private ProfileListItemViewModel? _contextProfile;

    private bool _disposed;
    private bool _initialLoadDone;
    private bool _suppressRefreshErrors;
    private bool _favoritePersistInflight;
    private bool _favoritePersistPending;
    private bool _favoriteTarget = true;
    private string _searchText = string.Empty;
    private string _statusText = string.Empty;
    private bool _rotationEnabled;
    private bool _isBusy;
    private ProfileCategoryTab _activeCategory = ProfileCategoryTab.All;
    private int _lastSortColumn = 4;
    private bool _lastSortAscending = true;
    private CancellationTokenSource? _searchDebounceCts;
    public MainViewModel(
        ProfilesStore store,
        IBrowserLaunchActions chrome,
        RefreshController refreshController,
        QuickLinkSelectionService quickLinkSelectionService,
        RotationStateService rotationStateService,
        ILogger<MainViewModel> logger)
    {
        _store = store;
        _chrome = chrome;
        _refreshController = refreshController;
        _quickLinkSelectionService = quickLinkSelectionService;
        _rotationStateService = rotationStateService;
        _logger = logger;
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
        _rotationEnabled = _rotationStateService.GetEnabled();

        Title = AppText.Get("Main.Title");
        SearchPlaceholder = AppText.Get("Main.SearchPlaceholder");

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
    public event Action<string>? QuickLinkPostLaunchInputRequested;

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

    public bool RotationEnabled
    {
        get => _rotationEnabled;
        set
        {
            if (SetProperty(ref _rotationEnabled, value))
            {
                _rotationStateService.SetEnabled(value);
                if (value)
                {
                    PersistRotationOrderSnapshot();
                }
                StartLaunchCommand.NotifyCanExecuteChanged();
            }
        }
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

    public ProfileListItemViewModel? ContextProfile
    {
        get => _contextProfile;
        set
        {
            if (SetProperty(ref _contextProfile, value))
            {
                NotifyCommandCanExecuteChanged();
            }
        }
    }

    public bool CanShowOpenSingleActions => !IsBusy && (_selectedProfiles.Count > 0 || ContextProfile is not null);
    public bool CanCopyEmail => !IsBusy && !string.IsNullOrWhiteSpace(GetCurrentProfile()?.Email);
    public bool CanOpenMultiActions => !IsBusy && _selectedProfiles.Count > 1;
    public bool CanToggleFavorite => !IsBusy && (_selectedProfiles.Count > 0 || ContextProfile is not null);
    public string SelectedProfileFolder => GetCurrentProfile()?.Folder ?? string.Empty;

    public string FavoriteMenuText => _favoriteTarget ? AppText.Get("Main.Favorite.Add") : AppText.Get("Main.Favorite.Remove");
    public ProfileCategoryTab ActiveCategory
    {
        get => _activeCategory;
        private set
        {
            if (SetProperty(ref _activeCategory, value))
            {
                ApplyFilterAndSort();
            }
        }
    }

    public void RequestInitialRefresh()
    {
        // Profile refresh is intentionally not triggered on startup.
        // It runs silently after a user launch action.
    }

    public void ApplyFilterAndSort()
    {
        if (_disposed)
        {
            return;
        }

        var query = (SearchText ?? string.Empty).Trim().ToLowerInvariant();
        IEnumerable<ProfileListItemViewModel> source = _allProfiles;

        source = ActiveCategory switch
        {
            ProfileCategoryTab.Favorites => source.Where(static profile => profile.IsFavorite),
            ProfileCategoryTab.Farm => source.Where(static profile => profile.IsFarm),
            _ => source,
        };

        if (!string.IsNullOrWhiteSpace(query))
        {
            source = source.Where(profile => profile.SearchKey.Contains(query, StringComparison.Ordinal));
        }

        source = _lastSortColumn switch
        {
            2 => SortByTime(source),
            4 => SortByProfile(source),
            _ => SortByEmail(source),
        };

        var sorted = source.ToList();
        NormalizeFlagSelectionToVisibleScope(sorted);
        ReplaceFilteredCollection(sorted);
        ReconcileSelection();
    }

    public void SetSortColumn(int column)
    {
        if (column is not 2 and not 4)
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
        
        // Use PostToUi to batch property changes and command updates
        PostToUi(() =>
        {
            OnPropertyChanged(nameof(CanShowOpenSingleActions));
            OnPropertyChanged(nameof(CanOpenMultiActions));
            OnPropertyChanged(nameof(CanCopyEmail));
            OnPropertyChanged(nameof(CanToggleFavorite));
            OnPropertyChanged(nameof(SelectedProfileFolder));
            OnPropertyChanged(nameof(FavoriteMenuText));
            StartLaunchCommand.NotifyCanExecuteChanged();
            NotifyCommandCanExecuteChanged();
        });
    }

    public void SetActiveCategory(ProfileCategoryTab category)
    {
        ActiveCategory = category;
    }

    public CategorySelectionState GetSelectedCategoryState()
    {
        var profiles = GetProfilesForAction();
        if (profiles.Count == 0)
        {
            return new CategorySelectionState(false, false);
        }

        return new CategorySelectionState(
            profiles.All(static profile => profile.IsFavorite),
            profiles.All(static profile => profile.IsFarm));
    }

    public void ApplyCategoriesToSelection(bool favorites, bool farm)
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

        foreach (var profile in profiles)
        {
            SetFavorite(profile, favorites);
            SetFarm(profile, farm);
        }

        _store.PersistFarm();
        ApplyFilterAndSort();
    }

    [RelayCommand(CanExecute = nameof(CanRefresh))]
    private async Task RefreshAsync()
    {
        await StartRefreshAsync(initial: false).ConfigureAwait(false);
    }

    private bool CanRefresh() => !_disposed && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanStartLaunch))]
    private void StartLaunch()
    {
        var launched = false;
        if (RotationEnabled)
        {
            var nextProfile = GetNextRotationProfile();
            if (nextProfile is null)
            {
                return;
            }

            launched = ExecuteOpenWithQuickLink(
                [nextProfile],
                errorTitle: AppText.Get("Main.Error.OpenProfile"),
                defaultAction: static (chrome, folder) => chrome.OpenProfileInChrome(folder));
            if (launched)
            {
                PersistRotationOrderSnapshot();
                _rotationStateService.SetLastProfileKey(BuildKey(nextProfile.Folder, nextProfile.Path));
            }

        }
        else
        {
            launched = ExecuteOpenWithQuickLink(
                GetProfilesForAction(includeContextProfile: false),
                errorTitle: AppText.Get("Main.Error.OpenProfile"),
                defaultAction: static (chrome, folder) => chrome.OpenProfileInChrome(folder));
        }

    }

    private bool CanStartLaunch()
    {
        if (_disposed || IsBusy)
        {
            return false;
        }

        return RotationEnabled ? FilteredProfiles.Count > 0 : GetProfilesForAction(includeContextProfile: false).Count > 0;
    }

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
        _ = ExecuteOpenWithQuickLink(
            GetProfilesForAction(),
            errorTitle: AppText.Get("Main.Error.OpenProfile"),
            defaultAction: static (chrome, folder) => chrome.OpenProfileInChrome(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenSelectedProfileIncognito()
    {
        ExecuteForSelectedProfiles(AppText.Get("Main.Error.OpenProfile"), static (chrome, folder, _, _) => chrome.OpenProfileInIncognito(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenSelectedProfiles()
    {
        _ = ExecuteOpenWithQuickLink(
            GetProfilesForAction(includeContextProfile: false),
            errorTitle: AppText.Get("Main.Error.OpenProfiles"),
            defaultAction: static (chrome, folder) => chrome.OpenProfileInChrome(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenSelectedFolder()
    {
        ExecuteForSelectedProfiles(AppText.Get("Main.Error.OpenFolder"), static (chrome, _, path, _) => chrome.OpenFolder(path));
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
            DialogRequested?.Invoke(AppText.Get("Main.Chrome"), ex.Message);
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
            DialogRequested?.Invoke(AppText.Get("Main.Email"), AppText.Get("Main.NoEmail"));
            return;
        }

        var package = new DataPackage();
        package.SetText(current.Email);
        Clipboard.SetContent(package);
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenGemini()
    {
        ExecuteForSelectedProfiles(AppText.Get("Main.Error.OpenProfile"), static (chrome, folder, _, _) => chrome.OpenGemini(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenGmail()
    {
        ExecuteForSelectedProfiles(AppText.Get("Main.Error.OpenProfile"), static (chrome, folder, _, _) => chrome.OpenGmail(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenGoogleDrive()
    {
        ExecuteForSelectedProfiles(AppText.Get("Main.Error.OpenProfile"), static (chrome, folder, _, _) => chrome.OpenGoogleDrive(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void OpenGoogleAccountSettings()
    {
        ExecuteForSelectedProfiles(AppText.Get("Main.Error.OpenProfile"), static (chrome, folder, _, _) => chrome.OpenGoogleAccountSettings(folder));
    }

    [RelayCommand(CanExecute = nameof(CanOpenSingle))]
    private void ComposeEmail()
    {
        ExecuteForSelectedProfiles(AppText.Get("Main.Error.OpenProfile"), static (chrome, folder, _, _) => chrome.OpenGmailCompose(folder));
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
            DialogRequested?.Invoke(AppText.Get("Main.Favorites"), string.Join(Environment.NewLine, errors));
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
            DialogRequested?.Invoke(AppText.Get("Main.Favorites"), $"{item.Folder}: {ex.Message}");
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

    private bool CanOpenSingle() => !_disposed && !IsBusy && (_selectedProfiles.Count > 0 || ContextProfile is not null);

    private async Task StartRefreshAsync(bool initial, bool suppressErrors = false)
    {
        if (_disposed)
        {
            return;
        }

        if (suppressErrors)
        {
            if (_refreshController.IsRefreshing())
            {
                return;
            }

            // Set before Start to avoid a race where Fail is signaled immediately.
            _suppressRefreshErrors = true;
            var silentStarted = _refreshController.Start(initial);
            if (!silentStarted)
            {
                _suppressRefreshErrors = false;
                return;
            }
        }
        else
        {
            var started = _refreshController.Start(initial);
            if (!started)
            {
                return;
            }

            _suppressRefreshErrors = false;
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    private void OnRefreshBusyChanged(bool busy)
    {
        PostToUi(() =>
        {
            IsBusy = busy;
            StatusText = string.Empty;
            if (!busy)
            {
                _suppressRefreshErrors = false;
            }
        });
    }

    private void OnRefreshCompleted(bool initial)
    {
        PostToUi(() =>
        {
            var reloadOutcome = ReloadFromStore();
            if (reloadOutcome.RequiresFilterRefresh)
            {
                ApplyFilterAndSort();
            }
            StatusText = string.Empty;

            _logger.LogDebug(
                "Refresh completed (initial={Initial}, filterRefresh={FilterRefresh}, structuralChanges={StructuralChanges}, statsOnlyChanges={StatsOnlyChanges})",
                initial,
                reloadOutcome.RequiresFilterRefresh,
                reloadOutcome.StructuralChanges,
                reloadOutcome.StatsOnlyChanges);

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
            var suppressErrors = _suppressRefreshErrors;
            _suppressRefreshErrors = false;

            if (suppressErrors)
            {
                _logger.LogWarning("Silent refresh failed: {Message}", message);
                return;
            }

            DialogRequested?.Invoke(AppText.Get("Main.RefreshFailed"), message);
        });
    }

    private ReloadOutcome ReloadFromStore()
    {
        // Сбрасываем выбранные профили
        _selectedProfiles.Clear();
        ContextProfile = null;

        var profiles = _store.SnapshotProfiles();
        var existingMap = _allProfiles.ToDictionary(static p => $"{p.Folder}|{p.Path}", static p => p);
        var newProfilesList = new List<ProfileListItemViewModel>(profiles.Count);
        var anyChanged = false;
        var requiresFilterRefresh = false;
        var statsOnlyChanges = false;

        foreach (var profile in profiles)
        {
            var key = $"{profile.Folder}|{profile.Path}";
            if (existingMap.TryGetValue(key, out var existing))
            {
                var profileFieldsChanged =
                    !string.Equals(existing.Name, profile.Name, StringComparison.Ordinal) ||
                    !string.Equals(existing.Email, profile.Email, StringComparison.Ordinal) ||
                    existing.LastTs != profile.LastTs ||
                    existing.IsFavorite != profile.IsFavorite ||
                    existing.IsFarm != profile.IsFarm ||
                    !string.Equals(existing.TagsText, profile.TagsText, StringComparison.Ordinal) ||
                    !string.Equals(existing.SearchKey, profile.SearchKey, StringComparison.Ordinal);

                var statsFieldsChanged =
                    existing.Passwords != profile.Passwords ||
                    existing.Bookmarks != profile.Bookmarks ||
                    existing.DiskMb != profile.DiskMb;

                existing.UpdateFrom(
                    profile.Name,
                    profile.Email,
                    profile.LastTs,
                    profile.IsFavorite,
                    profile.IsFarm,
                    profile.TagsText,
                    profile.Passwords,
                    profile.Bookmarks,
                    profile.DiskMb,
                    profile.SearchKey);

                // Сбрасываем IsSelected при обновлении профиля
                existing.IsSelected = false;

                if (profileFieldsChanged)
                {
                    requiresFilterRefresh = true;
                }
                else if (statsFieldsChanged)
                {
                    statsOnlyChanges = true;
                }

                newProfilesList.Add(existing);
                existingMap.Remove(key);
            }
            else
            {
                var newItem = new ProfileListItemViewModel(
                    profile.Folder,
                    profile.Name,
                    profile.Email,
                    profile.LastTs,
                    profile.Path,
                    profile.IsFavorite,
                    profile.IsFarm,
                    profile.TagsText,
                    profile.Passwords,
                    profile.Bookmarks,
                    profile.DiskMb,
                    profile.SearchKey);
                // Убеждаемся, что IsSelected = false
                newItem.IsSelected = false;
                newProfilesList.Add(newItem);
                anyChanged = true;
                requiresFilterRefresh = true;
            }
        }

        var structuralChanges = anyChanged || existingMap.Count > 0 || _allProfiles.Count != newProfilesList.Count;
        if (structuralChanges)
        {
            _allProfiles.Clear();
            _allProfiles.AddRange(newProfilesList);
            requiresFilterRefresh = true;
        }

        return new ReloadOutcome(
            RequiresFilterRefresh: requiresFilterRefresh,
            StructuralChanges: structuralChanges,
            StatsOnlyChanges: statsOnlyChanges);
    }

    private void ReplaceFilteredCollection(IReadOnlyList<ProfileListItemViewModel> items)
    {
        FilteredProfiles.CollectionChanged -= HandleFilteredProfilesChanged;

        var currentItems = FilteredProfiles.ToList();
        var targetItems = items;

        // Simple diffing: update existing, remove old, add new
        var currentKeys = currentItems.Select(static p => BuildKey(p.Folder, p.Path)).ToHashSet(StringComparer.Ordinal);
        var targetKeys = targetItems.Select(static p => BuildKey(p.Folder, p.Path)).ToHashSet(StringComparer.Ordinal);

        // 1. Remove items not in target
        for (var i = FilteredProfiles.Count - 1; i >= 0; i--)
        {
            var item = FilteredProfiles[i];
            if (!targetKeys.Contains(BuildKey(item.Folder, item.Path)))
            {
                FilteredProfiles.RemoveAt(i);
            }
        }

        // 2. Add or Move items to match target order
        for (var i = 0; i < targetItems.Count; i++)
        {
            var targetItem = targetItems[i];
            var targetKey = BuildKey(targetItem.Folder, targetItem.Path);

            if (i < FilteredProfiles.Count)
            {
                var currentKey = BuildKey(FilteredProfiles[i].Folder, FilteredProfiles[i].Path);
                if (currentKey == targetKey)
                {
                    // Already in correct position, the item itself is updated in ReloadFromStore
                    continue;
                }

                // Find where it is and move it, or insert it
                var existingIndex = -1;
                for (var j = i + 1; j < FilteredProfiles.Count; j++)
                {
                    if (BuildKey(FilteredProfiles[j].Folder, FilteredProfiles[j].Path) == targetKey)
                    {
                        existingIndex = j;
                        break;
                    }
                }

                if (existingIndex != -1)
                {
                    FilteredProfiles.Move(existingIndex, i);
                }
                else
                {
                    FilteredProfiles.Insert(i, targetItem);
                }
            }
            else
            {
                FilteredProfiles.Add(targetItem);
            }
        }

        FilteredProfiles.CollectionChanged += HandleFilteredProfilesChanged;
        OnPropertyChanged(nameof(CanShowOpenSingleActions));
        OnPropertyChanged(nameof(CanOpenMultiActions));
        OnPropertyChanged(nameof(CanCopyEmail));
        OnPropertyChanged(nameof(CanToggleFavorite));
        OnPropertyChanged(nameof(SelectedProfileFolder));
        StartLaunchCommand.NotifyCanExecuteChanged();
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
        OnPropertyChanged(nameof(SelectedProfileFolder));
    }

    private IEnumerable<ProfileListItemViewModel> SortByName(IEnumerable<ProfileListItemViewModel> source)
    {
        if (_lastSortAscending)
        {
            return source
                .OrderBy(static profile => profile.SortNameKey, StringComparer.Ordinal)
                .ThenBy(static profile => profile.SortFolderKey, StringComparer.Ordinal);
        }

        return source
            .OrderByDescending(static profile => profile.SortNameKey, StringComparer.Ordinal)
            .ThenByDescending(static profile => profile.SortFolderKey, StringComparer.Ordinal);
    }

    private IEnumerable<ProfileListItemViewModel> SortByEmail(IEnumerable<ProfileListItemViewModel> source)
    {
        if (_lastSortAscending)
        {
            return source
                .OrderBy(static profile => profile.SortEmailKey, StringComparer.Ordinal)
                .ThenByDescending(static profile => profile.LastTs);
        }

        return source
            .OrderByDescending(static profile => profile.SortEmailKey, StringComparer.Ordinal)
            .ThenBy(static profile => profile.LastTs);
    }

    private IEnumerable<ProfileListItemViewModel> SortByTime(IEnumerable<ProfileListItemViewModel> source)
    {
        if (_lastSortAscending)
        {
            return source
                .OrderBy(static profile => profile.LastTs)
                .ThenBy(static profile => profile.SortNameKey, StringComparer.Ordinal);
        }

        return source
            .OrderByDescending(static profile => profile.LastTs)
            .ThenBy(static profile => profile.SortNameKey, StringComparer.Ordinal);
    }

    private IEnumerable<ProfileListItemViewModel> SortByProfile(IEnumerable<ProfileListItemViewModel> source)
    {
        if (_lastSortAscending)
        {
            return source
                .OrderBy(profile => GetProfileSortBucket(profile.Folder))
                .ThenBy(profile => GetProfileSortNumber(profile.Folder))
                .ThenBy(profile => profile.SortFolderKey, StringComparer.Ordinal)
                .ThenBy(profile => profile.SortNameKey, StringComparer.Ordinal);
        }

        return source
            .OrderByDescending(profile => GetProfileSortBucket(profile.Folder))
            .ThenByDescending(profile => GetProfileSortNumber(profile.Folder))
            .ThenByDescending(profile => profile.SortFolderKey, StringComparer.Ordinal)
            .ThenBy(profile => profile.SortNameKey, StringComparer.Ordinal);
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

    private bool ExecuteOpenWithQuickLink(
        IReadOnlyList<ProfileListItemViewModel> profiles,
        string errorTitle,
        Action<IBrowserLaunchActions, string> defaultAction)
    {
        if (IsBusy || profiles.Count == 0)
        {
            return false;
        }

        var quickLink = _quickLinkSelectionService.GetActiveSnippet();
        var errors = new List<string>();
        foreach (var profile in profiles)
        {
            try
            {
                if (HasQuickLinkUrls(quickLink))
                {
                    _chrome.OpenUrlsInProfile(profile.Folder, quickLink!.Urls);
                    var postLaunchText = _quickLinkSelectionService.MarkLaunched(quickLink);
                    QuickLinkPostLaunchInputRequested?.Invoke(postLaunchText);
                }
                else
                {
                    defaultAction(_chrome, profile.Folder);
                }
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
            return false;
        }

        HideWindowRequested?.Invoke();
        return true;
    }

    private static bool HasQuickLinkUrls(Snippet? snippet)
    {
        return snippet is not null && snippet.Urls.Count > 0;
    }

    private ProfileListItemViewModel? GetNextRotationProfile()
    {
        if (FilteredProfiles.Count == 0)
        {
            return null;
        }

        var visible = BuildRotationSequence();
        if (visible.Count == 0)
        {
            return null;
        }

        var lastProfileKey = _rotationStateService.GetLastProfileKey();
        if (!string.IsNullOrWhiteSpace(lastProfileKey))
        {
            var lastIndex = visible.FindIndex(profile =>
                string.Equals(BuildKey(profile.Folder, profile.Path), lastProfileKey, StringComparison.Ordinal));
            if (lastIndex >= 0)
            {
                return visible[(lastIndex + 1) % visible.Count];
            }
        }

        if (_selectedProfiles.Count > 0)
        {
            var selectedKey = BuildKey(_selectedProfiles[0].Folder, _selectedProfiles[0].Path);
            var selectedIndex = visible.FindIndex(profile =>
                string.Equals(BuildKey(profile.Folder, profile.Path), selectedKey, StringComparison.Ordinal));
            if (selectedIndex >= 0)
            {
                return visible[selectedIndex];
            }
        }

        return visible[0];
    }

    private List<ProfileListItemViewModel> BuildRotationSequence()
    {
        var visible = FilteredProfiles.ToList();
        if (visible.Count == 0)
        {
            return [];
        }

        var visibleByKey = visible.ToDictionary(
            profile => BuildKey(profile.Folder, profile.Path),
            StringComparer.Ordinal);
        var ordered = new List<ProfileListItemViewModel>(visible.Count);
        var seenKeys = new HashSet<string>(StringComparer.Ordinal);

        foreach (var key in _rotationStateService.GetRotationOrder())
        {
            if (visibleByKey.TryGetValue(key, out var profile) && seenKeys.Add(key))
            {
                ordered.Add(profile);
            }
        }

        foreach (var profile in visible)
        {
            var key = BuildKey(profile.Folder, profile.Path);
            if (seenKeys.Add(key))
            {
                ordered.Add(profile);
            }
        }

        var normalizedOrder = ordered
            .Select(profile => BuildKey(profile.Folder, profile.Path))
            .ToArray();
        var savedOrder = _rotationStateService.GetRotationOrder();
        if (!savedOrder.SequenceEqual(normalizedOrder, StringComparer.Ordinal))
        {
            _rotationStateService.SetRotationOrder(normalizedOrder);
        }

        return ordered;
    }

    private void PersistRotationOrderSnapshot()
    {
        if (FilteredProfiles.Count == 0)
        {
            return;
        }

        var visibleOrder = FilteredProfiles
            .Select(profile => BuildKey(profile.Folder, profile.Path))
            .ToArray();
        _rotationStateService.SetRotationOrder(visibleOrder);
    }

    private List<ProfileListItemViewModel> GetProfilesForAction(bool includeContextProfile = true)
    {
        var flagged = FilteredProfiles
            .Where(static item => item.IsSelected)
            .Distinct()
            .ToList();
        if (flagged.Count > 0)
        {
            return flagged;
        }

        if (_selectedProfiles.Count > 0)
        {
            return [.. _selectedProfiles];
        }

        if (includeContextProfile && ContextProfile is not null)
        {
            return [ContextProfile];
        }

        if (!includeContextProfile)
        {
            return [];
        }

        var current = GetCurrentProfile();
        return current is null ? [] : [current];
    }

    private void NormalizeFlagSelectionToVisibleScope(IReadOnlyList<ProfileListItemViewModel> visibleItems)
    {
        var visibleKeys = visibleItems
            .Select(static item => BuildKey(item.Folder, item.Path))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var item in _allProfiles)
        {
            if (!visibleKeys.Contains(BuildKey(item.Folder, item.Path)))
            {
                item.IsSelected = false;
            }
        }
    }

    private ProfileListItemViewModel? GetCurrentProfile()
    {
        if (ContextProfile is not null)
        {
            return ContextProfile;
        }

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
            DialogRequested?.Invoke(AppText.Get("Main.Favorites"), AppText.Format("Main.FavoritesSaveFailed", Environment.NewLine, message));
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
        StartLaunchCommand.NotifyCanExecuteChanged();
    }

    private void SetFarm(ProfileListItemViewModel item, bool value)
    {
        var key = BuildKey(item.Folder, item.Path);
        var previous = item.IsFarm;
        item.IsFarm = value;

        try
        {
            _store.MarkFarm(item.Folder, item.Path, value, persist: false);
            var match = _allProfiles.FirstOrDefault(profile =>
                string.Equals(BuildKey(profile.Folder, profile.Path), key, StringComparison.Ordinal));
            if (match is not null)
            {
                match.IsFarm = value;
            }
        }
        catch
        {
            item.IsFarm = previous;
            throw;
        }
    }

    public void ToggleFarmForItem(ProfileListItemViewModel? item)
    {
        if (item is null || IsBusy)
        {
            return;
        }

        var makeFarm = !item.IsFarm;
        try
        {
            SetFarm(item, makeFarm);
            _store.PersistFarm();
            ApplyFilterAndSort();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update farm for {Folder}", item.Folder);
            DialogRequested?.Invoke(AppText.Get("Main.Farm"), $"{item.Folder}: {ex.Message}");
        }
    }

    public void SetTagsForItem(ProfileListItemViewModel? item, string tagsText)
    {
        if (item is null || IsBusy)
        {
            return;
        }

        var normalized = tagsText ?? string.Empty;
        var previous = item.TagsText;
        item.TagsText = normalized;
        try
        {
            _store.SetTags(item.Folder, item.Path, normalized, persist: true);
            var match = _allProfiles.FirstOrDefault(profile =>
                string.Equals(BuildKey(profile.Folder, profile.Path), BuildKey(item.Folder, item.Path), StringComparison.Ordinal));
            if (match is not null)
            {
                match.TagsText = item.TagsText;
            }
            ApplyFilterAndSort();
        }
        catch (Exception ex)
        {
            item.TagsText = previous;
            _logger.LogError(ex, "Failed to update tags for {Folder}", item.Folder);
            DialogRequested?.Invoke(AppText.Get("Main.Tags"), $"{item.Folder}: {ex.Message}");
        }
    }

    private void HandleFilteredProfilesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        _ = sender;
        _ = e;
        OnPropertyChanged(nameof(CanShowOpenSingleActions));
        OnPropertyChanged(nameof(CanOpenMultiActions));
        OnPropertyChanged(nameof(CanCopyEmail));
        OnPropertyChanged(nameof(CanToggleFavorite));
        StartLaunchCommand.NotifyCanExecuteChanged();
    }

    private void PostToUi(Action action)
    {
        if (_dispatcherQueue is null)
        {
            action();
            return;
        }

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

internal readonly record struct ReloadOutcome(
    bool RequiresFilterRefresh,
    bool StructuralChanges,
    bool StatsOnlyChanges);

public enum ProfileCategoryTab
{
    All = 0,
    Favorites = 1,
    Farm = 2,
}

public sealed record CategorySelectionState(bool Favorites, bool Farm);
