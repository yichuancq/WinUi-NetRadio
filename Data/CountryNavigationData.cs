using WinUi_NetRadio.Models;

namespace WinUi_NetRadio.Data;

/// <summary>
/// 大洲、ISO2 国家代码与中文名称的静态导航数据，不参与网络请求。
/// 分组依据 https://worldstats.org/zh-cn/countries：共 250 个国家、地区及其他实体。
/// </summary>
public static class CountryNavigationData
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["dz"] = "阿尔及利亚", ["ao"] = "安哥拉", ["bj"] = "贝宁", ["bw"] = "博茨瓦纳", ["bf"] = "布基纳法索", ["bi"] = "布隆迪",
        ["cv"] = "佛得角", ["cm"] = "喀麦隆", ["cf"] = "中非", ["td"] = "乍得", ["km"] = "科摩罗", ["cg"] = "刚果（布）", ["cd"] = "刚果（金）",
        ["ci"] = "科特迪瓦", ["dj"] = "吉布提", ["eg"] = "埃及", ["gq"] = "赤道几内亚", ["er"] = "厄立特里亚", ["sz"] = "斯威士兰",
        ["et"] = "埃塞俄比亚", ["ga"] = "加蓬", ["gm"] = "冈比亚", ["gh"] = "加纳", ["gn"] = "几内亚", ["gw"] = "几内亚比绍",
        ["ke"] = "肯尼亚", ["ls"] = "莱索托", ["lr"] = "利比里亚", ["ly"] = "利比亚", ["mg"] = "马达加斯加", ["mw"] = "马拉维",
        ["ml"] = "马里", ["mr"] = "毛里塔尼亚", ["ma"] = "摩洛哥", ["mu"] = "毛里求斯", ["mz"] = "莫桑比克", ["na"] = "纳米比亚",
        ["ne"] = "尼日尔", ["ng"] = "尼日利亚", ["rw"] = "卢旺达", ["st"] = "圣多美和普林西比", ["sn"] = "塞内加尔", ["sc"] = "塞舌尔",
        ["sl"] = "塞拉利昂", ["so"] = "索马里", ["za"] = "南非", ["ss"] = "南苏丹", ["sd"] = "苏丹", ["tz"] = "坦桑尼亚", ["tg"] = "多哥",
        ["tn"] = "突尼斯", ["ug"] = "乌干达", ["zm"] = "赞比亚", ["zw"] = "津巴布韦", ["eh"] = "西撒哈拉",
        ["sh"] = "圣赫勒拿", ["re"] = "留尼汪", ["io"] = "英属印度洋领地", ["yt"] = "马约特",

        ["af"] = "阿富汗", ["am"] = "亚美尼亚", ["az"] = "阿塞拜疆", ["bd"] = "孟加拉国", ["bh"] = "巴林", ["bn"] = "文莱", ["bt"] = "不丹",
        ["kh"] = "柬埔寨", ["cn"] = "中国", ["ge"] = "格鲁吉亚", ["hk"] = "中国香港", ["id"] = "印度尼西亚", ["in"] = "印度",
        ["iq"] = "伊拉克", ["ir"] = "伊朗", ["il"] = "以色列", ["jp"] = "日本", ["jo"] = "约旦", ["kz"] = "哈萨克斯坦", ["kg"] = "吉尔吉斯斯坦",
        ["kp"] = "朝鲜", ["kr"] = "韩国", ["kw"] = "科威特", ["la"] = "老挝", ["lb"] = "黎巴嫩", ["lk"] = "斯里兰卡", ["mo"] = "中国澳门",
        ["mm"] = "缅甸", ["mn"] = "蒙古", ["mv"] = "马尔代夫", ["my"] = "马来西亚", ["np"] = "尼泊尔", ["om"] = "阿曼", ["pk"] = "巴基斯坦",
        ["ps"] = "巴勒斯坦", ["ph"] = "菲律宾", ["qa"] = "卡塔尔", ["sa"] = "沙特阿拉伯", ["sg"] = "新加坡", ["sy"] = "叙利亚", ["tw"] = "中国台湾省",
        ["th"] = "泰国", ["tj"] = "塔吉克斯坦", ["tl"] = "东帝汶", ["tm"] = "土库曼斯坦", ["tr"] = "土耳其", ["ae"] = "阿联酋",
        ["uz"] = "乌兹别克斯坦", ["vn"] = "越南", ["ye"] = "也门",

        ["al"] = "阿尔巴尼亚", ["ad"] = "安道尔", ["at"] = "奥地利", ["by"] = "白俄罗斯", ["be"] = "比利时", ["ba"] = "波黑", ["bg"] = "保加利亚",
        ["hr"] = "克罗地亚", ["cz"] = "捷克", ["dk"] = "丹麦", ["ee"] = "爱沙尼亚", ["fi"] = "芬兰", ["fr"] = "法国", ["de"] = "德国", ["gr"] = "希腊",
        ["hu"] = "匈牙利", ["is"] = "冰岛", ["ie"] = "爱尔兰", ["it"] = "意大利", ["lv"] = "拉脱维亚", ["li"] = "列支敦士登", ["lt"] = "立陶宛",
        ["lu"] = "卢森堡", ["mt"] = "马耳他", ["md"] = "摩尔多瓦", ["mc"] = "摩纳哥", ["me"] = "黑山", ["nl"] = "荷兰", ["mk"] = "北马其顿",
        ["no"] = "挪威", ["pl"] = "波兰", ["pt"] = "葡萄牙", ["ro"] = "罗马尼亚", ["ru"] = "俄罗斯", ["sm"] = "圣马力诺", ["rs"] = "塞尔维亚",
        ["sk"] = "斯洛伐克", ["si"] = "斯洛文尼亚", ["es"] = "西班牙", ["se"] = "瑞典", ["ch"] = "瑞士", ["ua"] = "乌克兰", ["gb"] = "英国",
        ["va"] = "梵蒂冈", ["xk"] = "科索沃", ["gi"] = "直布罗陀", ["gg"] = "根西岛", ["im"] = "马恩岛", ["je"] = "泽西岛",
        ["cy"] = "塞浦路斯", ["ax"] = "奥兰群岛", ["sj"] = "斯瓦尔巴和扬马延", ["fo"] = "法罗群岛",

        ["ca"] = "加拿大", ["us"] = "美国",
        ["ag"] = "安提瓜和巴布达", ["bs"] = "巴哈马", ["bb"] = "巴巴多斯", ["bz"] = "伯利兹", ["cr"] = "哥斯达黎加",
        ["cu"] = "古巴", ["dm"] = "多米尼克", ["do"] = "多米尼加", ["sv"] = "萨尔瓦多", ["gd"] = "格林纳达", ["gt"] = "危地马拉",
        ["ht"] = "海地", ["hn"] = "洪都拉斯", ["jm"] = "牙买加", ["kn"] = "圣基茨和尼维斯", ["lc"] = "圣卢西亚", ["mx"] = "墨西哥",
        ["ni"] = "尼加拉瓜", ["pa"] = "巴拿马", ["vc"] = "圣文森特和格林纳丁斯", ["tt"] = "特立尼达和多巴哥",
        ["ai"] = "安圭拉", ["aw"] = "阿鲁巴", ["bm"] = "百慕大", ["bl"] = "圣巴泰勒米", ["bq"] = "荷属加勒比区",
        ["cw"] = "库拉索", ["fk"] = "福克兰群岛", ["gf"] = "法属圭亚那", ["gl"] = "格陵兰", ["gp"] = "瓜德罗普",
        ["ky"] = "开曼群岛", ["mf"] = "法属圣马丁", ["mq"] = "马提尼克", ["ms"] = "蒙特塞拉特", ["pm"] = "圣皮埃尔和密克隆群岛",
        ["pr"] = "波多黎各", ["sx"] = "荷属圣马丁", ["tc"] = "特克斯和凯科斯群岛", ["um"] = "美国本土外小岛屿",
        ["vg"] = "英属维尔京群岛", ["vi"] = "美属维尔京群岛",

        ["ar"] = "阿根廷", ["bo"] = "玻利维亚", ["br"] = "巴西", ["cl"] = "智利", ["co"] = "哥伦比亚", ["ec"] = "厄瓜多尔", ["gy"] = "圭亚那",
        ["py"] = "巴拉圭", ["pe"] = "秘鲁", ["sr"] = "苏里南", ["uy"] = "乌拉圭", ["ve"] = "委内瑞拉",

        ["au"] = "澳大利亚", ["fj"] = "斐济", ["ki"] = "基里巴斯", ["mh"] = "马绍尔群岛", ["fm"] = "密克罗尼西亚", ["nr"] = "瑙鲁",
        ["nz"] = "新西兰", ["pw"] = "帕劳", ["pg"] = "巴布亚新几内亚", ["ws"] = "萨摩亚", ["sb"] = "所罗门群岛", ["to"] = "汤加",
        ["tv"] = "图瓦卢", ["vu"] = "瓦努阿图",
        ["as"] = "美属萨摩亚", ["ck"] = "库克群岛", ["cx"] = "圣诞岛", ["cc"] = "科科斯（基林）群岛", ["gu"] = "关岛",
        ["nc"] = "新喀里多尼亚", ["nu"] = "纽埃", ["nf"] = "诺福克岛", ["mp"] = "北马里亚纳群岛", ["pf"] = "法属波利尼西亚",
        ["pn"] = "皮特凯恩群岛", ["tk"] = "托克劳", ["wf"] = "瓦利斯和富图纳",

        ["aq"] = "南极洲", ["bv"] = "布韦岛", ["tf"] = "法属南部领地", ["gs"] = "南乔治亚和南桑威奇群岛",
        ["hm"] = "赫德岛和麦克唐纳群岛"
    };

    // 每次创建独立模型实例；清单出现网站未收录的代码时，自动追加“其他”分组。
    public static IReadOnlyList<ContinentGroup> Create(IEnumerable<string>? catalogCodes = null)
    {
        var groups = new List<ContinentGroup>
        {
            Group("africa", "非洲", "cf ug td cv gm gn gw cg cd ly lr gh ga ss za bw rw er dj cm st sh tz eg et sn sl sc tg ao ng ne bf bi ma sz mr mu zw re km ci tn so na ke sd io mz ls eh bj zm gq dz mw yt mg ml"),
            Group("americas", "美洲", "uy bz ca gt ec cu co cr lc kn bl vc pm gy mx dm do ve ai ag ni bs bb py pa br cw ky cl gd gl mf gf pr hn ht jm tc tt bo gp bm fk pe us um vi sr vg bq sx sv ms ar aw mq"),
            Group("antarctica", "南极洲", "gs aq bv tf hm"),
            Group("asia", "亚洲", "bt tl cn mo hk uz ye am il iq ir qa in id sy tw kg kz tm tr tj bd np ps pk bh bn lk sg jp kp kh ge sa th kw jo mm la ph mn vn az af ae om kr mv my lb"),
            Group("europe", "欧洲", "dk ua ru bg hr is li hu mk lu sm rs cy ax at ad gr de it lv no cz md mc sk si sj gg va be fr fo pl ba je ie ee se ch by gi xk lt ro fi gb nl pt es al im mt me"),
            Group("oceania", "大洋洲", "gu mp tv cx ki fm pg pw ck sb tk fj nc nz to pf au nr wf vu pn cc nu as ws nf mh")
        };

        var knownCodes = groups.SelectMany(group => group.Countries)
            .Select(country => country.Code)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var otherCodes = (catalogCodes ?? Enumerable.Empty<string>())
            .Where(code => !string.IsNullOrWhiteSpace(code))
            .Select(code => code.Trim().ToLowerInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(code => !knownCodes.Contains(code))
            .OrderBy(code => code, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (otherCodes.Length > 0)
        {
            groups.Add(new ContinentGroup
            {
                Id = "other",
                Name = "其他",
                Countries = CreateCountries(otherCodes),
                IsExpanded = true
            });
        }

        return groups;
    }

    private static ContinentGroup Group(string id, string name, string codes)
    {
        return new ContinentGroup
        {
            Id = id,
            Name = name,
            Countries = CreateCountries(codes.Split(' ', StringSplitOptions.RemoveEmptyEntries)),
            IsExpanded = id is "asia" or "europe"
        };
    }

    private static IReadOnlyList<CountryOption> CreateCountries(IEnumerable<string> codes)
    {
        return codes.Select(code => new CountryOption
        {
            Code = code,
            Name = Names.TryGetValue(code, out var countryName) ? countryName : code.ToUpperInvariant()
        }).ToList();
    }
}
