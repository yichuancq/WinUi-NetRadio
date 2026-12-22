using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;
using Windows.UI;
using WinUi_NetRadio.Data;
using WinUi_NetRadio.Helpers;
using WinUi_NetRadio.Models;
using WinUi_NetRadio.Services;

namespace WinUi_NetRadio.ViewModels;

/// <summary>
/// 汇总电台目录、导航筛选、当前播放、收藏、历史和外观设置。
/// XAML 只绑定此处的状态，具体的媒体操作交给 RadioPlaybackService。
/// </summary>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    // 与参考项目一致，单个筛选结果最多展示 200 条，避免一次创建过多卡片。
    private const int StationLimit = 200;
    private readonly StationCatalogService _catalogService = new();
    private readonly LocalStateService _state = new();
    private readonly RadioPlaybackService _playback = new();
    private readonly StationArtworkColorService _artworkColors = new();
    private readonly DispatcherQueue? _dispatcher = DispatcherQueue.GetForCurrentThread();
    private readonly HashSet<string> _favoriteIds;
    private Color? _artworkTint;
    private int _artTintRequestId;
    private IReadOnlyList<RadioStation> _catalog = Array.Empty<RadioStation>();
    private string _query = string.Empty;
    private string _activeNavKey = "all";
    private string _currentView = "home";
    private string _errorMessage = string.Empty;
    private string _playbackStatus = "在线直播";
    private string _customAccentHex;
    private string _vinylColorId;
    private string _vinylSpinSpeed;
    private string _coverId;
    private RadioStation? _currentStation;
    private bool _isCatalogLoading;
    private bool _isPlaying;
    private bool _isLightTheme;
    private bool _isSidebarOpen = true;
    private bool _showTonearm;
    private bool _showSpectrum;
    private double _tonearmOrbitAngle;
    private bool _isMuted;
    private double _volume = 85;

    public MainViewModel()
    {
        // 本地设置的键名沿用参考项目，便于理解与核对原有行为。
        _favoriteIds = _state.LoadFavorites();
        _isLightTheme = _state.GetString("net-redio-theme", "dark") == "light";
        _customAccentHex = _state.GetString("net-redio-theme-accent");
        if (!ColorUtility.IsValidHex(_customAccentHex)) _customAccentHex = string.Empty;

        _vinylColorId = _state.GetString("net-redio-vinyl-base-color", "black");
        _vinylSpinSpeed = _state.GetString("net-redio-vinyl-spin-speed", "default");
        _coverId = _state.GetString("net-redio-cover-id", "cover-1");
        _showTonearm = _state.GetBool("net-redio-show-tonearm", true);
        _showSpectrum = _state.GetBool("net-redio-show-spectrum", true);
        _tonearmOrbitAngle = ReadTonearmOffset("net-redio-tonearm-orbit-angle");

        // 历史记录启动时一次性恢复，之后的增删通过 ObservableCollection 通知界面。
        foreach (var item in _state.LoadHistory()) History.Add(item);

        AccentPalette = PaletteHexes.Select(CreateColorOption).ToList();
        CoverOptions = new[]
        {
            new CoverOption
            {
                Id = "cover-1",
                Label = "封面 1",
                Description = "经典封面",
                ImageSource = new BitmapImage(new Uri("ms-appx:///Assets/cover/封面1.png"))
            },
            new CoverOption
            {
                Id = "cover-2",
                Label = "午夜回声",
                Description = "深蓝星夜",
                ImageSource = new SvgImageSource { UriSource = new Uri("ms-appx:///Assets/cover/cover-2.svg") }
            },
            new CoverOption
            {
                Id = "cover-3",
                Label = "日落电波",
                Description = "暖色余晖",
                ImageSource = new SvgImageSource { UriSource = new Uri("ms-appx:///Assets/cover/cover-3.svg") }
            },
            new CoverOption
            {
                Id = "cover-4",
                Label = "林间漫游",
                Description = "静谧绿意",
                ImageSource = new SvgImageSource { UriSource = new Uri("ms-appx:///Assets/cover/cover-4.svg") }
            }
        };
        if (!CoverOptions.Any(option => option.Id == _coverId)) _coverId = "cover-1";
        UpdateCoverSelections();

        VinylColors = new[]
        {
            new VinylColorOption { Id = "black", Label = "黑", Brush = Brush("#2A2D35") },
            new VinylColorOption { Id = "white", Label = "白", Brush = Brush("#E4E7EF") },
            new VinylColorOption { Id = "blue", Label = "蓝", Brush = Brush("#355A8C") },
            new VinylColorOption { Id = "red", Label = "红", Brush = Brush("#A63D48") },
            new VinylColorOption { Id = "yellow", Label = "黄", Brush = Brush("#C9A227") }
        };
        SpeedOptions = new[]
        {
            new SpinSpeedOption { Id = "default", Label = "默认", DurationSeconds = 1.8 },
            new SpinSpeedOption { Id = "slow", Label = "慢", DurationSeconds = 4 },
            new SpinSpeedOption { Id = "fast", Label = "快", DurationSeconds = 0.92 }
        };

        if (!VinylColors.Any(option => option.Id == _vinylColorId)) _vinylColorId = "black";
        if (!SpeedOptions.Any(option => option.Id == _vinylSpinSpeed)) _vinylSpinSpeed = "default";
        UpdateVinylSelections();
        UpdateSpeedSelections();
        LoadRecentAccents();
        UpdateAccentSelections();
        UpdateStageTint();

        // 播放服务的事件可能来自媒体线程，服务内部会先切回 UI 线程。
        _playback.PlayingChanged += OnPlayingChanged;
        _playback.StatusChanged += OnPlaybackStatusChanged;
        _playback.PlaybackFailed += OnPlaybackFailed;
    }

    public event Action? ThemeOrAccentChanged;
    public event Action? VinylAppearanceChanged;

    public ObservableCollection<RadioStation> Stations { get; } = new();
    public ObservableCollection<ListenHistoryItem> History { get; } = new();
    public ObservableCollection<ColorOption> RecentAccents { get; } = new();
    public IReadOnlyList<ContinentGroup> Continents { get; private set; } = CountryNavigationData.Create();
    public IReadOnlyList<ColorOption> AccentPalette { get; }
    public IReadOnlyList<CoverOption> CoverOptions { get; }
    public IReadOnlyList<VinylColorOption> VinylColors { get; }
    public IReadOnlyList<SpinSpeedOption> SpeedOptions { get; }

    public string Query
    {
        get => _query;
        set
        {
            if (SetProperty(ref _query, value))
            {
                OnPropertyChanged(nameof(IsQueryEmpty));
                RefreshStations();
            }
        }
    }

    public string ActiveNavKey
    {
        get => _activeNavKey;
        private set
        {
            if (!SetProperty(ref _activeNavKey, value)) return;
            OnPropertyChanged(nameof(IsAllSelected));
            OnPropertyChanged(nameof(IsFavoritesSelected));
            OnPropertyChanged(nameof(SectionTitle));
            UpdateCountrySelection();
        }
    }

    public bool IsAllSelected => ActiveNavKey == "all";
    public bool IsFavoritesSelected => ActiveNavKey == "favorites";
    public bool HasCurrentStation => CurrentStation is not null;
    public int FavoriteCount => _favoriteIds.Count;
    public string FavoriteCountText => FavoriteCount > 99 ? "99+" : FavoriteCount.ToString();
    public bool HasFavorites => FavoriteCount > 0;
    public bool HasHistory => History.Count > 0;
    public bool IsHistoryEmpty => History.Count == 0;
    public bool HasRecentAccents => RecentAccents.Count > 0;
    public bool IsQueryEmpty => string.IsNullOrEmpty(Query);
    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);
    public string PlayGlyph => IsPlaying ? "\uE769" : "\uE768";
    public string PlayLabel => IsPlaying ? "暂停" : "播放";
    public string ThemeGlyph => IsLightTheme ? "\uE708" : "\uE706";
    public string VolumeGlyph => IsMuted || Volume == 0 ? "\uE74F" : Volume < 45 ? "\uE993" : "\uE995";
    public GridLength SidebarWidth => IsSidebarOpen ? new GridLength(224) : new GridLength(0);

    /// <summary>侧栏边缘的折叠按钮：展开时压在侧栏边界，收起时贴近窗口左侧。</summary>
    public Thickness SidebarToggleMargin => IsSidebarOpen ? new Thickness(-13, 0, 0, 0) : new Thickness(6, 0, 0, 0);
    public string SidebarToggleGlyph => IsSidebarOpen ? "\uE70E" : "\uE70F";

    public TimeSpan VinylSpinDuration => TimeSpan.FromSeconds(SpeedOptions.First(option => option.Id == VinylSpinSpeed).DurationSeconds);
    public string EffectiveAccentHex => !string.IsNullOrWhiteSpace(_customAccentHex) ? _customAccentHex : IsLightTheme ? "#2563eb" : "#3d8bfd";
    public string CatalogSummary => $"内置 {_catalog.Count} 个电台 · 数据文件 Assets/Data/stations.json";
    public string PlayerTitle => CurrentStation?.Name ?? "尚未播放";
    public string StageTitle => CurrentStation?.Name ?? "让世界的声音，在此相遇";
    public string StationCountSummary => IsCatalogLoading ? "正在加载电台…" : $"显示 {Stations.Count} 个电台";

    public string SectionTitle => ActiveNavKey switch
    {
        "all" => "所有电台",
        "favorites" => "我的收藏",
        _ => Continents.SelectMany(group => group.Countries).FirstOrDefault(country => country.NavKey == ActiveNavKey)?.Name is { } name
            ? $"{name} · 电台"
            : "免费流媒体电台"
    };

    public string StageSubtitle => CurrentStation is null
        ? "从下方选择电台，直接连接公开直播流"
        : !string.IsNullOrWhiteSpace(CurrentStation.LastPlaying) ? CurrentStation.LastPlaying
        : !string.IsNullOrWhiteSpace(CurrentStation.Description) ? CurrentStation.Description
        : CurrentStation.MetaLine;

    public string PlayerSubtitle => HasError ? ErrorMessage : CurrentStation is null
        ? "请从电台列表中选择要收听的内容"
        : !string.IsNullOrWhiteSpace(CurrentStation.LastPlaying) ? CurrentStation.LastPlaying
        : _playbackStatus;

    public string EmptyHint
    {
        get
        {
            if (IsCatalogLoading) return "正在加载内置电台清单…";
            if (_catalog.Count == 0) return "无法加载电台清单，请确认 Assets/Data/stations.json 存在且格式正确";
            if (IsFavoritesSelected && FavoriteCount == 0) return "还没有收藏电台，点击电台卡片右上角的星标即可添加";
            if (!string.IsNullOrWhiteSpace(Query)) return "没有找到匹配的电台，请尝试其他关键词";
            if (ActiveNavKey.StartsWith("country:", StringComparison.Ordinal)) return "这个国家在当前清单中暂无可用电台";
            return "暂无电台数据";
        }
    }

    public RadioStation? CurrentStation
    {
        get => _currentStation;
        private set
        {
            if (!SetProperty(ref _currentStation, value)) return;
            OnPropertyChanged(nameof(HasCurrentStation));
            OnPropertyChanged(nameof(PlayerTitle));
            OnPropertyChanged(nameof(PlayerSubtitle));
            OnPropertyChanged(nameof(StageTitle));
            OnPropertyChanged(nameof(StageSubtitle));
        }
    }

    public bool IsCatalogLoading
    {
        get => _isCatalogLoading;
        private set
        {
            if (!SetProperty(ref _isCatalogLoading, value)) return;
            OnPropertyChanged(nameof(StationCountSummary));
            OnPropertyChanged(nameof(EmptyHint));
        }
    }

    public bool IsPlaying
    {
        get => _isPlaying;
        private set
        {
            if (!SetProperty(ref _isPlaying, value)) return;
            OnPropertyChanged(nameof(PlayGlyph));
            OnPropertyChanged(nameof(PlayLabel));
        }
    }

    public bool IsLightTheme
    {
        get => _isLightTheme;
        private set
        {
            if (!SetProperty(ref _isLightTheme, value)) return;
            OnPropertyChanged(nameof(ThemeGlyph));
            OnPropertyChanged(nameof(EffectiveAccentHex));
        }
    }

    public bool IsSidebarOpen
    {
        get => _isSidebarOpen;
        private set
        {
            if (!SetProperty(ref _isSidebarOpen, value)) return;
            OnPropertyChanged(nameof(SidebarWidth));
            OnPropertyChanged(nameof(SidebarToggleMargin));
            OnPropertyChanged(nameof(SidebarToggleGlyph));
        }
    }

    public bool ShowTonearm
    {
        get => _showTonearm;
        set
        {
            if (!SetProperty(ref _showTonearm, value)) return;
            _state.SetBool("net-redio-show-tonearm", value);
        }
    }

    public bool ShowSpectrum
    {
        get => _showSpectrum;
        set
        {
            if (!SetProperty(ref _showSpectrum, value)) return;
            _state.SetBool("net-redio-show-spectrum", value);
        }
    }

    // 唱臂底座位置属于外观设置，使用不变区域格式保存，避免小数点受系统语言影响。
    public double TonearmOrbitAngle
    {
        get => _tonearmOrbitAngle;
        set => SetTonearmOffset(ref _tonearmOrbitAngle, value, "net-redio-tonearm-orbit-angle", nameof(TonearmOrbitAngle));
    }

    public bool IsMuted
    {
        get => _isMuted;
        set
        {
            if (!SetProperty(ref _isMuted, value)) return;
            _playback.IsMuted = value;
            _playback.ApplyVolume();
            OnPropertyChanged(nameof(VolumeGlyph));
        }
    }

    private double ReadTonearmOffset(string key)
    {
        var text = _state.GetString(key, "0");
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value)
            ? value
            : 0;
    }

    private void SetTonearmOffset(ref double field, double value, string key, string propertyName)
    {
        if (!double.IsFinite(value) || !SetProperty(ref field, value, propertyName)) return;
        _state.SetString(key, value.ToString("0.###", CultureInfo.InvariantCulture));
    }

    public double Volume
    {
        get => _volume;
        set
        {
            if (!SetProperty(ref _volume, value)) return;
            _playback.Volume = value;
            _playback.ApplyVolume();
            OnPropertyChanged(nameof(VolumeGlyph));
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (!SetProperty(ref _errorMessage, value)) return;
            OnPropertyChanged(nameof(HasError));
            OnPropertyChanged(nameof(PlayerSubtitle));
        }
    }

    public string VinylSpinSpeed
    {
        get => _vinylSpinSpeed;
        private set
        {
            if (!SetProperty(ref _vinylSpinSpeed, value)) return;
            OnPropertyChanged(nameof(VinylSpinDuration));
        }
    }

    public string VinylColorId
    {
        get => _vinylColorId;
        private set
        {
            if (!SetProperty(ref _vinylColorId, value)) return;
            OnPropertyChanged(nameof(VinylBrush));
        }
    }

    public string CoverId
    {
        get => _coverId;
        private set
        {
            if (!SetProperty(ref _coverId, value)) return;
            OnPropertyChanged(nameof(SelectedCover));
        }
    }

    public CoverOption SelectedCover => CoverOptions.First(option => option.Id == CoverId);

    public Brush VinylBrush
    {
        get
        {
            var colors = VinylColorId switch
            {
                "white" => new[] { "#F4F5F8", "#D4D8E4", "#AEB4C4" },
                "blue" => new[] { "#3D5A8C", "#1A2D52", "#0D1528" },
                "red" => new[] { "#8C3D45", "#521A22", "#280D12" },
                "yellow" => new[] { "#C9A227", "#8A6A14", "#4A3A08" },
                _ => new[] { "#2D3038", "#12141A", "#0A0B0F" }
            };
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            brush.GradientStops.Add(new GradientStop { Color = ColorUtility.FromHex(colors[0]), Offset = 0 });
            brush.GradientStops.Add(new GradientStop { Color = ColorUtility.FromHex(colors[1]), Offset = 0.45 });
            brush.GradientStops.Add(new GradientStop { Color = ColorUtility.FromHex(colors[2]), Offset = 1 });
            return brush;
        }
    }

    /// <summary>
    /// 舞台背景画刷：优先使用当前电台封面主色，否则回退到主题强调色。
    /// 画刷实例保持不变，只更新 Color，XAML 绑定无需重建。
    /// </summary>
    public SolidColorBrush StageTintBrush { get; } = new(Windows.UI.Color.FromArgb(0, 0, 0, 0));

    public bool IsHomeVisible => _currentView == "home";
    public bool IsSettingsVisible => _currentView == "settings";
    public bool IsHistoryVisible => _currentView == "history";

    /// <summary>从应用资源读取 stations.json，并恢复每个电台的收藏状态。</summary>
    public async Task InitializeAsync()
    {
        IsCatalogLoading = true;
        ErrorMessage = string.Empty;
        try
        {
            _catalog = await _catalogService.LoadAsync();
            foreach (var station in _catalog) station.IsFavorite = _favoriteIds.Contains(station.Id);
            if (_catalog.Count == 0) ErrorMessage = "电台清单中没有有效电台";
        }
        catch (Exception exception)
        {
            _catalog = Array.Empty<RadioStation>();
            ErrorMessage = $"无法加载电台清单：{exception.Message}";
        }
        finally
        {
            IsCatalogLoading = false;
            UpdateCountryStationCounts();
            OnPropertyChanged(nameof(CatalogSummary));
            RefreshStations();
        }
    }

    /// <summary>按 ISO2 国家代码汇总数量；网站未收录的代码会进入动态“其他”分组。</summary>
    private void UpdateCountryStationCounts()
    {
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var station in _catalog)
        {
            if (string.IsNullOrWhiteSpace(station.CountryCode)) continue;
            counts.TryGetValue(station.CountryCode, out var count);
            counts[station.CountryCode] = count + 1;
        }

        // 目录只在加载完成后重建一次导航；正常 250 项已分类，有未知代码时才追加“其他”。
        Continents = CountryNavigationData.Create(counts.Keys);
        OnPropertyChanged(nameof(Continents));
        OnPropertyChanged(nameof(SectionTitle));
        UpdateCountrySelection();

        foreach (var country in Continents.SelectMany(group => group.Countries))
        {
            country.StationCount = counts.TryGetValue(country.Code, out var count) ? count : 0;
        }
    }

    public void SelectAll()
    {
        _query = string.Empty;
        OnPropertyChanged(nameof(Query));
        OnPropertyChanged(nameof(IsQueryEmpty));
        ActiveNavKey = "all";
        ShowHome();
        RefreshStations();
    }

    public void SelectFavorites()
    {
        _query = string.Empty;
        OnPropertyChanged(nameof(Query));
        OnPropertyChanged(nameof(IsQueryEmpty));
        ActiveNavKey = "favorites";
        ShowHome();
        RefreshStations();
    }

    public void SelectCountry(CountryOption country)
    {
        _query = string.Empty;
        OnPropertyChanged(nameof(Query));
        OnPropertyChanged(nameof(IsQueryEmpty));
        ActiveNavKey = country.NavKey;
        ShowHome();
        RefreshStations();
    }

    /// <summary>
    /// 选台即播放：更新当前卡片、记录历史，然后由播放服务替换旧媒体源。
    /// </summary>
    public void SelectStation(RadioStation station)
    {
        ErrorMessage = string.Empty;
        if (CurrentStation is not null) CurrentStation.IsCurrent = false;
        CurrentStation = station;
        station.IsCurrent = true;
        _playbackStatus = "正在连接直播流…";
        OnPropertyChanged(nameof(PlayerSubtitle));
        RecordListen(station);
        _playback.Play(station);
        _ = UpdateStageTintAsync(station);
    }

    /// <summary>
    /// 异步采样当前电台封面主色。切台很快时，旧请求的结果会被序号丢弃，
    /// 避免慢网络下的过期封面颜色覆盖新电台。
    /// </summary>
    private async Task UpdateStageTintAsync(RadioStation station)
    {
        var requestId = Interlocked.Increment(ref _artTintRequestId);
        var color = await _artworkColors.GetDominantColorAsync(station.ArtworkUrl);

        void Apply()
        {
            if (requestId != _artTintRequestId) return;
            _artworkTint = color;
            UpdateStageTint();
        }

        if (_dispatcher is null || _dispatcher.HasThreadAccess) Apply();
        else _dispatcher.TryEnqueue(Apply);
    }

    /// <summary>把当前主色写入固定画刷；没有封面主色时用主题强调色。</summary>
    private void UpdateStageTint()
    {
        StageTintBrush.Color = _artworkTint is { } color
            ? Color.FromArgb(51, color.R, color.G, color.B)
            : ColorUtility.FromHex(EffectiveAccentHex, IsLightTheme ? (byte)20 : (byte)28);
    }

    public void TogglePlay()
    {
        if (CurrentStation is null) return;
        ErrorMessage = string.Empty;
        _playback.TogglePlay();
    }

    /// <summary>切换收藏并持久化；若正在查看收藏页，移除后立即刷新列表。</summary>
    public void ToggleFavorite(RadioStation station)
    {
        if (!_favoriteIds.Add(station.Id)) _favoriteIds.Remove(station.Id);
        station.IsFavorite = _favoriteIds.Contains(station.Id);
        _state.SaveFavorites(_favoriteIds);
        OnPropertyChanged(nameof(FavoriteCount));
        OnPropertyChanged(nameof(FavoriteCountText));
        OnPropertyChanged(nameof(HasFavorites));
        if (IsFavoritesSelected) RefreshStations();
    }

    public void ToggleTheme()
    {
        IsLightTheme = !IsLightTheme;
        _state.SetString("net-redio-theme", IsLightTheme ? "light" : "dark");
        ThemeService.ApplyAccent(EffectiveAccentHex, IsLightTheme);
        UpdateAccentSelections();
        UpdateStageTint();
        ThemeOrAccentChanged?.Invoke();
    }

    public void ToggleSidebar() => IsSidebarOpen = !IsSidebarOpen;

    public void ShowHome() => SetView("home");
    public void ShowSettings() => SetView("settings");
    public void ShowHistory() => SetView("history");

    public void SetAccent(ColorOption option) => SetAccent(option.Hex);

    /// <summary>保存强调色及最近使用的五种颜色，并实时更新界面画刷。</summary>
    public void SetAccent(string hex)
    {
        if (!ColorUtility.IsValidHex(hex)) return;
        _customAccentHex = hex.ToLowerInvariant();
        _state.SetString("net-redio-theme-accent", _customAccentHex);
        var recent = new[] { _customAccentHex }
            .Concat(RecentAccents.Select(option => option.Hex))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(5)
            .ToList();
        RecentAccents.Clear();
        foreach (var color in recent) RecentAccents.Add(CreateColorOption(color));
        _state.SetString("net-redio-theme-accent-recent", JsonSerializer.Serialize(recent));
        OnPropertyChanged(nameof(RecentAccents));
        OnPropertyChanged(nameof(HasRecentAccents));
        OnPropertyChanged(nameof(EffectiveAccentHex));
        UpdateAccentSelections();
        ThemeService.ApplyAccent(_customAccentHex, IsLightTheme);
        UpdateStageTint();
        ThemeOrAccentChanged?.Invoke();
    }

    public void SelectVinylColor(VinylColorOption option)
    {
        VinylColorId = option.Id;
        _state.SetString("net-redio-vinyl-base-color", option.Id);
        UpdateVinylSelections();
        VinylAppearanceChanged?.Invoke();
    }

    public void SelectCover(CoverOption option)
    {
        if (!CoverOptions.Contains(option)) return;
        CoverId = option.Id;
        _state.SetString("net-redio-cover-id", option.Id);
        UpdateCoverSelections();
    }

    public void SelectSpinSpeed(SpinSpeedOption option)
    {
        VinylSpinSpeed = option.Id;
        _state.SetString("net-redio-vinyl-spin-speed", option.Id);
        UpdateSpeedSelections();
        VinylAppearanceChanged?.Invoke();
    }

    /// <summary>从历史记录找回目录中的同一电台；清单已删除该电台时给出提示。</summary>
    public void PlayHistory(ListenHistoryItem item)
    {
        ShowHome();
        var station = _catalog.FirstOrDefault(candidate => candidate.Id == item.Id);
        if (station is null)
        {
            ErrorMessage = "该电台已不在当前清单中";
            return;
        }

        SelectStation(station);
    }

    public void RemoveHistory(ListenHistoryItem item)
    {
        History.Remove(item);
        SaveHistory();
    }

    public void ClearHistory()
    {
        History.Clear();
        SaveHistory();
    }

    private void SetView(string view)
    {
        if (!SetProperty(ref _currentView, view)) return;
        OnPropertyChanged(nameof(IsHomeVisible));
        OnPropertyChanged(nameof(IsSettingsVisible));
        OnPropertyChanged(nameof(IsHistoryVisible));
    }

    /// <summary>
    /// 按“全部 / 收藏 / 国家”确定数据源，再叠加搜索词并按热度排序。
    /// </summary>
    private void RefreshStations()
    {
        IEnumerable<RadioStation> query = _catalog;
        if (IsFavoritesSelected)
        {
            query = query.Where(station => _favoriteIds.Contains(station.Id));
        }
        else if (ActiveNavKey.StartsWith("country:", StringComparison.Ordinal))
        {
            var code = ActiveNavKey["country:".Length..];
            query = query.Where(station => station.CountryCode.Equals(code, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(Query)) query = query.Where(station => station.Matches(Query));

        // 收藏列表完整展示；所有电台、国家与搜索结果限制 200 条，与参考项目行为一致。
        var ordered = query.OrderByDescending(station => station.Popularity);
        var rows = IsFavoritesSelected
            ? ordered.ToList()
            : ordered.Take(StationLimit).ToList();

        Stations.Clear();
        for (var index = 0; index < rows.Count; index++)
        {
            rows[index].DisplayIndex = index + 1;
            Stations.Add(rows[index]);
        }

        OnPropertyChanged(nameof(StationCountSummary));
        OnPropertyChanged(nameof(EmptyHint));
        OnPropertyChanged(nameof(HasVisibleStations));
    }

    public bool HasVisibleStations => Stations.Count > 0;

    /// <summary>同一电台的历史记录去重，最新收听置顶，最多保留 80 条。</summary>
    private void RecordListen(RadioStation station)
    {
        var existing = History.FirstOrDefault(item => item.Id == station.Id);
        if (existing is not null) History.Remove(existing);
        History.Insert(0, new ListenHistoryItem
        {
            Id = station.Id,
            Name = station.Name,
            Country = station.Country,
            Timestamp = DateTimeOffset.Now.ToUnixTimeMilliseconds()
        });
        while (History.Count > 80) History.RemoveAt(History.Count - 1);
        SaveHistory();
    }

    private void SaveHistory()
    {
        _state.SaveHistory(History);
        OnPropertyChanged(nameof(HasHistory));
        OnPropertyChanged(nameof(IsHistoryEmpty));
    }

    private void UpdateCountrySelection()
    {
        foreach (var country in Continents.SelectMany(group => group.Countries))
        {
            country.IsSelected = country.NavKey == ActiveNavKey;
        }
    }

    private void UpdateAccentSelections()
    {
        foreach (var option in AccentPalette.Concat(RecentAccents))
        {
            option.IsSelected = option.Hex.Equals(EffectiveAccentHex, StringComparison.OrdinalIgnoreCase);
        }
    }

    private void UpdateVinylSelections()
    {
        foreach (var option in VinylColors) option.IsSelected = option.Id == VinylColorId;
    }

    private void UpdateCoverSelections()
    {
        foreach (var option in CoverOptions) option.IsSelected = option.Id == CoverId;
    }

    private void UpdateSpeedSelections()
    {
        foreach (var option in SpeedOptions) option.IsSelected = option.Id == VinylSpinSpeed;
    }

    private void LoadRecentAccents()
    {
        var colors = new List<string>();
        try
        {
            colors = JsonSerializer.Deserialize<List<string>>(_state.GetString("net-redio-theme-accent-recent", "[]")) ?? new List<string>();
        }
        catch (JsonException)
        {
            // Ignore malformed legacy settings.
        }

        if (colors.Count == 0 && !string.IsNullOrWhiteSpace(_customAccentHex)) colors.Add(_customAccentHex);
        foreach (var color in colors.Where(ColorUtility.IsValidHex).Distinct(StringComparer.OrdinalIgnoreCase).Take(5))
        {
            RecentAccents.Add(CreateColorOption(color));
        }
    }

    private static ColorOption CreateColorOption(string hex) => new() { Hex = hex, Brush = Brush(hex) };
    private static SolidColorBrush Brush(string hex) => new(ColorUtility.FromHex(hex));

    private void OnPlayingChanged(bool playing) => IsPlaying = playing;

    private void OnPlaybackStatusChanged(string status)
    {
        _playbackStatus = status;
        OnPropertyChanged(nameof(PlayerSubtitle));
    }

    /// <summary>媒体失败状态同步到首页 InfoBar 和底部播放栏。</summary>
    private void OnPlaybackFailed(string error)
    {
        IsPlaying = false;
        ErrorMessage = error;
    }

    public void Dispose()
    {
        _playback.PlayingChanged -= OnPlayingChanged;
        _playback.StatusChanged -= OnPlaybackStatusChanged;
        _playback.PlaybackFailed -= OnPlaybackFailed;
        _playback.Dispose();
    }

    private static readonly string[] PaletteHexes =
    {
        "#e11d48", "#f43f5e", "#ec4899", "#d946ef", "#a855f7", "#7c3aed", "#6366f1", "#3b82f6", "#0ea5e9",
        "#06b6d4", "#14b8a6", "#10b981", "#22c55e", "#84cc16", "#eab308", "#f97316", "#fb923c", "#f87171",
        "#f472b6", "#c026d3", "#7e22ce", "#4f46e5", "#2563eb", "#0284c7", "#0e7490", "#0f766e", "#15803d",
        "#94a3b8", "#64748b", "#475569", "#3d8bfd", "#1e40af", "#1d4ed8", "#172554", "#312e81", "#4c1d95"
    };
}
