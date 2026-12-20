using System.Text.Json;
using Windows.Storage;
using WinUi_NetRadio.Models;

namespace WinUi_NetRadio.Services;

/// <summary>读取并规范化参考项目的电台清单，兼容数组、stations 和 channels 三种根结构。</summary>
public sealed class StationCatalogService
{
    /// <summary>从 MSIX 应用资源加载 JSON，而不是依赖开发机器的绝对路径。</summary>
    public async Task<IReadOnlyList<RadioStation>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var file = await StorageFile.GetFileFromApplicationUriAsync(
            new Uri("ms-appx:///Assets/Data/stations.json"));
        await using var stream = await file.OpenStreamForReadAsync();
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

        var root = document.RootElement;
        var rows = root.ValueKind switch
        {
            JsonValueKind.Array => root,
            JsonValueKind.Object when root.TryGetProperty("stations", out var stations) => stations,
            JsonValueKind.Object when root.TryGetProperty("channels", out var channels) => channels,
            _ => default
        };

        if (rows.ValueKind != JsonValueKind.Array)
        {
            return Array.Empty<RadioStation>();
        }

        // 无有效 HTTP(S) 播放地址的记录会被忽略，其余字段统一转换为 RadioStation。
        var result = new List<RadioStation>(rows.GetArrayLength());
        foreach (var row in rows.EnumerateArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var station = Normalize(row);
            if (station is not null) result.Add(station);
        }

        return result;
    }

    // 将 SomaFM、Radio Browser 等不同来源的字段整理成同一模型。
    private static RadioStation? Normalize(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object) return null;

        var streamUrl = FirstString(row, "url_resolved", "url").Trim();
        if (!Uri.TryCreate(streamUrl, UriKind.Absolute, out var streamUri) ||
            (streamUri.Scheme != Uri.UriSchemeHttp && streamUri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        var apiId = FirstString(row, "id").Trim();
        var title = FirstString(row, "title").Trim();
        var legacyName = FirstString(row, "name").Trim();
        var name = legacyName;
        if (string.IsNullOrWhiteSpace(name))
        {
            name = !string.IsNullOrWhiteSpace(title)
                ? string.IsNullOrWhiteSpace(apiId) ? title : $"SomaFM · {title}"
                : "未命名电台";
        }

        // 收藏和历史共用稳定 ID：优先 UUID，其次 SomaFM ID，最后使用流地址。
        var id = FirstString(row, "stationuuid", "stationUuid").Trim();
        if (string.IsNullOrWhiteSpace(id) && !string.IsNullOrWhiteSpace(apiId)) id = $"somafm-{apiId}";
        if (string.IsNullOrWhiteSpace(id)) id = $"u:{streamUrl[..Math.Min(120, streamUrl.Length)]}";

        var genre = FirstString(row, "genre").Trim();
        var tags = FirstString(row, "tags").Trim();
        if (string.IsNullOrWhiteSpace(tags)) tags = genre.Replace('|', ' ').Trim();

        var listeners = FirstInt(row, "listeners");
        var popularity = FirstDouble(row, "popularity");
        if (popularity <= 0) popularity = listeners;

        // 清单的 hls 标记和 .m3u8 结尾（可带查询串）任一成立即按 HLS 显示连接状态。
        var isHls = FirstBool(row, "hls") || IsHlsUrl(streamUrl);

        return new RadioStation
        {
            Id = id,
            ApiId = apiId,
            Title = title,
            Name = name,
            StreamUrl = streamUrl,
            Country = FirstString(row, "country").Trim(),
            CountryCode = FirstString(row, "countrycode", "country_code", "iso_3166_1_alpha_2").Trim().ToLowerInvariant(),
            Description = FirstString(row, "description").Trim(),
            Genre = genre,
            Tags = tags,
            Dj = FirstString(row, "dj").Trim(),
            LastPlaying = FirstString(row, "lastPlaying").Trim(),
            ArtworkUrl = FirstString(row, "largeimage", "image", "favicon").Trim(),
            Codec = FirstString(row, "codec").Trim(),
            Bitrate = FirstInt(row, "bitrate"),
            Listeners = listeners,
            Popularity = popularity,
            IsHls = isHls
        };
    }

    /// <summary>与参考项目一致，仅把 .m3u8 后紧跟 ? 或结尾的地址视为 HLS。</summary>
    private static bool IsHlsUrl(string url)
    {
        var index = url.IndexOf(".m3u8", StringComparison.OrdinalIgnoreCase);
        if (index < 0) return false;
        var after = index + ".m3u8".Length;
        return after == url.Length || url[after] == '?';
    }

    private static string FirstString(JsonElement row, params string[] names)
    {
        foreach (var name in names)
        {
            if (!row.TryGetProperty(name, out var value) || value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            {
                continue;
            }

            return value.ValueKind switch
            {
                JsonValueKind.String => value.GetString() ?? string.Empty,
                JsonValueKind.Number => value.GetRawText(),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => string.Empty
            };
        }

        return string.Empty;
    }

    private static int FirstInt(JsonElement row, string name)
    {
        if (!row.TryGetProperty(name, out var value)) return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)) return number;
        return int.TryParse(FirstString(row, name), out number) ? number : 0;
    }

    private static double FirstDouble(JsonElement row, string name)
    {
        if (!row.TryGetProperty(name, out var value)) return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDouble(out var number)) return number;
        return double.TryParse(FirstString(row, name), out number) ? number : 0;
    }

    private static bool FirstBool(JsonElement row, string name)
    {
        if (!row.TryGetProperty(name, out var value)) return false;
        return value.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.Number => value.TryGetInt32(out var number) && number == 1,
            JsonValueKind.String => bool.TryParse(value.GetString(), out var result) && result || value.GetString() == "1",
            _ => false
        };
    }
}
