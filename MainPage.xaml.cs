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

    // 唱臂旋转中心相对 VinylStage 的局部坐标（唱臂杆 Margin + RenderTransformOrigin）。
    private const double TonearmPivotX = 16;
    private const double TonearmPivotY = 20;
    // 安全角度区间：RotateTransform 正值顺时针，杆初始朝下，针尖=(16-81.5sinθ, 20+81.5cosθ)。
    // θ∈[-25°,5°] 时针尖到唱片中心(69,69)距离约 31~68px，均在封面(28)与外沿(69)之间的黑色盘面内。
    private const double TonearmMinAngle = -25;
    private const double TonearmMaxAngle = 5;
    // 抬起态角度（未播放）：针尖离开盘面，位于唱片外。
    private const double TonearmRestAngle = 28;
    // 默认落点取区间中部，左右都有充足拖动空间（避免贴近边界导致单向拖不动）。
    private double _tonearmAngle = -10;
    private bool _isDraggingTonearm;
    // 底座只绕初始位置水平移动：96 DPI 下 1cm≈38px，左右各 19px，总行程约 1cm。
    private const double TonearmBaseMinX = -25;
    private const double TonearmBaseMaxX = 25;
    //private const double TonearmBaseMinX = -19;
    //private const double TonearmBaseMaxX = 19;

    // 唱臂角度用计时器平滑逼近目标值，不使用 Storyboard：
    // Storyboard 默认 HoldEnd 会持续霸占 Angle，导致拖动时的直接赋值被覆盖。
    private readonly DispatcherTimer _tonearmTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private double _tonearmTargetAngle = -10;
    private double _tonearmDragStartX;
    private double _tonearmBaseStartX;

    public MainPage()
    {
        ViewModel = new MainViewModel();
        InitializeComponent();
        DataContext = ViewModel;
        // 恢复水平位置并限制在约 1cm 的行程内；垂直方向始终固定在初始位置。
        TonearmPosition.X = ClampTonearmBaseX(ViewModel.TonearmBaseOffsetX);
        TonearmPosition.Y = 0;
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

    // ---------- 唱臂杆拖动：指针绝对方向，唱臂指向鼠标 ----------

    private void TonearmArm_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _isDraggingTonearm = true;
        _tonearmTimer.Stop();
        TonearmArm.CapturePointer(e.Pointer);
        UpdateTonearmFromPointer(e);
        e.Handled = true;
    }

    private void TonearmArm_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDraggingTonearm) return;
        UpdateTonearmFromPointer(e);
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
        _isDraggingTonearm = false;
        e.Handled = true;
    }

    // ---------- 基座拖动：平移整个组件，臂杆仍围绕移动后的支点旋转 ----------

    private void TonearmBase_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        _isDraggingTonearm = true;
        _tonearmTimer.Stop();
        TonearmBase.CapturePointer(e.Pointer);

        var point = e.GetCurrentPoint(VinylStage).Position;
        _tonearmDragStartX = point.X;
        _tonearmBaseStartX = TonearmPosition.X;
        e.Handled = true;
    }

    private void TonearmBase_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDraggingTonearm) return;
        var point = e.GetCurrentPoint(VinylStage).Position;
        var dx = point.X - _tonearmDragStartX;
        // 只采用水平增量，忽略鼠标上下移动；从抓取时的位置累加可避免按下瞬间跳动。
        TonearmPosition.X = ClampTonearmBaseX(_tonearmBaseStartX + dx);
        e.Handled = true;
    }

    private void TonearmBase_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDraggingTonearm) return;
        _isDraggingTonearm = false;
        TonearmBase.ReleasePointerCapture(e.Pointer);
        SaveTonearmBasePosition();
        AnimateTonearm(ViewModel.IsPlaying && ViewModel.HasCurrentStation);
        e.Handled = true;
    }

    private void TonearmBase_PointerCanceled(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDraggingTonearm) return;
        _isDraggingTonearm = false;
        SaveTonearmBasePosition();
        e.Handled = true;
    }

    private static double ClampTonearmBaseX(double value) => Math.Clamp(value, TonearmBaseMinX, TonearmBaseMaxX);

    /// <summary>位置在拖动结束后写入本地设置，避免每次 PointerMoved 都访问存储。</summary>
    private void SaveTonearmBasePosition()
    {
        ViewModel.TonearmBaseOffsetX = TonearmPosition.X;
    }

    /// <summary>把指针位置换算为唱臂角度，并夹紧到安全区间，保证针尖落在唱片黑色盘面内。</summary>
    private void UpdateTonearmFromPointer(PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(VinylStage).Position;
        // 平移基座后，臂杆的绝对方向计算必须使用新的支点坐标。
        var pivotX = TonearmPivotX + TonearmPosition.X;
        // 唱臂静止时指向正下方，屏幕坐标下顺时针为正；指针在右下方时得到负角度。
        var angle = Math.Atan2(pivotX - point.X, point.Y - TonearmPivotY) * 180.0 / Math.PI;
        _tonearmAngle = Math.Clamp(angle, TonearmMinAngle, TonearmMaxAngle);
        TonearmRotation.Angle = _tonearmAngle;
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
        _tonearmTimer.Stop();
        _vinylStoryboard?.Stop();
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ViewModel.Dispose();
    }
}
