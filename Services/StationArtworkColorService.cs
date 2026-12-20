using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Windows.UI;

namespace WinUi_NetRadio.Services;

/// <summary>
/// 从电台封面图采样主色，用于主舞台背景轻染。行为对齐参考项目的
/// useStationArtAccent：忽略过暗/过亮像素，采样失败时返回 null，结果按 URL 缓存。
/// </summary>
public sealed class StationArtworkColorService
{
    private const int SampleSize = 56;
    private const int MaxImageBytes = 4 * 1024 * 1024;

    private static readonly HttpClient HttpClient = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    private readonly ConcurrentDictionary<string, Task<Color?>> _cache =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>返回封面主色；无封面、下载失败或解码失败时返回 null。</summary>
    public Task<Color?> GetDominantColorAsync(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return Task.FromResult<Color?>(null);
        return _cache.GetOrAdd(url.Trim(), LoadAsync);
    }

    private static async Task<Color?> LoadAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        try
        {
            using var response = await HttpClient.GetAsync(
                uri, HttpCompletionOption.ResponseHeadersRead);
            if (!response.IsSuccessStatusCode) return null;

            if (response.Content.Headers.ContentLength is > MaxImageBytes) return null;

            await using var source = await response.Content.ReadAsStreamAsync();
            using var buffer = new MemoryStream();
            var chunk = new byte[16 * 1024];
            var total = 0;
            while (total < MaxImageBytes)
            {
                var read = await source.ReadAsync(chunk.AsMemory(0, Math.Min(chunk.Length, MaxImageBytes - total)));
                if (read == 0) break;
                await buffer.WriteAsync(chunk.AsMemory(0, read));
                total += read;
            }

            if (total == 0) return null;
            return await ExtractDominantColorAsync(buffer.ToArray());
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException
            or IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            // 封面只影响视觉，任何网络或解码问题都安全回退到主题色。
            return null;
        }
    }

    private static async Task<Color?> ExtractDominantColorAsync(byte[] bytes)
    {
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(bytes.AsBuffer());
            stream.Seek(0);

            var decoder = await BitmapDecoder.CreateAsync(stream);
            var pixels = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                new BitmapTransform(),
                ExifOrientationMode.IgnoreExifOrientation,
                ColorManagementMode.DoNotColorManage);
            var data = pixels.DetachPixelData();
            var width = (int)decoder.PixelWidth;
            var height = (int)decoder.PixelHeight;

            // 均匀采样到 56x56，避免大图逐像素遍历。
            var stepX = Math.Max(1, width / SampleSize);
            var stepY = Math.Max(1, height / SampleSize);
            var stride = width * 4;

            long red = 0;
            long green = 0;
            long blue = 0;
            var count = 0;
            for (var y = 0; y < height; y += stepY)
            {
                for (var x = 0; x < width; x += stepX)
                {
                    var index = y * stride + x * 4;
                    if (index + 3 >= data.Length || data[index + 3] < 20) continue;
                    var r = data[index];
                    var g = data[index + 1];
                    var b = data[index + 2];
                    var luminance = (0.299 * r + 0.587 * g + 0.114 * b) / 255d;
                    if (luminance is < 0.1 or > 0.96) continue;
                    red += r;
                    green += g;
                    blue += b;
                    count++;
                }
            }

            // 有效采样过少时退化为全图平均，逻辑与参考项目一致。
            if (count < 8)
            {
                red = green = blue = 0;
                count = 0;
                for (var y = 0; y < height; y += stepY)
                {
                    for (var x = 0; x < width; x += stepX)
                    {
                        var index = y * stride + x * 4;
                        if (index + 3 >= data.Length || data[index + 3] < 20) continue;
                        red += data[index];
                        green += data[index + 1];
                        blue += data[index + 2];
                        count++;
                    }
                }
            }

            return count == 0
                ? null
                : Color.FromArgb(255, (byte)(red / count), (byte)(green / count), (byte)(blue / count));
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException
            or UnauthorizedAccessException or IOException or COMException)
        {
            return null;
        }
    }
}
