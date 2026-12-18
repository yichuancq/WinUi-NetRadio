using System.Text.Json;
using Windows.Storage;
using WinUi_NetRadio.Models;

namespace WinUi_NetRadio.Services;

/// <summary>
/// 使用 ApplicationData.LocalSettings 保存少量应用状态；无打包身份时退化为当前进程内存。
/// </summary>
public sealed class LocalStateService
{
    private readonly Dictionary<string, object> _memoryFallback = new();

    public string GetString(string key, string fallback = "")
    {
        try
        {
            if (ApplicationData.Current.LocalSettings.Values.TryGetValue(key, out var value) && value is not null)
            {
                return value.ToString() ?? fallback;
            }
        }
        catch
        {
            // Unpackaged processes can still use the in-memory fallback.
        }

        return _memoryFallback.TryGetValue(key, out var fallbackValue) ? fallbackValue.ToString() ?? fallback : fallback;
    }

    public void SetString(string key, string value)
    {
        _memoryFallback[key] = value;
        try
        {
            ApplicationData.Current.LocalSettings.Values[key] = value;
        }
        catch
        {
            // Settings remain valid for the current session.
        }
    }

    public bool GetBool(string key, bool fallback)
    {
        var value = GetString(key, string.Empty);
        if (bool.TryParse(value, out var parsed)) return parsed;
        if (value is "1" or "yes") return true;
        if (value is "0" or "no") return false;
        return fallback;
    }

    public void SetBool(string key, bool value) => SetString(key, value ? "1" : "0");

    /// <summary>收藏只保存稳定电台 ID，完整信息仍从内置目录读取。</summary>
    public HashSet<string> LoadFavorites()
    {
        try
        {
            var json = GetString("net-redio-favorite-station-ids-v1", "[]");
            var ids = JsonSerializer.Deserialize<string[]>(json) ?? Array.Empty<string>();
            return ids.Where(static id => !string.IsNullOrWhiteSpace(id)).ToHashSet(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }
    }

    public void SaveFavorites(IEnumerable<string> ids)
    {
        SetString("net-redio-favorite-station-ids-v1", JsonSerializer.Serialize(ids));
    }

    /// <summary>历史结构沿用参考项目的 id、name、country、at 字段，最多读取 80 条。</summary>
    public IReadOnlyList<ListenHistoryItem> LoadHistory()
    {
        try
        {
            var json = GetString("net-redio-listen-history-v1", "[]");
            return (JsonSerializer.Deserialize<List<ListenHistoryItem>>(json) ?? new List<ListenHistoryItem>())
                .Where(static item => !string.IsNullOrWhiteSpace(item.Id) && !string.IsNullOrWhiteSpace(item.Name))
                .Take(80)
                .ToList();
        }
        catch (JsonException)
        {
            return Array.Empty<ListenHistoryItem>();
        }
    }

    public void SaveHistory(IEnumerable<ListenHistoryItem> history)
    {
        SetString("net-redio-listen-history-v1", JsonSerializer.Serialize(history));
    }
}
