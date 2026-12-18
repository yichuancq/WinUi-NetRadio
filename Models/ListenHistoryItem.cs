using System.Text.Json.Serialization;

namespace WinUi_NetRadio.Models;

/// <summary>本地收听历史；JsonPropertyName 与参考项目的存储格式保持一致。</summary>
public sealed class ListenHistoryItem
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("country")]
    public string Country { get; set; } = string.Empty;

    [JsonPropertyName("at")]
    public long Timestamp { get; set; }

    [JsonIgnore]
    // Unix 毫秒时间戳转成本地时间，直接用于历史列表显示。
    public string DisplayTime
    {
        get
        {
            try
            {
                return DateTimeOffset.FromUnixTimeMilliseconds(Timestamp)
                    .ToLocalTime()
                    .ToString("M月d日 HH:mm");
            }
            catch (ArgumentOutOfRangeException)
            {
                return string.Empty;
            }
        }
    }
}
