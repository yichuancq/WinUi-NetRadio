using Microsoft.UI.Xaml.Media;

namespace WinUi_NetRadio.Models;

/// <summary>主题色板中的一个颜色，IsSelected 用于显示勾选状态。</summary>
public sealed class ColorOption : ObservableObject
{
    private bool _isSelected;

    public required string Hex { get; init; }
    public required SolidColorBrush Brush { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>黑胶底色选项。</summary>
public sealed class VinylColorOption : ObservableObject
{
    private bool _isSelected;

    public required string Id { get; init; }
    public required string Label { get; init; }
    public required SolidColorBrush Brush { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>主界面唱片中心可切换的封面选项。</summary>
public sealed class CoverOption : ObservableObject
{
    private bool _isSelected;

    public required string Id { get; init; }
    public required string Label { get; init; }
    public required string Description { get; init; }
    public required ImageSource ImageSource { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>黑胶转速选项，DurationSeconds 是完整旋转一圈的秒数。</summary>
public sealed class SpinSpeedOption : ObservableObject
{
    private bool _isSelected;

    public required string Id { get; init; }
    public required string Label { get; init; }
    public required double DurationSeconds { get; init; }

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
