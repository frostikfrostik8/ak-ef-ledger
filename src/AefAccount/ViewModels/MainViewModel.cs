using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using AefAccount.Localization;
using AefAccount.Models;
using AefAccount.Services;

namespace AefAccount.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private const string FilterAllKey = "all";
    private const int AchievementBatchSize = 16;

    private readonly DataService _dataService;
    private readonly UpdateService _updateService;
    private SnapshotMeta? _meta;
    private SnapshotSummary? _selectedSnapshot;
    private SnapshotData? _data;
    private bool _suppressSelection;
    private bool _suppressCompare;
    private int _loadGeneration;
    private int? _selectionDuringRefresh;
    private CancellationTokenSource? _artCts;
    private CancellationTokenSource? _snapshotCts;
    private Task _artTask = Task.CompletedTask;
    private int _artGeneration = -1;
    private bool _artFetching;
    private bool _autoDownloadArt;
    private int _busyScopes;
    private bool _refreshing;
    private bool _compareLoading;
    private bool _isBusy;
    private string _busyText = "";
    private string _statusMessage = "";
    private bool _statusIsError;
    private string _pageTitle = "";
    private string _pageEyebrow = "// OVERVIEW";
    private string _currentPageKey = "overview";
    private string _freshnessText = "";
    private string _freshnessState = "Bad";
    private string _rosterSearch = "";
    private LocalizedOption? _selectedRarity;
    private LocalizedOption? _selectedElement;
    private LocalizedOption? _selectedClass;
    private LocalizedOption? _selectedSort;
    private string _rosterCountText = "";
    private string _achievementSearch = "";
    private LocalizedOption? _selectedAchievementCategory;
    private bool _achievementsActive;
    private int _achievementFillGeneration;
    private MetricOption? _selectedMetric;
    private ChartModel? _chart;
    private SnapshotSummary? _compareA;
    private SnapshotSummary? _compareB;
    private DiffModel? _compareDiff;
    private string _compareHint = "";
    private int _compareGeneration;
    private readonly Dictionary<int, SnapshotData> _devData = [];
    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private DevProfile? _devProfile;
    private bool _showTestOperators;
    private bool _useDevProfile;
    private LanguageOption? _selectedLanguage;
    private string _settingsStatus = "";
    private int _testOperatorSeq;
    private ArtPackStatus _artStatus = ArtPackStatus.None;
    private bool _artBusy;
    private double _artProgress;
    private int _artFetchCompleted;
    private int _artFetchTotal;
    private bool _suppressFilterReset;
    private bool _snapshotFailureVisible;
    private string _snapshotFailureText = "";
    private string _snapshotFailureDetail = "";

    public MainViewModel()
    {
        _dataService = new DataService();
        _updateService = new UpdateService(_dataService.RepoRoot, _dataService.DbPath);

        var localization = LocalizationService.Instance;
        localization.LanguageChanged += OnLanguageChanged;
        localization.LanguagesChanged += OnLanguagesChanged;

        Snapshots.CollectionChanged += (_, _) => OnPropertyChanged(nameof(ShowSnapshotsEmpty));
        RarityOptions.Add(new LocalizedOption { Key = FilterAllKey, LabelKey = "filter_all" });
        RarityOptions.Add(new LocalizedOption { Key = "6", Fallback = "6★" });
        RarityOptions.Add(new LocalizedOption { Key = "5", Fallback = "5★" });
        RarityOptions.Add(new LocalizedOption { Key = "4", Fallback = "4★" });
        ElementOptions.Add(new LocalizedOption { Key = FilterAllKey, LabelKey = "filter_all" });
        ClassOptions.Add(new LocalizedOption { Key = FilterAllKey, LabelKey = "filter_all" });
        AchievementCategories.Add(new LocalizedOption { Key = FilterAllKey, LabelKey = "filter_all" });
        SortOptions.Add(new LocalizedOption { Key = "rarity", LabelKey = "filter_sort_rarity" });
        SortOptions.Add(new LocalizedOption { Key = "potential", LabelKey = "filter_sort_potential" });
        SortOptions.Add(new LocalizedOption { Key = "level", LabelKey = "filter_sort_level" });
        SortOptions.Add(new LocalizedOption { Key = "name", LabelKey = "filter_sort_name" });

        _selectedRarity = RarityOptions[0];
        _selectedElement = ElementOptions[0];
        _selectedClass = ClassOptions[0];
        _selectedSort = SortOptions[0];
        _selectedAchievementCategory = AchievementCategories[0];
        _selectedLanguage = localization.AvailableLanguages
            .FirstOrDefault(item => item.Code == localization.LanguagePreference) ?? localization.AvailableLanguages.FirstOrDefault();
        _settingsStatus = L.T("settings_status_initial");
        _freshnessText = L.T("freshness_none");

        RefreshCommand = new AsyncRelayCommand(() => RefreshAsync(false));
        TakeSnapshotCommand = new AsyncRelayCommand(TakeSnapshotAsync);
        SelectSnapshotCommand = new AsyncRelayCommand<SnapshotSummary>(
            snapshot => SelectSnapshotAsync(snapshot?.Id), allowConcurrent: true);
        OpenSnapshotCommand = new AsyncRelayCommand<SnapshotSummary>(snapshot => OpenSnapshotAsync(snapshot));
        ClearStatusCommand = new RelayCommand(() => StatusMessage = "");
        DismissSnapshotFailureCommand = new RelayCommand(ClearSnapshotFailure);
        AddTestOperatorCommand = new RelayCommand(AddTestOperator);
        AddVesperCommand = new RelayCommand(AddVesper);
        LoadDevProfileCommand = new RelayCommand(() => LoadDevProfile());
        ResetTestDataCommand = new RelayCommand(ResetTestData);
        ReloadLanguagesCommand = new RelayCommand(ReloadLanguages);
        OpenSettingsCommand = new RelayCommand(() => RequestNavigate("settings"));
        _artStatus = ArtPack.Status;
        _autoDownloadArt = AppSettings.LoadAutoDownloadArt();

        Metrics =
        [
            new MetricOption { Key = "player_level", LabelKey = "metric_player_level" },
            new MetricOption { Key = "world_level", LabelKey = "metric_world_level" },
            new MetricOption { Key = "stamina", LabelKey = "metric_stamina" },
            new MetricOption { Key = "bp_level", LabelKey = "metric_bp" },
            new MetricOption { Key = "achieve_count", LabelKey = "metric_achievements" },
            new MetricOption { Key = "char_num", LabelKey = "metric_operators" },
            new MetricOption { Key = "weapon_num", LabelKey = "metric_weapons" },
            new MetricOption { Key = "doc_num", LabelKey = "metric_documents" },
            new MetricOption { Key = "credit", LabelKey = "metric_credits" },
            new MetricOption { Key = "seek", LabelKey = "metric_seek" },
        ];
        _selectedMetric = Metrics[0];
        SetPage("overview");
    }

    public event EventHandler<string>? NavigateRequested;

    /// <summary>Ключ пропал или не задан: окно показывает ввод ключа.</summary>
    public event EventHandler? TokenRequired;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string RepoRoot => _dataService.RepoRoot;
    public string DbPath => _dataService.DbPath;
    public string ScriptsPath => Path.Combine(RepoRoot, "scripts", "snapshot.py");
    public bool DatabaseExists => _dataService.DatabaseExists;

    public string AppVersion { get; } = ReadAppVersion();

    private static string ReadAppVersion()
    {
        var version = Assembly.GetEntryAssembly()?.GetName().Version;
        return version is null ? "—" : $"{version.Major}.{version.Minor}.{version.Build}";
    }

    public bool HasSnapshotFailure => _snapshotFailureVisible;
    public string SnapshotFailureText => _snapshotFailureText;
    public string SnapshotFailureDetail => _snapshotFailureDetail;

    public bool IsArtFetching => _artFetching;
    public int ArtFetchCompleted => _artFetchCompleted;
    public int ArtFetchTotal => _artFetchTotal;
    public double ArtFetchProgress => _artFetchTotal > 0 ? _artFetchCompleted * 100.0 / _artFetchTotal : 0;
    public string ArtFetchProgressText => _artFetchTotal > 0
        ? L.T("settings_art_auto_progress", _artFetchCompleted, _artFetchTotal)
        : "";

    public ObservableCollection<SnapshotSummary> Snapshots { get; } = [];
    public ObservableCollection<OperatorModel> FilteredOperators { get; } = [];
    public ObservableCollection<OperatorModel> TestOperators { get; } = [];
    public ObservableCollection<AchievementModel> FilteredAchievements { get; } = [];
    public ObservableCollection<AchievementModel> VisibleAchievements { get; } = [];
    public ObservableCollection<LanguageOption> LanguageOptions => LocalizationService.Instance.AvailableLanguages;
    public ObservableCollection<LocalizedOption> RarityOptions { get; } = [];
    public ObservableCollection<LocalizedOption> ElementOptions { get; } = [];
    public ObservableCollection<LocalizedOption> ClassOptions { get; } = [];
    public ObservableCollection<LocalizedOption> SortOptions { get; } = [];
    public ObservableCollection<LocalizedOption> AchievementCategories { get; } = [];
    public ObservableCollection<MetricOption> Metrics { get; }
    public ObservableCollection<NavItem> NavItems { get; } =
    [
        new NavItem { Key = "overview", LabelKey = "nav_overview", Icon = "\uE80F", Eyebrow = "// OVERVIEW" },
        new NavItem { Key = "roster", LabelKey = "nav_roster", Icon = "\uE716", Eyebrow = "// ROSTER" },
        new NavItem { Key = "dynamics", LabelKey = "nav_dynamics", Icon = "\uE9D9", Eyebrow = "// TIMELINE" },
        new NavItem { Key = "progress", LabelKey = "nav_progress", Icon = "\uE909", Eyebrow = "// REGIONS / EVENTS" },
        new NavItem { Key = "achievements", LabelKey = "nav_achievements", Icon = "\uE7C1", Eyebrow = "// ACHIEVEMENTS" },
        new NavItem { Key = "snapshots", LabelKey = "nav_snapshots", Icon = "\uE81C", Eyebrow = "// ARCHIVE" },
        new NavItem { Key = "settings", LabelKey = "nav_settings", Icon = "\uE713", Eyebrow = "// SETTINGS" },
    ];

    public ICommand RefreshCommand { get; }
    public ICommand TakeSnapshotCommand { get; }
    public ICommand SelectSnapshotCommand { get; }
    public ICommand OpenSnapshotCommand { get; }
    public ICommand ClearStatusCommand { get; }
    public ICommand DismissSnapshotFailureCommand { get; }
    public ICommand AddTestOperatorCommand { get; }
    public ICommand AddVesperCommand { get; }
    public ICommand LoadDevProfileCommand { get; }
    public ICommand ResetTestDataCommand { get; }
    public ICommand ReloadLanguagesCommand { get; }
    public ICommand OpenSettingsCommand { get; }

    public SnapshotMeta? Meta
    {
        get => _meta;
        private set
        {
            if (Set(ref _meta, value))
            {
                UpdateFreshness();
                OnPropertyChanged(nameof(LatestText));
                OnPropertyChanged(nameof(ShowSnapshotsEmpty));
            }
        }
    }

    public SnapshotData? Data
    {
        get => _data;
        private set
        {
            if (Set(ref _data, value))
            {
                OnPropertyChanged(nameof(HasData));
                OnPropertyChanged(nameof(PlatedCount));
                OnPropertyChanged(nameof(InventoryText));
                OnPropertyChanged(nameof(DomainsCount));
                OnPropertyChanged(nameof(LocationsCount));
                OnPropertyChanged(nameof(PlayerName));
                OnPropertyChanged(nameof(PlayerMeta));
                OnPropertyChanged(nameof(PlayerInitial));
                OnPropertyChanged(nameof(HasDiffChanges));
                OnPropertyChanged(nameof(OverviewDiffLines));
                OnPropertyChanged(nameof(DiffEmptyText));
                OnPropertyChanged(nameof(ShowArtBanner));
                if (value == null) ResetFilters();
            }
        }
    }

    public bool HasData => Data != null;
    public int PlatedCount => Data?.PlatedCount ?? 0;
    public string InventoryText => Data == null
        ? "—"
        : string.Format(AppCulture.Current, "{0:N0} / {1:N0}", Data.Extras.Inventory.Equips, Data.Extras.Inventory.EquipCopies);
    public int DomainsCount => Data?.Domains.Count ?? 0;
    public int LocationsCount => Data?.Domains.Sum(domain => domain.Collections.Count) ?? 0;
    public string LatestText => Meta?.Latest?.DisplayDate ?? "—";
    public string PlayerName => Data?.Snapshot.PlayerName ?? L.T("no_data");
    public string PlayerMeta => Data == null
        ? L.T("snapshot_not_loaded")
        : $"LV {Data.Snapshot.PlayerLevel?.ToString() ?? "—"} · WL {Data.Snapshot.WorldLevel?.ToString() ?? "—"} · v{Data.Snapshot.GameVersion ?? "?"}";
    public string PlayerInitial => string.IsNullOrWhiteSpace(PlayerName) || PlayerName == L.T("no_data") ? "?" : PlayerName.Trim()[..1].ToUpperInvariant();
    public bool HasDiffChanges => Data?.Diff?.HasChanges == true;
    public IEnumerable<DiffLine> OverviewDiffLines => Data?.Diff?.AllLines.Take(8) ?? [];
    public string DiffEmptyText => Data?.Diff == null
        ? L.T("diff_empty_first")
        : L.T("diff_empty_none");

    public SnapshotSummary? FirstSnapshot => Snapshots.LastOrDefault();
    public bool ShowSnapshotsEmpty => Meta != null && Snapshots.Count == 0;

    public SnapshotSummary? SelectedSnapshot
    {
        get => _selectedSnapshot;
        set
        {
            if (!Set(ref _selectedSnapshot, value)) return;
            OnPropertyChanged(nameof(SelectedSnapshotId));
            if (_refreshing && value != null) _selectionDuringRefresh = value.Id;
            if (!_suppressSelection && value != null)
            {
                // Переключение снимка не должно накрывать контент модальным
                // оверлеем: DB-чтение короткое, а выбор должен оставаться живым.
                _ = LoadSnapshotAsync(value.Id, manageBusy: false);
            }
        }
    }

    public int? SelectedSnapshotId => SelectedSnapshot?.Id;

    public bool ShowTestOperators
    {
        get => _showTestOperators;
        set
        {
            if (!Set(ref _showTestOperators, value)) return;
            ApplyRosterFilters();
            SettingsStatus = L.T(value ? "settings_status_test_visible" : "settings_status_test_hidden");
        }
    }

    public bool UseDevProfile
    {
        get => _useDevProfile;
        set
        {
            if (!Set(ref _useDevProfile, value)) return;
            if (value) LoadDevProfile();
            else
            {
                SettingsStatus = L.T("settings_status_dev_off");
                _ = RefreshAsync(true);
            }
        }
    }

    public LanguageOption? SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (!Set(ref _selectedLanguage, value) || value == null) return;
            LocalizationService.Instance.SetPreference(value.Code);
        }
    }

    public string CurrentPageKey => _currentPageKey;

    public void SetPage(string key)
    {
        var item = NavItems.FirstOrDefault(nav => nav.Key == key) ?? NavItems[0];
        _currentPageKey = item.Key;
        PageTitle = item.Label;
        PageEyebrow = item.Eyebrow;
    }

    public string SettingsStatus
    {
        get => _settingsStatus;
        private set => Set(ref _settingsStatus, value);
    }

    /// <summary>Строка состояния арт-пака: «37 оперативников · 18,3 МБ · v1».</summary>
    public string ArtStatusText
    {
        get
        {
            var status = _artStatus;
            if (!status.IsInstalled) return L.T("settings_art_status_missing");
            var version = string.IsNullOrWhiteSpace(status.Version) ? "" : $" · v{status.Version}";
            return L.T("settings_art_status_installed",
                status.OperatorCount,
                status.Megabytes.ToString("0.#"),
                version);
        }
    }

    public string ArtPathText => _artStatus.Root ?? L.T("settings_art_path_missing");

    public bool HasArtPack => _artStatus.IsInstalled;

    /// <summary>Убирать имеет смысл только свою папку или скачанный пак, не assets рядом с exe.</summary>
    public bool CanRemoveArtPack => _artStatus.Root != null &&
        !string.Equals(
            Path.GetFullPath(_artStatus.Root),
            Path.GetFullPath(ArtPack.ExeRoot),
            StringComparison.OrdinalIgnoreCase);

    public bool CanRemoveArtNow => CanUseArt && CanRemoveArtPack;

    public bool ShowArtBanner =>
        !HasArtPack && !OperatorArt.HasApiCache && !_artFetching && (Data?.Operators.Count ?? 0) > 0;

    /// <summary>
    /// Явное согласие на сетевую догрузку артов. По умолчанию выключено:
    /// приложение не должно молча ходить на static.skport.com.
    /// </summary>
    public bool AutoDownloadArt
    {
        get => _autoDownloadArt;
        set
        {
            var previous = _autoDownloadArt;
            if (!Set(ref _autoDownloadArt, value)) return;
            if (!AppSettings.SaveAutoDownloadArt(value))
            {
                // Не показываем «включено», если после перезапуска настройка
                // снова окажется выключенной.
                _autoDownloadArt = previous;
                OnPropertyChanged(nameof(AutoDownloadArt));
                SettingsStatus = L.T("settings_art_save_failed");
                OnPropertyChanged(nameof(ShowArtBanner));
                return;
            }

            if (value && Data?.Operators is { Count: > 0 } operators)
            {
                StartArtFetch(operators, _loadGeneration);
            }
            else if (!value)
            {
                CancelArtFetch();
            }

            OnPropertyChanged(nameof(ShowArtBanner));
        }
    }

    public bool IsArtBusy
    {
        get => _artBusy;
        set
        {
            if (!Set(ref _artBusy, value)) return;
            OnPropertyChanged(nameof(CanUseArt));
            OnPropertyChanged(nameof(CanRemoveArtNow));
        }
    }

    public bool CanUseArt => !_artBusy;

    public double ArtProgress
    {
        get => _artProgress;
        set => Set(ref _artProgress, value);
    }

    /// <summary>Перечитать папку арта после установки, смены пути или удаления.</summary>
    public void RefreshArtStatus()
    {
        _artStatus = ArtPack.Refresh();
        OperatorArt.Initialize();
        if (Data?.Operators is { } operators)
        {
            foreach (var op in operators) op.RefreshArt();
        }
        foreach (var op in TestOperators) op.RefreshArt();
        OnPropertyChanged(nameof(ArtStatusText));
        OnPropertyChanged(nameof(ArtPathText));
        OnPropertyChanged(nameof(HasArtPack));
        OnPropertyChanged(nameof(CanRemoveArtPack));
        OnPropertyChanged(nameof(CanRemoveArtNow));
        OnPropertyChanged(nameof(ShowArtBanner));

        // После установки пака догрузка могла стать ненужной, после удаления —
        // наоборот. Перезапускаем её только при явно включённой опции.
        // Очередь могла быть посчитана по старому состоянию, поэтому сначала
        // отменяем текущую загрузку.
        if (_autoDownloadArt && Data?.Operators is { Count: > 0 } active)
        {
            CancelArtFetch();
            StartArtFetch(active, _loadGeneration);
        }
    }

    /// <summary>Отменить фоновую загрузку арта при закрытии/смене профиля.</summary>
    public void CancelArtFetch() => _artCts?.Cancel();

    public void Shutdown()
    {
        CancelArtFetch();
        _snapshotCts?.Cancel();
        _snapshotCts?.Dispose();
        _snapshotCts = null;
        _loadGeneration++;
        LocalizationService.Instance.LanguageChanged -= OnLanguageChanged;
        LocalizationService.Instance.LanguagesChanged -= OnLanguagesChanged;
    }

    public void SetSettingsStatus(string message, bool error = false)
    {
        SettingsStatus = message;
        StatusIsError = error;
    }

    public void SetStatus(string message, bool error = false)
    {
        StatusMessage = message;
        StatusIsError = error;
    }

    private void ShowSnapshotFailure(string? output, string? error, string? failureCode = null)
    {
        var info = SnapshotErrorFormatter.Format(output, error, failureCode);
        _snapshotFailureText = info.Message;
        _snapshotFailureDetail = info.Detail;
        _snapshotFailureVisible = true;
        OnPropertyChanged(nameof(HasSnapshotFailure));
        OnPropertyChanged(nameof(SnapshotFailureText));
        OnPropertyChanged(nameof(SnapshotFailureDetail));
        // Плашка уже показывает ошибку; вторую строку статуса не дублируем.
        StatusIsError = true;
        StatusMessage = "";
    }

    private void ClearSnapshotFailure()
    {
        if (!_snapshotFailureVisible) return;
        _snapshotFailureVisible = false;
        _snapshotFailureText = "";
        _snapshotFailureDetail = "";
        OnPropertyChanged(nameof(HasSnapshotFailure));
        OnPropertyChanged(nameof(SnapshotFailureText));
        OnPropertyChanged(nameof(SnapshotFailureDetail));
        if (StatusIsError) StatusMessage = "";
    }

    public string PageTitle
    {
        get => _pageTitle;
        set => Set(ref _pageTitle, value);
    }

    public string PageEyebrow
    {
        get => _pageEyebrow;
        set => Set(ref _pageEyebrow, value);
    }

    public string FreshnessText
    {
        get => _freshnessText;
        private set => Set(ref _freshnessText, value);
    }

    public string FreshnessState
    {
        get => _freshnessState;
        private set => Set(ref _freshnessState, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        private set => Set(ref _isBusy, value);
    }

    private void EnterBusy(string text)
    {
        if (_busyScopes == 0)
        {
            BusyText = text;
            IsBusy = true;
        }
        _busyScopes++;
    }

    private void LeaveBusy()
    {
        if (_busyScopes == 0) return;
        _busyScopes--;
        if (_busyScopes == 0) IsBusy = false;
    }

    public string BusyText
    {
        get => _busyText;
        private set => Set(ref _busyText, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (Set(ref _statusMessage, value)) OnPropertyChanged(nameof(HasStatus));
        }
    }

    public bool StatusIsError
    {
        get => _statusIsError;
        private set => Set(ref _statusIsError, value);
    }

    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusMessage);

    public string RosterSearch
    {
        get => _rosterSearch;
        set
        {
            if (Set(ref _rosterSearch, value)) ApplyRosterFilters();
        }
    }

    public LocalizedOption? SelectedRarity
    {
        get => _selectedRarity;
        set
        {
            if (Set(ref _selectedRarity, value)) ApplyRosterFilters();
        }
    }

    public LocalizedOption? SelectedElement
    {
        get => _selectedElement;
        set
        {
            if (Set(ref _selectedElement, value)) ApplyRosterFilters();
        }
    }

    public LocalizedOption? SelectedClass
    {
        get => _selectedClass;
        set
        {
            if (Set(ref _selectedClass, value)) ApplyRosterFilters();
        }
    }

    public LocalizedOption? SelectedSort
    {
        get => _selectedSort;
        set
        {
            if (Set(ref _selectedSort, value)) ApplyRosterFilters();
        }
    }

    public string RosterCountText
    {
        get => _rosterCountText;
        private set => Set(ref _rosterCountText, value);
    }

    public bool HasRosterResults => FilteredOperators.Count > 0;
    public bool HasAchievementResults => FilteredAchievements.Count > 0;
    public string AchievementCountText => $"{FilteredAchievements.Count} / {Data?.Achievements.Count ?? 0}";
    public int AchievementCategoryCount => Math.Max(0, AchievementCategories.Count - 1);

    public string AchievementSearch
    {
        get => _achievementSearch;
        set
        {
            if (Set(ref _achievementSearch, value)) ApplyAchievementFilters();
        }
    }

    public LocalizedOption? SelectedAchievementCategory
    {
        get => _selectedAchievementCategory;
        set
        {
            if (Set(ref _selectedAchievementCategory, value)) ApplyAchievementFilters();
        }
    }

    public MetricOption? SelectedMetric
    {
        get => _selectedMetric;
        set
        {
            if (Set(ref _selectedMetric, value)) BuildChart();
        }
    }

    public ChartModel? Chart
    {
        get => _chart;
        private set => Set(ref _chart, value);
    }

    public SnapshotSummary? CompareA
    {
        get => _compareA;
        set
        {
            if (!Set(ref _compareA, value)) return;
            OnPropertyChanged(nameof(CompareEmptyText));
            if (!_suppressCompare)
            {
                BuildChart();
                _ = LoadCompareAsync();
            }
        }
    }

    public SnapshotSummary? CompareB
    {
        get => _compareB;
        set
        {
            if (!Set(ref _compareB, value)) return;
            OnPropertyChanged(nameof(CompareEmptyText));
            if (!_suppressCompare)
            {
                BuildChart();
                _ = LoadCompareAsync();
            }
        }
    }

    public DiffModel? CompareDiff
    {
        get => _compareDiff;
        private set
        {
            if (Set(ref _compareDiff, value)) OnPropertyChanged(nameof(HasCompareDiff));
        }
    }

    public bool HasCompareDiff => CompareDiff is { HasChanges: true };

    public string CompareEmptyText => CompareA is null || CompareB is null || CompareA.Id == CompareB.Id
        ? L.T("dynamics_pick_two")
        : L.T("diff_no_changes");
    public string CompareHint
    {
        get => _compareHint;
        private set => Set(ref _compareHint, value);
    }

    public bool IsCompareLoading
    {
        get => _compareLoading;
        private set => Set(ref _compareLoading, value);
    }

    public async Task InitializeAsync()
    {
        if (!DatabaseExists)
        {
            StatusIsError = true;
            StatusMessage = L.T("status_no_database", DbPath);
            return;
        }
        await RefreshAsync(true);
    }

    public async Task RefreshAsync(bool selectLatest)
    {
        // Несколько Refresh (кнопка, снятие снимка, смена профиля) не должны
        // выполняться параллельно: иначе поздний вызов молча терялся и
        // TakeSnapshotAsync показывал старый Meta.
        await _refreshGate.WaitAsync();
        try
        {
            await RefreshCoreAsync(selectLatest);
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    private async Task RefreshCoreAsync(bool selectLatest)
    {
        if (_useDevProfile)
        {
            _useDevProfile = false;
            OnPropertyChanged(nameof(UseDevProfile));
        }
        _devData.Clear();
        _devProfile = null;
        _refreshing = true;

        // Новый refresh важнее любой незавершённой загрузки/догрузки арта.
        CancelArtFetch();
        _loadGeneration++;
        var generationAtStart = _loadGeneration;

        EnterBusy(L.T("status_reading_snapshots"));
        try
        {
            // ComboBox с TwoWay-биндингом обнуляет SelectedSnapshot при
            // Snapshots.Clear(). Запоминаем выбор до перестройки коллекции,
            // иначе ручной Refresh с архивного снимка уводит на latest.
            var keepId = SelectedSnapshot?.Id ?? Data?.Snapshot.Id;
            _selectionDuringRefresh = null;

            var meta = await Task.Run(_dataService.LoadMeta);
            var snapshots = await Task.Run(_dataService.LoadSnapshots);
            Meta = meta;
            Snapshots.Clear();
            foreach (var item in snapshots.OrderByDescending(item => item.Id)) Snapshots.Add(item);
            OnPropertyChanged(nameof(Snapshots));
            OnPropertyChanged(nameof(FirstSnapshot));

            var preferredId = selectLatest ? meta.Latest?.Id : keepId ?? meta.Latest?.Id;
            var target = Snapshots.FirstOrDefault(item => item.Id == preferredId) ?? Snapshots.FirstOrDefault();
            if (target == null)
            {
                CancelArtFetch();
                SelectSnapshotSilently(null);
                Data = null;
                Chart = null;
                CompareDiff = null;
                CompareHint = "";
                ApplyRosterFilters();
                ApplyAchievementFilters();
                ClearSnapshotFailure();
                StatusIsError = true;
                StatusMessage = L.T("status_no_snapshots");
                return;
            }

            // Пользователь выбрал снимок, пока читались meta/snapshots:
            // не перетираем его выбор и не запускаем вторую загрузку.
            if (generationAtStart != _loadGeneration)
            {
                var wantedId = _selectionDuringRefresh ?? keepId;
                if (Snapshots.FirstOrDefault(item => item.Id == wantedId) is { } keep)
                    SelectSnapshotSilently(keep);
                return;
            }

            SelectSnapshotSilently(target);
            await LoadSnapshotAsync(target.Id, false);
        }
        catch (Exception exception)
        {
            if (!HasSnapshotFailure)
            {
                StatusIsError = true;
                StatusMessage = exception.Message;
            }
        }
        finally
        {
            LeaveBusy();
            _refreshing = false;
            UpdateFreshness();
        }
    }

    public async Task SelectSnapshotAsync(int? snapshotId)
    {
        if (snapshotId is null) return;
        var target = Snapshots.FirstOrDefault(item => item.Id == snapshotId);
        if (target == null) return;
        if (SelectedSnapshot?.Id == target.Id && Data?.Snapshot.Id == target.Id) return;
        SelectSnapshotSilently(target);
        await LoadSnapshotAsync(target.Id, manageBusy: false);
    }

    public async Task OpenSnapshotAsync(SnapshotSummary? snapshot)
    {
        if (snapshot == null) return;
        await SelectSnapshotAsync(snapshot.Id);
    }

    private void SelectSnapshotSilently(SnapshotSummary? snapshot)
    {
        if (_refreshing && snapshot != null) _selectionDuringRefresh = snapshot.Id;
        _suppressSelection = true;
        SelectedSnapshot = snapshot;
        _suppressSelection = false;
    }

    private async Task LoadSnapshotAsync(int snapshotId, bool manageBusy = true)
    {
        if (_devData.TryGetValue(snapshotId, out _))
        {
            LoadDevSnapshot(snapshotId);
            return;
        }

        var generation = ++_loadGeneration;
        CancelArtFetch();
        if (manageBusy) EnterBusy(L.T("status_loading_snapshot"));

        try
        {
            var data = await Task.Run(() => _dataService.LoadSnapshot(snapshotId));
            if (generation != _loadGeneration) return;

            // Сбрасываем Paths/Cache до создания карточек: файлы, уже лежащие
            // в арт-паке/кэше, должны находиться без ожидания сети.
            OperatorArt.Initialize();

            Data = data;
            var summary = Snapshots.FirstOrDefault(item => item.Id == snapshotId);
            if (summary != null && SelectedSnapshot?.Id != snapshotId) SelectSnapshotSilently(summary);

            // Снимок уже показан. Арт догружаем фоном и обновляем карточки,
            // когда файлы реально появятся.
            StartArtFetch(data.Operators, generation);
            ApplyData(data);
            ClearSnapshotFailure();
            StatusIsError = false;
            StatusMessage = "";
        }
        catch (Exception exception)
        {
            if (generation != _loadGeneration) return;
            if (!HasSnapshotFailure)
            {
                StatusIsError = true;
                StatusMessage = exception.Message;
            }
            RevertSelectionToShownData();
        }
        finally
        {
            if (manageBusy) LeaveBusy();
            if (generation == _loadGeneration) UpdateFreshness();
        }
    }

    private void RevertSelectionToShownData()
    {
        if (Data?.Snapshot.Id is not int shownId) return;
        var summary = Snapshots.FirstOrDefault(item => item.Id == shownId);
        if (summary != null) SelectSnapshotSilently(summary);
    }

    private void StartArtFetch(IReadOnlyList<OperatorModel> operators, int generation)
    {
        if (!_autoDownloadArt)
        {
            OnPropertyChanged(nameof(ShowArtBanner));
            return;
        }

        // Вторая пачка поверх уже идущей для того же снимка не нужна:
        // повторное включение тумблера не должно дублировать загрузки.
        if (_artFetching && generation == _artGeneration && _artCts is { IsCancellationRequested: false }) return;

        CancelArtFetch();
        var previous = _artTask;
        var cts = new CancellationTokenSource();
        _artCts = cts;
        _artGeneration = generation;
        _artFetching = true;
        _artFetchCompleted = 0;
        _artFetchTotal = 0;
        OnPropertyChanged(nameof(IsArtFetching));
        OnPropertyChanged(nameof(ArtFetchCompleted));
        OnPropertyChanged(nameof(ArtFetchTotal));
        OnPropertyChanged(nameof(ArtFetchProgress));
        OnPropertyChanged(nameof(ArtFetchProgressText));
        OnPropertyChanged(nameof(ShowArtBanner));
        _artTask = FetchArtQueuedAsync(previous, operators, generation, cts);
    }

    /// <summary>
    /// Дожидается завершения предыдущей пачки, чтобы отменённая загрузка не
    /// дописала файл/source.json после новой. Очередь считается в фоне:
    /// <see cref="OperatorArtCache.CollectPending"/> читает файлы и
    /// потокобезопасные словари <see cref="OperatorArt"/>, не трогая WPF.
    /// </summary>
    private async Task FetchArtQueuedAsync(
        Task previous,
        IReadOnlyList<OperatorModel> operators,
        int generation,
        CancellationTokenSource cts)
    {
        try
        {
            try
            {
                await previous;
            }
            catch (Exception)
            {
                // Прошлая пачка уже сообщила о своей ошибке; очередь не рушим.
            }

            IReadOnlyList<PendingArt> pending;
            try
            {
                pending = await Task.Run(
                    () => OperatorArtCache.CollectPending(operators, cts.Token),
                    cts.Token);
            }
            catch (OperationCanceledException)
            {
                CompleteArtFetch(cts);
                return;
            }
            catch (Exception exception)
            {
                AppLog.Error("art-queue", exception);
                CompleteArtFetch(cts);
                return;
            }

            if (cts.IsCancellationRequested || generation != _loadGeneration)
            {
                CompleteArtFetch(cts);
                return;
            }

            if (pending.Count == 0)
            {
                // Нечего догружать: карточки уже показывают локальный арт/букву.
                CompleteArtFetch(cts);
                OnPropertyChanged(nameof(ShowArtBanner));
                return;
            }

            _artFetchTotal = pending.Count;
            OnPropertyChanged(nameof(ArtFetchTotal));
            OnPropertyChanged(nameof(ArtFetchProgress));
            OnPropertyChanged(nameof(ArtFetchProgressText));
            await FetchArtAsync(operators, pending, generation, cts);
        }
        finally
        {
            // Страховка на непредвиденное исключение до FetchArtAsync.
            if (ReferenceEquals(_artCts, cts) && _artFetching)
                CompleteArtFetch(cts);
        }
    }

    private async Task FetchArtAsync(
        IReadOnlyList<OperatorModel> operators,
        IReadOnlyList<PendingArt> pending,
        int generation,
        CancellationTokenSource cts)
    {
        var completed = false;
        var wasCurrent = false;
        try
        {
            var progress = new Progress<ArtFetchProgress>(value =>
            {
                // Колбэк мог быть поставлен в очередь до отмены этой загрузки.
                if (!ReferenceEquals(_artCts, cts)) return;
                _artFetchCompleted = value.Completed;
                _artFetchTotal = value.Total;
                OnPropertyChanged(nameof(ArtFetchCompleted));
                OnPropertyChanged(nameof(ArtFetchTotal));
                OnPropertyChanged(nameof(ArtFetchProgress));
                OnPropertyChanged(nameof(ArtFetchProgressText));
            });
            // Task.Run уводит файловый I/O и HTTP с UI-контекста.
            await Task.Run(() => OperatorArtCache.EnsureAsync(pending, cts.Token, progress), cts.Token);
            completed = !cts.IsCancellationRequested;
        }
        catch (OperationCanceledException)
        {
            // Штатная отмена при смене снимка/закрытии.
        }
        catch (Exception exception)
        {
            // Сеть/файлы не должны мешать уже показанному снимку.
            AppLog.Error("art-fetch", exception);
        }
        finally
        {
            wasCurrent = ReferenceEquals(_artCts, cts);
            CompleteArtFetch(cts);
        }

        if (!completed || !wasCurrent || generation != _loadGeneration) return;

        // Продолжение после await Task.Run возвращается в UI-контекст.
        try
        {
            OperatorArt.Initialize();
            foreach (var op in operators) op.RefreshArt();
            OnPropertyChanged(nameof(ShowArtBanner));
        }
        catch (Exception exception)
        {
            // Не уведомили карточки — не критично; они обновятся при смене страницы.
            AppLog.Error("art-refresh", exception);
        }
    }

    private void CompleteArtFetch(CancellationTokenSource cts)
    {
        if (!ReferenceEquals(_artCts, cts))
        {
            cts.Dispose();
            return;
        }

        _artCts = null;
        _artFetching = false;
        _artGeneration = -1;
        _artFetchCompleted = 0;
        _artFetchTotal = 0;
        OnPropertyChanged(nameof(IsArtFetching));
        OnPropertyChanged(nameof(ArtFetchCompleted));
        OnPropertyChanged(nameof(ArtFetchTotal));
        OnPropertyChanged(nameof(ArtFetchProgress));
        OnPropertyChanged(nameof(ArtFetchProgressText));
        OnPropertyChanged(nameof(ShowArtBanner));
        cts.Dispose();
    }

    private void ApplyData(SnapshotData data)
    {
        var elements = data.Operators.Select(item => item.Element).Where(item => !string.IsNullOrWhiteSpace(item)).Distinct().OrderBy(item => item).ToList();
        var classes = data.Operators.Select(item => item.Class).Where(item => !string.IsNullOrWhiteSpace(item)).Distinct().OrderBy(item => item).ToList();
        var selectedElementKey = SelectedElement?.Key ?? FilterAllKey;
        var selectedClassKey = SelectedClass?.Key ?? FilterAllKey;
        ReplaceOptions(ElementOptions, BuildValueOptions(elements!, "element"));
        ReplaceOptions(ClassOptions, BuildValueOptions(classes!, "class"));
        SelectedElement = ElementOptions.FirstOrDefault(item => item.Key == selectedElementKey) ?? ElementOptions[0];
        SelectedClass = ClassOptions.FirstOrDefault(item => item.Key == selectedClassKey) ?? ClassOptions[0];

        var categories = data.Achievements.Select(item => item.Category).Where(item => !string.IsNullOrWhiteSpace(item)).Distinct().OrderBy(item => item).ToList();
        var selectedCategoryKey = SelectedAchievementCategory?.Key ?? FilterAllKey;
        ReplaceOptions(AchievementCategories, BuildAchievementCategoryOptions(categories!));
        SelectedAchievementCategory = AchievementCategories.FirstOrDefault(item => item.Key == selectedCategoryKey) ?? AchievementCategories[0];

        ApplyRosterFilters();
        ApplyAchievementFilters();
        BuildChart();
        SetupCompare(data);
        OnPropertyChanged(nameof(HasData));
        OnPropertyChanged(nameof(PlatedCount));
        OnPropertyChanged(nameof(InventoryText));
        OnPropertyChanged(nameof(DomainsCount));
        OnPropertyChanged(nameof(ShowArtBanner));
        UpdateFreshness();
    }

    private static List<LocalizedOption> BuildValueOptions(IEnumerable<string> values, string? prefix = null) =>
    [
        new LocalizedOption { Key = FilterAllKey, LabelKey = "filter_all" },
        .. values.Select(value => new LocalizedOption
        {
            Key = value,
            LabelKey = prefix is null ? null : $"{prefix}_{value.ToLowerInvariant().Replace(' ', '_').Replace('-', '_')}",
            Fallback = value,
        }),
    ];

    private static List<LocalizedOption> BuildAchievementCategoryOptions(IEnumerable<string> values) =>
    [
        new LocalizedOption { Key = FilterAllKey, LabelKey = "filter_all" },
        .. values.Select(value => new LocalizedOption
        {
            Key = value,
            Fallback = ContentCatalog.AchievementGroup(value),
        }),
    ];

    private static void ReplaceOptions<T>(ObservableCollection<T> target, IEnumerable<T> values)
    {
        var list = values.ToList();
        if (target.SequenceEqual(list)) return;
        target.Clear();
        foreach (var value in list) target.Add(value);
    }

    /// <summary>
    /// Сброс фильтров при исчезновении данных: иначе после пустого снимка
    /// остаются чужие условия и пользователь видит «ничего не найдено».
    /// </summary>
    private void ResetFilters()
    {
        if (_suppressFilterReset) return;
        _suppressFilterReset = true;
        try
        {
            _rosterSearch = "";
            _achievementSearch = "";
            _selectedRarity = RarityOptions.FirstOrDefault();
            _selectedElement = ElementOptions.FirstOrDefault();
            _selectedClass = ClassOptions.FirstOrDefault();
            _selectedSort = SortOptions.FirstOrDefault();
            _selectedAchievementCategory = AchievementCategories.FirstOrDefault();
            OnPropertyChanged(nameof(RosterSearch));
            OnPropertyChanged(nameof(AchievementSearch));
            OnPropertyChanged(nameof(SelectedRarity));
            OnPropertyChanged(nameof(SelectedElement));
            OnPropertyChanged(nameof(SelectedClass));
            OnPropertyChanged(nameof(SelectedSort));
            OnPropertyChanged(nameof(SelectedAchievementCategory));
        }
        finally
        {
            _suppressFilterReset = false;
        }
        ApplyRosterFilters();
        ApplyAchievementFilters();
    }

    private void ApplyRosterFilters()
    {
        var source = Data == null ? new List<OperatorModel>() : Data.Operators.ToList();
        if (ShowTestOperators) source.AddRange(TestOperators);

        if (Data == null)
        {
            FilteredOperators.Clear();
            RosterCountText = "";
            OnPropertyChanged(nameof(HasRosterResults));
            return;
        }

        var query = RosterSearch.Trim();
        var rarityKey = SelectedRarity?.Key ?? FilterAllKey;
        var elementKey = SelectedElement?.Key ?? FilterAllKey;
        var classKey = SelectedClass?.Key ?? FilterAllKey;
        var filtered = source.Where(op =>
        {
            if (rarityKey != FilterAllKey && $"{(char)('0' + (op.Rarity ?? 0))}" != rarityKey) return false;
            if (elementKey != FilterAllKey && op.Element != elementKey) return false;
            if (classKey != FilterAllKey && op.Class != classKey) return false;
            return query.Length == 0 ||
                   $"{op.Name} {op.DisplayName} {op.WeaponName} {op.WeaponNameText} {op.Class} {op.Element} {op.ClassText} {op.ElementText}".Contains(query, StringComparison.OrdinalIgnoreCase);
        }).ToList();

        filtered = (SelectedSort?.Key ?? "rarity") switch
        {
            "name" => filtered.OrderBy(op => op.DisplayName, StringComparer.OrdinalIgnoreCase).ToList(),
            "potential" => filtered.OrderByDescending(op => op.Potential).ThenByDescending(op => op.Rarity).ThenBy(op => op.Name).ToList(),
            "level" => filtered.OrderByDescending(op => op.Level).ThenByDescending(op => op.Rarity).ThenBy(op => op.Name).ToList(),
            _ => filtered.OrderByDescending(op => op.Rarity).ThenByDescending(op => op.Potential).ThenBy(op => op.Name).ToList(),
        };

        FilteredOperators.Clear();
        foreach (var op in filtered) FilteredOperators.Add(op);
        RosterCountText = $"{FilteredOperators.Count} / {source.Count}";
        OnPropertyChanged(nameof(HasRosterResults));
    }

    private void ApplyAchievementFilters()
    {
        if (Data == null)
        {
            FilteredAchievements.Clear();
            RestartVisibleAchievements();
            OnPropertyChanged(nameof(HasAchievementResults));
            OnPropertyChanged(nameof(AchievementCountText));
            OnPropertyChanged(nameof(AchievementCategoryCount));
            return;
        }

        var query = AchievementSearch.Trim();
        var categoryKey = SelectedAchievementCategory?.Key ?? FilterAllKey;
        var filtered = Data.Achievements.Where(item =>
            (categoryKey == FilterAllKey || item.Category == categoryKey) &&
            (query.Length == 0 ||
             $"{item.Name} {item.DisplayName} {item.DescriptionText} {item.ConditionText} {item.Category} {item.GroupText}"
                 .Contains(query, StringComparison.OrdinalIgnoreCase)));
        FilteredAchievements.Clear();
        foreach (var item in filtered) FilteredAchievements.Add(item);
        RestartVisibleAchievements();
        OnPropertyChanged(nameof(HasAchievementResults));
        OnPropertyChanged(nameof(AchievementCountText));
        OnPropertyChanged(nameof(AchievementCategoryCount));
    }

    /// <summary>
    /// Открытие «Достижений» не строит все 164 карточки сразу: первая пачка
    /// добавляется синхронно, остальные — в фоновых проходах диспетчера.
    /// </summary>
    public void ActivateAchievements()
    {
        _achievementsActive = true;
        var generation = _achievementFillGeneration;
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null)
        {
            FillVisibleAchievements(generation, schedule: true);
            return;
        }

        // Первую пачку уже показали при загрузке данных; следующую добавляем
        // после первого кадра, чтобы открытие не блокировалось лишним layout.
        dispatcher.BeginInvoke(
            new Action(() => FillVisibleAchievements(generation, schedule: true)),
            DispatcherPriority.Background);
    }

    public void DeactivateAchievements()
    {
        _achievementsActive = false;
        // Оставляем только первую пачку: следующее открытие снова быстрое.
        RestartVisibleAchievements();
    }

    private void RestartVisibleAchievements()
    {
        _achievementFillGeneration++;
        VisibleAchievements.Clear();
        FillVisibleAchievements(_achievementFillGeneration, schedule: _achievementsActive);
    }

    private void FillVisibleAchievements(int generation, bool schedule)
    {
        if (generation != _achievementFillGeneration) return;

        var source = FilteredAchievements;
        var end = Math.Min(VisibleAchievements.Count + AchievementBatchSize, source.Count);
        for (var index = VisibleAchievements.Count; index < end; index++)
            VisibleAchievements.Add(source[index]);

        if (!schedule || end >= source.Count) return;

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null) return;
        dispatcher.BeginInvoke(
            new Action(() => FillVisibleAchievements(generation, schedule: true)),
            DispatcherPriority.Background);
    }

    private void BuildChart()
    {
        if (Data == null || SelectedMetric == null) return;
        var points = new List<ChartPoint>();
        foreach (var snapshot in Snapshots.OrderBy(item => item.Id))
        {
            var value = MetricValue(snapshot, SelectedMetric.Key);
            if (value == null) continue;
            points.Add(new ChartPoint
            {
                SnapshotId = snapshot.Id,
                Value = value.Value,
                Label = $"#{snapshot.Id}",
                DateText = snapshot.DisplayDateShort,
            });
        }

        ChartPoint? firstPoint = null;
        ChartPoint? lastPoint = null;
        int? rangeStart = null;
        int? rangeEnd = null;
        if (CompareA is { } compareA && CompareB is { } compareB && compareA.Id != compareB.Id)
        {
            var pointA = points.FirstOrDefault(point => point.SnapshotId == compareA.Id);
            var pointB = points.FirstOrDefault(point => point.SnapshotId == compareB.Id);
            if (pointA != null && pointB != null)
            {
                firstPoint = pointA;
                lastPoint = pointB;
                rangeStart = Math.Min(compareA.Id, compareB.Id);
                rangeEnd = Math.Max(compareA.Id, compareB.Id);
            }
        }

        firstPoint ??= points.FirstOrDefault();
        lastPoint ??= points.LastOrDefault();
        var first = firstPoint?.Value;
        var last = lastPoint?.Value;
        var delta = points.Count > 1 && first != null && last != null ? last - first : null;
        var deltaText = delta is null or 0
            ? null
            : $"{(delta > 0 ? "+" : "")}{FormatMetric(delta.Value)}";
        Chart = new ChartModel
        {
            Label = SelectedMetric.Label,
            Points = points,
            ValueText = last == null ? "—" : FormatMetric(last.Value),
            DeltaText = delta is null
                ? ""
                : delta == 0
                    ? rangeStart is not null && rangeEnd is not null && CompareA is { } aZero && CompareB is { } bZero
                        ? L.T("chart_delta_compare_zero", aZero.Id, bZero.Id)
                        : L.T("chart_no_changes")
                    : rangeStart is not null && rangeEnd is not null && CompareA is { } a && CompareB is { } b
                        ? L.T("chart_delta_compare", a.Id, b.Id, deltaText)
                        : L.T("chart_delta_period", deltaText),
            RangeStartId = rangeStart,
            RangeEndId = rangeEnd,
        };
    }

    private void SetupCompare(SnapshotData data)
    {
        _suppressCompare = true;
        CompareB = Snapshots.FirstOrDefault(item => item.Id == data.Snapshot.Id);
        CompareA = data.PreviousId is int previousId
            ? Snapshots.FirstOrDefault(item => item.Id == previousId)
            : CompareB;
        _suppressCompare = false;
        CompareDiff = null;
        BuildChart();
        _ = LoadCompareAsync();
    }

    private async Task LoadCompareAsync()
    {
        var generation = ++_compareGeneration;
        var a = CompareA;
        var b = CompareB;
        if (a == null || b == null || a.Id == b.Id)
        {
            CompareDiff = null;
            CompareHint = "";
            IsCompareLoading = false;
            return;
        }

        if (_devData.TryGetValue(a.Id, out var aData) && _devData.TryGetValue(b.Id, out var bData))
        {
            CompareDiff = DiffService.Compute(aData, bData);
            CompareHint = $"#{a.Id} → #{b.Id} · DEV";
            IsCompareLoading = false;
            return;
        }

        IsCompareLoading = true;
        CompareHint = $"#{a.Id} → #{b.Id}";
        try
        {
            var diff = await Task.Run(() => _dataService.LoadDiff(a.Id, b.Id));
            if (generation != _compareGeneration) return;
            CompareDiff = diff;
        }
        catch (Exception exception)
        {
            if (generation != _compareGeneration) return;
            CompareDiff = null;
            CompareHint = exception.Message;
        }
        finally
        {
            if (generation == _compareGeneration) IsCompareLoading = false;
        }
    }

    private void LoadDevProfile(bool navigate = true)
    {
        if (!_useDevProfile)
        {
            _useDevProfile = true;
            OnPropertyChanged(nameof(UseDevProfile));
        }

        _devProfile = DevDataService.Create();
        _devData.Clear();
        foreach (var entry in _devProfile.Data) _devData[entry.Key] = entry.Value;

        Snapshots.Clear();
        foreach (var snapshot in _devProfile.Snapshots.OrderByDescending(item => item.Id)) Snapshots.Add(snapshot);
        OnPropertyChanged(nameof(Snapshots));
        OnPropertyChanged(nameof(FirstSnapshot));

        var latest = _devProfile.Snapshots[^1];
        Meta = new SnapshotMeta
        {
            Latest = latest,
            SnapshotsCount = _devProfile.Snapshots.Count,
            CurrentVersion = "1.6",
            AgeDays = 0,
            Now = DateTimeOffset.Now,
        };
        SelectSnapshotSilently(latest);
        LoadDevSnapshot(latest.Id);
        SettingsStatus = L.T("settings_status_dev_loaded");
        if (navigate) RequestNavigate("dynamics");
    }

    private void LoadDevSnapshot(int snapshotId)
    {
        if (!_devData.TryGetValue(snapshotId, out var data)) return;

        // DEV-данные применяются синхронно и важнее незавершённой реальной
        // загрузки: инвалидируем generation и останавливаем фоновый арт.
        CancelArtFetch();
        _loadGeneration++;

        Data = data;
        var summary = Snapshots.FirstOrDefault(item => item.Id == snapshotId);
        if (summary != null) SelectSnapshotSilently(summary);
        ApplyData(data);
        ClearSnapshotFailure();
        StatusIsError = false;
        StatusMessage = "";
        UpdateFreshness();
    }

    private void AddTestOperator()
    {
        _testOperatorSeq++;
        var random = Random.Shared;
        var elements = new[] { "Physical", "Heat", "Electric", "Cryo", "Nature" };
        var classes = new[] { "Vanguard", "Guard", "Defender", "Caster", "Striker", "Supporter" };
        var weapons = new[] { "Test Frame", "Null Edge", "Dummy Lance", "Sample Blade" };
        var element = elements[random.Next(elements.Length)];
        var cls = classes[random.Next(classes.Length)];
        var rarity = random.Next(4, 7);
        var name = $"Test Subject {_testOperatorSeq:00}";

        var op = new OperatorModel
        {
            Name = name,
            CharId = $"dev-{_testOperatorSeq:00}",
            Rarity = rarity,
            Element = element,
            Class = cls,
            Potential = random.Next(0, 6),
            Level = random.Next(1, 91),
            Evolve = random.Next(0, 5),
            OwnTs = "1793000000",
            WeaponName = weapons[random.Next(weapons.Length)],
            WeaponType = "Test",
            WeaponRarity = rarity,
            WeaponLevel = random.Next(1, 91),
            WeaponRefine = random.Next(0, 6),
            WeaponBreakthrough = random.Next(0, 4),
            Skills = [new SkillModel { Name = "Random Skill", Type = "Basic", Level = random.Next(1, 11), Max = 10 }],
            Talents = new TalentModel { BreakNode = "charBreak2", PassiveCount = 2, FactoryCount = 1, ShipCount = 1 },
        };

        TestOperators.Add(op);
        _showTestOperators = true;
        OnPropertyChanged(nameof(ShowTestOperators));
        ApplyRosterFilters();
        SettingsStatus = L.T("settings_status_stub_added", name);
        RequestNavigate("roster");
    }

    private void AddVesper()
    {
        if (TestOperators.Any(item => item.Name == "Vesper"))
        {
            SettingsStatus = L.T("settings_status_vesper_exists");
            RequestNavigate("roster");
            return;
        }

        TestOperators.Add(DevDataService.CreateVesper());
        _showTestOperators = true;
        OnPropertyChanged(nameof(ShowTestOperators));
        ApplyRosterFilters();
        SettingsStatus = L.T("settings_status_vesper_added");
        RequestNavigate("roster");
    }

    private void ResetTestData()
    {
        TestOperators.Clear();
        _testOperatorSeq = 0;
        _devData.Clear();
        _devProfile = null;
        _showTestOperators = false;
        OnPropertyChanged(nameof(ShowTestOperators));

        if (_useDevProfile)
        {
            _useDevProfile = false;
            OnPropertyChanged(nameof(UseDevProfile));
            _ = RefreshAsync(true);
        }
        else
        {
            ApplyRosterFilters();
        }

        SettingsStatus = L.T("settings_status_reset");
    }

    private void RequestNavigate(string key) => NavigateRequested?.Invoke(this, key);

    private void OnLanguagesChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(LanguageOptions));
        var target = LanguageOptions
            .FirstOrDefault(item => item.Code == LocalizationService.Instance.LanguagePreference)
            ?? LanguageOptions.FirstOrDefault();
        if (target == null) return;
        _selectedLanguage = target;
        OnPropertyChanged(nameof(SelectedLanguage));
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        SetPage(_currentPageKey);
        StatusMessage = "";
        ClearSnapshotFailure();
        SettingsStatus = L.T("settings_status_language_changed");

        foreach (var item in NavItems) item.Refresh();
        foreach (var item in Metrics) item.Refresh();
        RefreshOptionLabels(RarityOptions);
        RefreshOptionLabels(ElementOptions);
        RefreshOptionLabels(ClassOptions);
        RefreshOptionLabels(SortOptions);
        RefreshOptionLabels(AchievementCategories);

        OnPropertyChanged(string.Empty);
        BuildChart();
        _ = ReloadForLanguageAsync();
    }

    private static void RefreshOptionLabels(IEnumerable<LocalizedOption> options)
    {
        foreach (var option in options) option.Refresh();
    }

    private void ReloadLanguages()
    {
        LocalizationService.Instance.Reload();
        SettingsStatus = L.T("settings_status_languages_reloaded", LocalizationService.Instance.CurrentLanguageName);
    }

    private async Task ReloadForLanguageAsync()
    {
        if (Data == null && SelectedSnapshot == null) return;

        if (_useDevProfile)
        {
            var selectedId = SelectedSnapshot?.Id ?? Data!.Snapshot.Id;
            LoadDevProfile(navigate: false);
            var target = _devProfile?.Snapshots.FirstOrDefault(item => item.Id == selectedId);
            if (target != null)
            {
                SelectSnapshotSilently(target);
                LoadDevSnapshot(selectedId);
            }
            return;
        }

        await LoadSnapshotAsync(SelectedSnapshot?.Id ?? Data!.Snapshot.Id, false);
    }

    private async Task TakeSnapshotAsync()
    {
        if (IsBusy) return;
        if (!TokenService.HasToken(RepoRoot))
        {
            TokenRequired?.Invoke(this, EventArgs.Empty);
            return;
        }
        CancelArtFetch();
        ClearSnapshotFailure();
        _snapshotCts?.Cancel();
        _snapshotCts?.Dispose();
        var snapshotCts = new CancellationTokenSource();
        _snapshotCts = snapshotCts;
        EnterBusy(L.T("status_taking_snapshot"));
        StatusIsError = false;
        StatusMessage = L.T("status_starting_snapshot");
        try
        {
            var result = await _updateService.RunAsync(_autoDownloadArt, snapshotCts.Token);
            if (!result.Ok)
            {
                ShowSnapshotFailure(result.Output, result.Error, result.FailureCode);
                return;
            }
            await RefreshAsync(true);
            RefreshArtStatus();
            var latestId = Meta?.Latest?.Id;
            ClearSnapshotFailure();
            StatusIsError = false;
            StatusMessage = latestId is null
                ? L.T("status_snapshot_ready", result.Duration.TotalSeconds)
                : L.T("status_snapshot_ready_id", latestId, result.Duration.TotalSeconds);
        }
        catch (Exception exception)
        {
            ShowSnapshotFailure(null, exception.Message);
        }
        finally
        {
            if (ReferenceEquals(_snapshotCts, snapshotCts))
            {
                _snapshotCts = null;
                snapshotCts.Dispose();
            }
            LeaveBusy();
        }
    }

    private void UpdateFreshness()
    {
        var latest = Meta?.Latest;
        if (latest == null)
        {
            FreshnessText = L.T("freshness_none");
            FreshnessState = "Bad";
            return;
        }

        var isArchive = Data != null && Data.Snapshot.Id != latest.Id;
        var versionMismatch = Meta?.CurrentVersion != null && latest.GameVersion != null && Meta.CurrentVersion != latest.GameVersion;
        var old = Meta?.AgeDays is >= 7;
        if (versionMismatch)
        {
            FreshnessText = L.T("freshness_version_changed");
            FreshnessState = "Bad";
        }
        else if (old)
        {
            FreshnessText = L.T("freshness_old");
            FreshnessState = "Warn";
        }
        else
        {
            FreshnessText = L.T("freshness_fresh", Ago(latest.TakenAtServer));
            FreshnessState = "Good";
        }
        if (isArchive)
        {
            FreshnessText = L.T("freshness_archive", Data?.Snapshot.Id ?? 0);
            FreshnessState = "Warn";
        }
    }

    private static string Ago(string? iso)
    {
        if (!DateTimeOffset.TryParse(iso, out var date)) return "—";
        var span = DateTimeOffset.Now - date;
        if (span.TotalMinutes < 1) return L.T("ago_just_now");
        if (span.TotalHours < 1) return L.T("ago_minutes", (int)span.TotalMinutes);
        if (span.TotalDays < 1) return L.T("ago_hours_minutes", (int)span.TotalHours, (int)span.Minutes);
        return L.T("ago_days_hours", (int)span.TotalDays, (int)span.Hours);
    }

    private static double? MetricValue(SnapshotSummary snapshot, string key) => key switch
    {
        "player_level" => snapshot.PlayerLevel,
        "world_level" => snapshot.WorldLevel,
        "stamina" => snapshot.Stamina,
        "bp_level" => snapshot.BpLevel,
        "achieve_count" => snapshot.AchieveCount,
        "char_num" => snapshot.CharNum,
        "weapon_num" => snapshot.WeaponNum,
        "doc_num" => snapshot.DocNum,
        "credit" => snapshot.Credit,
        "seek" => snapshot.Seek,
        _ => null,
    };

    private static string FormatMetric(double value) =>
        value == Math.Truncate(value)
            ? value.ToString("N0", AppCulture.Current)
            : value.ToString("N1", AppCulture.Current);

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
