using System;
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

    // VinylStage 固定为 138×138，唱片中心就是环绕拖动的圆心。
    private const double VinylCenterX = 69;
    private const double VinylCenterY = 69;
    // 底座中心 (-8,-14) 距唱片中心约 113px，减去 69px 半径后，外沿间距约 44px≈1.17cm。
    // 臂杆支点随底座外移到 (-8,-6)，角度范围同步校正，保证针尖仍落在黑色盘面内。
    private const double TonearmPivotX = -8;
    private const double TonearmPivotY = -6;
    private const double TonearmMinAngle = -38;
    private const double TonearmMaxAngle = -8;
    private double _tonearmAngle = -22;
    // 抬起态角度（未播放）：针尖离开盘面，位于唱片外。
    private const double TonearmRestAngle = 28;
    private bool _isDraggingTonearm;

    // 唱臂角度用计时器平滑逼近目标值，不使用 Storyboard：
    // Storyboard 默认 HoldEnd 会持续霸占 Angle，导致拖动时的直接赋值被覆盖。
    private readonly DispatcherTimer _tonearmTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private double _tonearmTargetAngle = -22;
    private double _tonearmOrbitStartAngle;
    private double _tonearmOrbitPointerStartAngle;

    public MainPage()
    {
        ViewModel = new MainViewModel();
        InitializeComponent();
        DataContext = ViewModel;
        // 恢复底座上次的环绕角度，底座本身是整个唱臂的环绕拖动手柄。
        TonearmOrbitRotation.Angle = NormalizeAngle(ViewModel.TonearmOrbitAngle);
        BuildSpectrum();
        // 主题、黑胶外观和播放状态都由 ViewModel 统一驱动，这里只负责视觉呈现。
        ViewModel.ThemeOrAccentChanged += ApplyTheme;
        ViewModel.VinylAppearanceChanged += () => UpdateVinylAnimation(reset: true);
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        _spectrumTimer.Tick += OnSpectrumTick;
        _tonearmTimer.Tick += OnTonearmTick;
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

    /// <summary>播放时把唱臂落到用户设定的位置，暂停或切台时抬起（计时器平滑逼近）。</summary>
    private void AnimateTonearm(bool playing)
    {
        if (_isDraggingTonearm) return;
        _tonearmTargetAngle = playing ? _tonearmAngle : TonearmRestAngle;
        _tonearmTimer.Start();
    }

    /// <summary>每帧把唱臂角度向目标值逼近一段，到位后停止计时器。</summary>
    private void OnTonearmTick(object? sender, object e)
    {
        var current = TonearmRotation.Angle;
        var delta = _tonearmTargetAngle - current;
        if (Math.Abs(delta) < 0.3)
        {
            TonearmRotation.Angle = _tonearmTargetAngle;
            _tonearmTimer.Stop();
            return;
        }
        //  ease-out：越接近目标越慢。
        TonearmRotation.Angle = current + delta * 0.18;
    }

    // ---------- 臂杆拖动：只调整落针角度，不改变底座环绕位置 ----------

    private void TonearmArm_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _isDraggingTonearm = true;
        _tonearmTimer.Stop();
        TonearmArm.CapturePointer(e.Pointer);
        UpdateTonearmAngleFromPointer(e);
        e.Handled = true;
    }

    private void TonearmArm_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDraggingTonearm) return;
        UpdateTonearmAngleFromPointer(e);
        e.Handled = true;
    }

    private void TonearmArm_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDraggingTonearm) return;
        _isDraggingTonearm = false;
        TonearmArm.ReleasePointerCapture(e.Pointer);
        e.Handled = true;
    }

    private void TonearmArm_PointerCanceled(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDraggingTonearm) return;
        _isDraggingTonearm = false;
        e.Handled = true;
    }

    // ---------- 底座拖动：整个唱臂绕唱片中心进行 360° 环绕 ----------

    private void TonearmBase_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _isDraggingTonearm = true;
        _tonearmTimer.Stop();
        TonearmBase.CapturePointer(e.Pointer);
        // 记录抓取底座时的指针方位和环绕角度，之后只应用增量，避免按下时跳转。
        _tonearmOrbitPointerStartAngle = GetPointerAngle(e);
        _tonearmOrbitStartAngle = TonearmOrbitRotation.Angle;
        e.Handled = true;
    }

    private void TonearmBase_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDraggingTonearm) return;
        UpdateTonearmOrbitFromPointer(e);
        e.Handled = true;
    }

    private void TonearmBase_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDraggingTonearm) return;
        _isDraggingTonearm = false;
        TonearmBase.ReleasePointerCapture(e.Pointer);
        SaveTonearmOrbitAngle();
        AnimateTonearm(ViewModel.IsPlaying && ViewModel.HasCurrentStation);
        e.Handled = true;
    }

    private void TonearmBase_PointerCanceled(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDraggingTonearm) return;
        _isDraggingTonearm = false;
        SaveTonearmOrbitAngle();
        e.Handled = true;
    }

    /// <summary>在环绕层局部坐标中计算臂杆角度，使底座转到任意方向后仍能正常调整落点。</summary>
    private void UpdateTonearmAngleFromPointer(PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(TonearmOrbitSurface).Position;
        var angle = Math.Atan2(TonearmPivotX - point.X, point.Y - TonearmPivotY) * 180.0 / Math.PI;
        _tonearmAngle = Math.Clamp(angle, TonearmMinAngle, TonearmMaxAngle);
        TonearmRotation.Angle = _tonearmAngle;
    }

    /// <summary>获取指针相对唱片中心的方位角，屏幕坐标下顺时针为正。</summary>
    private double GetPointerAngle(PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(VinylStage).Position;
        return Math.Atan2(point.Y - VinylCenterY, point.X - VinylCenterX) * 180.0 / Math.PI;
    }

    /// <summary>将指针跨过的角度累加到唱臂上，并归一化到 [0,360)。</summary>
    private void UpdateTonearmOrbitFromPointer(PointerRoutedEventArgs e)
    {
        var delta = NormalizeSignedAngle(GetPointerAngle(e) - _tonearmOrbitPointerStartAngle);
        TonearmOrbitRotation.Angle = NormalizeAngle(_tonearmOrbitStartAngle + delta);
    }

    private static double NormalizeAngle(double angle) => (angle % 360 + 360) % 360;

    /// <summary>把跨越 ±180° 的差值转换为最短路径，避免经过唱片正左方时跳动。</summary>
    private static double NormalizeSignedAngle(double angle)
    {
        var normalized = NormalizeAngle(angle);
        return normalized > 180 ? normalized - 360 : normalized;
    }

    /// <summary>环绕角度只在拖动结束后持久化，不在每一帧写本地设置。</summary>
    private void SaveTonearmOrbitAngle()
    {
        ViewModel.TonearmOrbitAngle = TonearmOrbitRotation.Angle;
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
        panel.ItemHeight = 88;
    }

    /// <summary>对应参考项目 .card:hover：背景、描边在 150ms 内过渡，卡片向上移动 2px。</summary>
    private void StationCard_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Grid card) SetStationCardHovered(card, true);
    }

    private void StationCard_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Grid card) SetStationCardHovered(card, false);
    }

    private static void SetStationCardHovered(Grid card, bool hovered)
    {
        if (card.FindName("CardHoverLayer") is Border background)
        {
            AnimateCardValue(background, "Opacity", hovered ? 1 : 0, 150);
        }

        if (card.FindName("CardHoverBorder") is Border border)
        {
            AnimateCardValue(border, "Opacity", hovered ? 1 : 0, 150);
        }

        if (card.RenderTransform is TranslateTransform translate)
        {
            AnimateCardValue(translate, "Y", hovered ? -2 : 0, 150);
        }
    }

    /// <summary>收藏按钮保留参考样式的 120ms 悬停放大和背景反馈。</summary>
    private void Favorite_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Button button) SetFavoriteHovered(button, true);
    }

    private void Favorite_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (sender is Button button) SetFavoriteHovered(button, false);
    }

    private static void SetFavoriteHovered(Button button, bool hovered)
    {
        if (button.Content is Grid content && content.FindName("FavoriteHoverLayer") is Border hoverLayer)
        {
            AnimateCardValue(hoverLayer, "Opacity", hovered ? 1 : 0, 120);
        }

        if (button.RenderTransform is ScaleTransform scale)
        {
            AnimateCardValue(scale, "ScaleX", hovered ? 1.06 : 1, 120);
            AnimateCardValue(scale, "ScaleY", hovered ? 1.06 : 1, 120);
        }
    }

    /// <summary>为模板内的画刷透明度和变换创建短动画，避免悬停状态突变。</summary>
    private static void AnimateCardValue(DependencyObject target, string propertyPath, double to, int milliseconds)
    {
        var animation = new DoubleAnimation
        {
            To = to,
            Duration = TimeSpan.FromMilliseconds(milliseconds),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, propertyPath);
        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        storyboard.Begin();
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

    private void Cover_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: CoverOption cover }) ViewModel.SelectCover(cover);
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
        _tonearmTimer.Stop();
        _vinylStoryboard?.Stop();
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ViewModel.Dispose();
    }
}
