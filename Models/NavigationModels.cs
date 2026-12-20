namespace WinUi_NetRadio.Models;

/// <summary>侧栏国家项；NavKey 使用 country:iso2 作为筛选条件。</summary>
public sealed class CountryOption : ObservableObject
{
    private bool _isSelected;
    private int _stationCount;

    public required string Code { get; init; }
    public required string Name { get; init; }
    public string NavKey => $"country:{Code}";

    /// <summary>该国家在当前电台清单中的数量，加载清单后写入并用于侧栏徽章。</summary>
    public int StationCount
    {
        get => _stationCount;
        set
        {
            if (SetProperty(ref _stationCount, value))
            {
                OnPropertyChanged(nameof(StationCountText));
                OnPropertyChanged(nameof(HasStations));
            }
        }
    }

    public bool HasStations => StationCount > 0;
    public string StationCountText => StationCount > 99 ? "99+" : StationCount.ToString();

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}

/// <summary>一个大洲及其国家列表，IsExpanded 对应 XAML 的 Expander 状态。</summary>
public sealed class ContinentGroup : ObservableObject
{
    private bool _isExpanded;

    public required string Id { get; init; }
    public required string Name { get; init; }
    public required IReadOnlyList<CountryOption> Countries { get; init; }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }
}
