using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using WinUi_NetRadio.Helpers;

namespace WinUi_NetRadio.Services;

/// <summary>把用户选择的十六进制强调色应用到应用级共享画刷。</summary>
public static class ThemeService
{
    // 同一颜色派生普通、浅背景、选中描边和舞台染色四种画刷。
    public static void ApplyAccent(string hex, bool isLight)
    {
        SetColor("AccentBrush", ColorUtility.FromHex(hex));
        // Slider 的悬停与按下状态使用同一色相的不同透明度，保留清晰的交互反馈。
        SetColor("AccentSecondaryBrush", ColorUtility.FromHex(hex, 230));
        SetColor("AccentTertiaryBrush", ColorUtility.FromHex(hex, 204));
        SetColor("AccentSoftBrush", ColorUtility.FromHex(hex, isLight ? (byte)36 : (byte)40));
        SetColor("AccentBorderBrush", ColorUtility.FromHex(hex, isLight ? (byte)115 : (byte)90));
        SetColor("StageAccentBrush", ColorUtility.FromHex(hex, isLight ? (byte)20 : (byte)28));
    }

    private static void SetColor(string key, Windows.UI.Color color)
    {
        if (Application.Current.Resources.TryGetValue(key, out var value) && value is SolidColorBrush brush)
        {
            brush.Color = color;
        }
        else
        {
            Application.Current.Resources[key] = new SolidColorBrush(color);
        }
    }
}
