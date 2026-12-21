using Microsoft.UI.Xaml.Media.Imaging;

namespace WinUi_NetRadio.Models;

/// <summary>规范化后的电台模型，同时包含播放地址、搜索字段和卡片显示状态。</summary>
public sealed class RadioStation : ObservableObject
{
    private bool _isFavorite;
    private bool _isCurrent;
    private bool _artworkImageInitialized;
    private BitmapImage? _artworkImage;

    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string StreamUrl { get; init; }
    public string ApiId { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Country { get; init; } = string.Empty;
    public string CountryCode { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Genre { get; init; } = string.Empty;
    public string Tags { get; init; } = string.Empty;
    public string Dj { get; init; } = string.Empty;
    public string LastPlaying { get; init; } = string.Empty;
    public string ArtworkUrl { get; init; } = string.Empty;

    /// <summary>
    /// 提供 Image/ImageBrush 可直接绑定的强类型图片，避免字符串到 ImageSource 的运行时转换异常。
    /// 图片按需创建；地址为空或无效时返回 null，让界面保留文字占位。
    /// </summary>
    public BitmapImage? ArtworkImage
    {
        get
        {
            if (_artworkImageInitialized) return _artworkImage;
            _artworkImageInitialized = true;

            if (Uri.TryCreate(ArtworkUrl, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                try
                {
                    _artworkImage = new BitmapImage(uri);
                }
                catch (ArgumentException)
                {
                    // Keep the text placeholder when a catalog entry has invalid artwork.
                }
            }

            return _artworkImage;
        }
    }

    public string Codec { get; init; } = string.Empty;
    public int Bitrate { get; init; }
    public int Listeners { get; init; }
    public double Popularity { get; init; }
    public bool IsHls { get; init; }
    public int DisplayIndex { get; set; }

    public bool IsFavorite
    {
        get => _isFavorite;
        set
        {
            if (SetProperty(ref _isFavorite, value))
            {
                OnPropertyChanged(nameof(FavoriteGlyph));
            }
        }
    }

    public bool IsCurrent
    {
        get => _isCurrent;
        set => SetProperty(ref _isCurrent, value);
    }

    public string FavoriteGlyph => IsFavorite ? "\uE735" : "\uE734";
    // 序号在卡片中使用独立的强调色 Run，名称仍保持正常文本颜色。
    public string DisplayIndexText => $"{DisplayIndex}. ";
    public string DisplayName => $"{DisplayIndex}. {Name}";
    public string Monogram => string.IsNullOrWhiteSpace(Name) ? "R" : Name.Trim()[0].ToString().ToUpperInvariant();
    public string GenreLine => Genre.Replace('|', '·').Trim();
    public string ListenerLine => Listeners > 0 ? $"{Listeners:N0} 人收听" : string.Empty;

    // 卡片第二行组合国家、流派和收听人数。
    public string ProviderLine => string.Join(
        " · ",
        new[] { Country, GenreLine, ListenerLine }.Where(static value => !string.IsNullOrWhiteSpace(value)));

    public string DetailLine
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Description))
            {
                return Description;
            }

            return MetaLine;
        }
    }

    public string MetaLine
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Country)) parts.Add(Country);
            if (!string.IsNullOrWhiteSpace(GenreLine)) parts.Add(GenreLine);
            if (Bitrate > 0) parts.Add($"{Bitrate} kbps");
            if (!string.IsNullOrWhiteSpace(Codec)) parts.Add(Codec);
            if (Listeners > 0 && string.IsNullOrWhiteSpace(LastPlaying)) parts.Add(ListenerLine);
            return parts.Count == 0 ? "网络电台" : string.Join(" · ", parts);
        }
    }

    /// <summary>搜索范围与参考项目一致，覆盖名称、国家、标签、简介、DJ 和在播曲目。</summary>
    public bool Matches(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return true;

        return string.Join(' ', Name, Title, Country, Tags, Genre, Description, Dj, LastPlaying)
            .Contains(query.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}
