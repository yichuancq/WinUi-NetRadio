using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using WinUi_NetRadio.Models;
using WinUi_NetRadio.Services;
using WinUi_NetRadio.ViewModels;

namespace WinUi_NetRadio;

public sealed partial class MainPage : Page
{
    // 电平条只用于视觉反馈；计时器在暂停时停止，避免无意义的界面刷新。
    private readonly List<Border> _spectrumBars = new();
    private readonly Random _random = new();
    private readonly DispatcherTimer _spectrumTimer = new() { Interval = TimeSpan.FromMilliseconds(110) };
    private Storyboard? _vinylStoryboard;
    private bool _searchFocused;
    private bool _searchHovered;

    public MainPage()
    {
        ViewModel = new MainViewModel();
        InitializeComponent();
        DataContext = ViewModel;
        BuildSpectrum();
        // 主题、黑胶外观和播放状态都由 ViewModel 统一驱动，这里只负责视觉呈现。
        ViewModel.ThemeOrAccentChanged += ApplyTheme;
        ViewModel.VinylAppearanceChanged += () => UpdateVinylAnimation(reset: true);
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        _spectrumTimer.Tick += OnSpectrumTick;
        Loaded += OnLoaded;
    }

    public MainViewModel ViewModel { get; }

    /// <summary>页面首次显示时应用本地外观设置，并异步加载内置电台清单。</summary>
    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyTheme();
        await ViewModel.InitializeAsync();
    }

    /// <summary>将明暗主题应用到当前页面，同时更新自定义强调色。</summary>
    private void ApplyTheme()
    {
        RequestedTheme = ViewModel.IsLightTheme ? ElementTheme.Light : ElementTheme.Dark;
        ThemeService.ApplyAccent(ViewModel.EffectiveAccentHex, ViewModel.IsLightTheme);
        UpdateSearchBorder();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.IsPlaying)) UpdateVinylAnimation();
    }

    /// <summary>
    /// 根据播放状态控制黑胶和电平动画；更换电台或调整转速时重置动画。
    /// </summary>
    private void UpdateVinylAnimation(bool reset = false)
    {
        if (reset)
        {
            _vinylStoryboard?.Stop();
            _vinylStoryboard = null;
            VinylRotation.Angle = 0;
        }

        if (ViewModel.IsPlaying && ViewModel.HasCurrentStation)
        {
            if (_vinylStoryboard is null)
            {
                var animation = new DoubleAnimation
                {
                    From = 0,
                    To = 360,
                    Duration = new Duration(ViewModel.VinylSpinDuration),
                    RepeatBehavior = RepeatBehavior.Forever
                };
                Storyboard.SetTarget(animation, VinylRotation);
                Storyboard.SetTargetProperty(animation, "Angle");
                _vinylStoryboard = new Storyboard();
                _vinylStoryboard.Children.Add(animation);
            }

            _vinylStoryboard.Begin();
            _spectrumTimer.Start();
        }
        else
        {
            _vinylStoryboard?.Pause();
            _spectrumTimer.Stop();
            SetIdleSpectrum();
        }

        AnimateTonearm(ViewModel.IsPlaying && ViewModel.HasCurrentStation);
    }

    /// <summary>播放时落下唱臂，暂停或切台时抬起。</summary>
    private void AnimateTonearm(bool playing)
    {
        var animation = new DoubleAnimation
        {
            To = playing ? -23 : 28,
            Duration = new Duration(TimeSpan.FromMilliseconds(450)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(animation, TonearmRotation);
        Storyboard.SetTargetProperty(animation, "Angle");
        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        storyboard.Begin();
    }

    /// <summary>创建固定数量的电平条，之后每帧只更新高度和透明度。</summary>
    private void BuildSpectrum()
    {
        for (var index = 0; index < 20; index++)
        {
            var bar = new Border
            {
                Width = 4,
                Height = 3,
                Margin = new Thickness(1.5, 0, 1.5, 0),
                CornerRadius = new CornerRadius(2),
                VerticalAlignment = VerticalAlignment.Bottom,
                Opacity = 0.42
            };
            bar.Background = (Brush)Application.Current.Resources["AccentBrush"];
            _spectrumBars.Add(bar);
            SpectrumPanel.Children.Add(bar);
        }
    }

    private void OnSpectrumTick(object? sender, object e)
    {
        for (var index = 0; index < _spectrumBars.Count; index++)
        {
            var envelope = Math.Sin(Math.PI * (index + 1) / (_spectrumBars.Count + 1));
            var height = ViewModel.IsMuted ? 3 : 4 + _random.NextDouble() * 25 * envelope;
            _spectrumBars[index].Height = height;
            _spectrumBars[index].Opacity = ViewModel.IsMuted ? 0.25 : 0.55 + _random.NextDouble() * 0.4;
        }
    }

    private void SetIdleSpectrum()
    {
        foreach (var bar in _spectrumBars)
        {
            bar.Height = 3;
            bar.Opacity = 0.3;
        }
    }

    /// <summary>搜索框悬停/聚焦时提亮边框，与 Vue 的 .search-wrap 交互反馈一致。</summary>
    private void SearchBorder_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        _searchHovered = true;
        UpdateSearchBorder();
    }

    private void SearchBorder_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        _searchHovered = false;
        UpdateSearchBorder();
    }

    private void SearchBox_GotFocus(object sender, RoutedEventArgs e)
    {
        _searchFocused = true;
        UpdateSearchBorder();
    }

    private void SearchBox_LostFocus(object sender, RoutedEventArgs e)
    {
        _searchFocused = false;
        UpdateSearchBorder();
    }

    /// <summary>
    /// 只切换反馈覆盖层的显隐，不直接赋值画刷——颜色交给 XAML 的 ThemeResource，
    /// 这样切换明暗主题时背景与描边会自动更新。
    /// </summary>
    private void UpdateSearchBorder()
    {
        SearchActiveLayer.Visibility = _searchFocused || _searchHovered
            ? Visibility.Visible
            : Visibility.Collapsed;
        SearchHoverLayer.Visibility = _searchHovered && !_searchFocused
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    /// <summary>有输入时显示清除按钮，输入变化即时刷新列表。</summary>
    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        ClearSearchButton.Visibility = string.IsNullOrEmpty(SearchBox.Text)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void ClearSearch_Click(object sender, RoutedEventArgs e)
    {
        SearchBox.Text = string.Empty;
        SearchBox.Focus(FocusState.Programmatic);
    }

    private void AllStations_Click(object sender, RoutedEventArgs e) => ViewModel.SelectAll();
    private void Favorites_Click(object sender, RoutedEventArgs e) => ViewModel.SelectFavorites();
    private void Settings_Click(object sender, RoutedEventArgs e) => ViewModel.ShowSettings();
    private void History_Click(object sender, RoutedEventArgs e) => ViewModel.ShowHistory();
    private void BackHome_Click(object sender, RoutedEventArgs e) => ViewModel.ShowHome();
    private void SidebarToggle_Click(object sender, RoutedEventArgs e) => ViewModel.ToggleSidebar();
    private void Theme_Click(object sender, RoutedEventArgs e) => ViewModel.ToggleTheme();
    private void TogglePlay_Click(object sender, RoutedEventArgs e) => ViewModel.TogglePlay();
    private void Mute_Click(object sender, RoutedEventArgs e) => ViewModel.IsMuted = !ViewModel.IsMuted;
    private void ClearHistory_Click(object sender, RoutedEventArgs e) => ViewModel.ClearHistory();

    private void Country_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: CountryOption country }) ViewModel.SelectCountry(country);
    }

    /// <summary>GridView 直接返回被点击的数据项，对应参考项目的“选台即播放”。</summary>
    private void StationGridView_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not RadioStation station) return;

        ViewModel.SelectStation(station);
        UpdateVinylAnimation(reset: true);
    }

    /// <summary>根据列表实际宽度计算一至三列的卡片尺寸。</summary>
    private void StationGridView_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (sender is not GridView grid || grid.ItemsPanelRoot is not ItemsWrapGrid panel) return;
        var availableWidth = grid.ActualWidth - grid.Padding.Left - grid.Padding.Right;
        if (availableWidth <= 0) return;

        var columns = availableWidth >= 880 ? 3 : availableWidth >= 570 ? 2 : 1;
        panel.MaximumRowsOrColumns = columns;
        panel.ItemWidth = Math.Max(250, availableWidth / columns);
        panel.ItemHeight = 112;
    }

    private void Favorite_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: RadioStation station }) ViewModel.ToggleFavorite(station);
    }

    private void AccentColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ColorOption color }) ViewModel.SetAccent(color);
    }

    private void VinylColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: VinylColorOption color }) ViewModel.SelectVinylColor(color);
    }

    private void SpinSpeed_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: SpinSpeedOption speed }) ViewModel.SelectSpinSpeed(speed);
    }

    private void HistoryPlay_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ListenHistoryItem item }) return;
        ViewModel.PlayHistory(item);
        UpdateVinylAnimation(reset: true);
    }

    private void HistoryDelete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: ListenHistoryItem item }) ViewModel.RemoveHistory(item);
    }

    /// <summary>窗口关闭时释放计时器、动画、媒体源和 MediaPlayer。</summary>
    public void Shutdown()
    {
        _spectrumTimer.Stop();
        _vinylStoryboard?.Stop();
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ViewModel.Dispose();
    }
}
