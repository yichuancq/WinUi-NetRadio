using System.Globalization;
using Windows.UI;

namespace WinUi_NetRadio.Helpers;

/// <summary>处理设置页色板使用的 #RRGGBB 颜色。</summary>
public static class ColorUtility
{
    // alpha 用于生成强调色的浅背景和描边版本。
    public static Color FromHex(string hex, byte alpha = 255)
    {
        var value = hex.Trim().TrimStart('#');
        if (value.Length != 6)
        {
            return Color.FromArgb(alpha, 61, 139, 253);
        }

        // 本地设置可能被手工改坏，解析失败时回退默认色而不是抛出异常。
        if (!byte.TryParse(value[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var r) ||
            !byte.TryParse(value.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var g) ||
            !byte.TryParse(value.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
        {
            return Color.FromArgb(alpha, 61, 139, 253);
        }

        return Color.FromArgb(alpha, r, g, b);
    }

    public static bool IsValidHex(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var hex = value.Trim();
        return hex.Length == 7 && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit);
    }
}
