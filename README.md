# NetRadio — C# WinUI 3 网络收音机

NetRadio 是一个基于 **C#、WinUI 3 和 Windows App SDK** 的 Windows 桌面网络收音机。应用内置 1580 个公开网络电台，支持按大洲和国家浏览、关键词搜索、收藏、点击即播、收听历史、明暗主题、自定义强调色以及黑胶唱片外观设置。

本项目参考 `D:\vue-project\net-redio` 的功能和交互重新实现，运行时不依赖 Vue、Electron、Node.js 或独立的音频后端。参考项目仅作为只读资料，其电台清单已复制为本项目的 `Assets/Data/stations.json`。

## 1. 技术栈

| 层次 | 使用的技术 | 本项目中的用途 |
| --- | --- | --- |
| 开发语言 | C#、.NET 10 | 页面逻辑、状态管理、异步数据读取和媒体控制 |
| 目标框架 | `net10.0-windows10.0.26100.0` | 使用 Windows 26100 SDK 构建 |
| 最低系统 | Windows 10 1809（`10.0.17763.0`） | 由 `TargetPlatformMinVersion` 和 MSIX 清单声明 |
| 界面 | WinUI 3、XAML、`x:Bind` | 页面布局、数据模板、主题资源和双向绑定 |
| 桌面能力 | Windows App SDK | 窗口、标题栏、Mica、打包身份和应用生命周期 |
| 音频播放 | `Windows.Media.Playback.MediaPlayer`、`MediaSource` | 播放 HTTP/HTTPS 直播流以及系统支持的 HLS |
| 数据解析 | `System.Text.Json` | 读取和规范化电台清单、序列化收藏及历史 |
| 本地存储 | `ApplicationData.Current.LocalSettings` | 保存主题、外观、收藏和收听历史 |
| 应用资源 | `StorageFile`、`ms-appx:///` | 从 MSIX 包内读取电台 JSON 和图片资源 |
| 动画与线程 | `Storyboard`、`DispatcherTimer`、`DispatcherQueue` | 黑胶旋转、示意电平和媒体事件回切 UI 线程 |
| 打包发布 | 单项目 MSIX、文件系统自包含发布 | 旁加载、商店发布或文件夹部署 |

当前项目使用 `Microsoft.WindowsAppSDK`、`Microsoft.Windows.SDK.BuildTools` 和 `Microsoft.Windows.SDK.BuildTools.WinApp` NuGet 包。包版本在项目文件中以 `*` 引用，还原时会使用可用的新版本；需要可重复的正式发布时，建议固定为经过验证的具体版本。

## 2. 总体架构

项目采用轻量 MVVM 分层。XAML 负责界面，`MainViewModel` 保存页面和播放状态，服务类负责媒体、文件、设置与主题，模型类负责数据和变更通知。

```mermaid
flowchart LR
    UI["MainWindow / MainPage / App.xaml"] -->|"x:Bind / 事件"| VM["MainViewModel"]
    VM --> Models["Models / ObservableObject"]
    VM --> Catalog["StationCatalogService"]
    VM --> Player["RadioPlaybackService"]
    VM --> State["LocalStateService"]
    VM --> Theme["ThemeService"]
    Catalog --> Json["Assets/Data/stations.json"]
    Player --> Media["Windows MediaPlayer / MediaSource"]
    State --> Settings["ApplicationData.LocalSettings"]
    Theme --> Brushes["App.xaml 共享画刷与 Slider 资源"]
    Media -->|"播放、暂停、失败事件"| VM
    VM -->|"INotifyPropertyChanged"| UI
```

### 2.1 表现层

- `App.xaml`：定义明暗主题、共享画刷、控件样式和转换器。
- `App.xaml.cs`：创建并激活应用主窗口。
- `MainWindow.xaml`：承载自定义标题栏、Mica 背景和根 `Frame`。
- `MainPage.xaml`：实现首页、设置、收听历史和固定播放栏。
- `MainPage.xaml.cs`：处理界面事件、响应式卡片列宽、黑胶动画和示意电平。

### 2.2 状态与业务逻辑层

`MainViewModel` 是页面的唯一状态中心，负责：

- 加载目录并生成当前筛选结果。
- 管理全部、收藏、国家三类导航条件。
- 维护当前电台、播放状态、音量、静音和错误提示。
- 切换首页、设置页和历史页。
- 保存收藏、历史、主题和黑胶外观。
- 接收媒体服务事件，并通过属性变更通知刷新 XAML。

### 2.3 服务层

| 服务 | 职责 |
| --- | --- |
| `StationCatalogService` | 异步读取 JSON，规范化不同来源的字段，过滤无有效播放地址的记录 |
| `RadioPlaybackService` | 释放旧源、加载新源、自动播放、暂停、音量、静音和错误通知 |
| `LocalStateService` | 读写本地设置，序列化收藏与历史；无打包身份时提供进程内回退 |
| `ThemeService` | 更新强调色及其派生画刷，同步按钮、电平、Slider 等控件 |
| `StationArtworkColorService` | 异步下载并采样当前电台封面主色，按 URL 缓存；失败时回退主题色 |

### 2.4 模型与静态数据

- `RadioStation`：电台名称、国家、流地址、封面、流派、热度、收藏和选中状态。
- `CountryOption`、`ContinentGroup`：大洲和国家导航。
- `ListenHistoryItem`：历史记录及本地显示时间。
- `ColorOption`、`VinylColorOption`、`SpinSpeedOption`：设置页选项。
- `CountryNavigationData`：依据 WorldStats 国家目录整理的大洲、ISO2 代码和中文名称，未知代码自动进入“其他”。

## 3. 功能模块

### 3.1 电台目录与导航

- 内置 1580 个电台，覆盖 200 个国家，按热度排序。
- 支持亚洲、欧洲、非洲、北美、中美与加勒比、南美、大洋洲和南极洲导航。
- 国家使用 ISO2 代码筛选，侧栏可折叠。
- 导航按 [WorldStats 国家目录](https://worldstats.org/zh-cn/countries)整理为非洲 59、美洲 56、南极洲 5、亚洲 50、欧洲 53、大洋洲 27，共 250 个国家、地区及其他实体；未收录代码动态归入“其他”。
- 加载清单后按国家代码统计电台数量，在侧栏国家项右上角以小圆点徽章显示（超过 99 显示 99+，0 个不显示）。
- 所有电台、国家和搜索结果最多显示 200 条；收藏列表完整展示，不截断。
- 电台网格根据可用宽度自动显示一至三列。

**电台数据来源与许可**

- 原始 634 个电台来自参考项目，主要为 SomaFM 与人工精选列表。
- 2026-12 补充的约 946 个电台来自开源项目 [Radio Browser](https://www.radio-browser.info/)（API：`https://de1.api.radio-browser.info`）。该项目的电台数据为**公有领域（public domain）**，允许自由用于商业或非商业软件。
- 补充规则：仅保留导航数据支持且通过可用性检查（`lastcheckok`）的电台；按 `stationuuid` 与流地址去重；优先非 HLS 直连流；热度经对数压缩映射到原有量级，保证新旧电台自然混排。
- 清单是静态快照，播放时直接连接电台公开的直播流；个别流可能因电台下线或网络环境失效，这是公开电台目录的固有特性。

> 如需重新生成补充数据，项目根目录的 `merge_stations.py` 记录了完整的拉取与合并逻辑（`rb_bycountry.cache.json` 为按国家查询的本地缓存）。

### 3.2 搜索与收藏

- 搜索范围包括名称、标题、国家、标签、流派、简介、DJ 和在播曲目。
- 搜索可与国家或收藏筛选叠加。
- 卡片星标用于添加或取消收藏，顶栏显示收藏数量。
- 收藏使用稳定电台 ID：优先 UUID，其次 SomaFM ID，最后使用流地址。

### 3.3 点击即播与播放控制

点击卡片后的调用链如下：

```text
GridView.ItemClick
  → MainPage.StationGridView_ItemClick
  → MainViewModel.SelectStation
  → 更新当前电台并记录历史
  → RadioPlaybackService.Play
  → 清理旧媒体源
  → MediaSource.CreateFromUri
  → MediaPlayer.Play
```

播放栏支持播放/暂停、静音和音量调节。切换频道时会释放旧媒体源，新媒体打开后再次确认自动播放；旧源的暂停事件不会覆盖新频道的播放状态。加载或播放失败时，首页 `InfoBar` 会显示错误原因。

HLS 的可用性取决于 Windows 媒体组件、直播地址、编码格式及网络环境。应用不经过自建服务器中转音频。

### 3.4 主题与个性化

- 深色和浅色主题。
- 36 色强调色板，最多保存最近使用的 5 种颜色。
- 播放按钮、导航高亮、卡片描边、电平、音量滑块轨道和滑块统一切换颜色。
- Slider 的默认、悬停和按下状态分别映射到 `AccentBrush`、`AccentSecondaryBrush` 和 `AccentTertiaryBrush`。
- 主舞台背景会采样当前电台封面主色并以 20% 透明度轻染，与参考项目的 `useStationArtAccent` 行为一致；封面缺失或下载失败时回退主题强调色。
- 侧栏与主区交界处提供边缘折叠按钮，收起后按钮留在窗口左侧，可随时展开。
- 黑胶支持黑、白、蓝、红、黄五种底色，以及默认、慢、快三档速度。
- 拖动唱臂底座可绕唱片中心进行 360° 环绕，底座、臂杆和针头一起移动，跨越 ±180° 时保持连续；底座中心距唱片外沿约 1.17cm，拖动臂杆仍可单独调整落针角度，环绕角度会在下次启动时恢复。
- 可分别显示或隐藏唱臂和示意电平。

### 3.5 收听历史

- 选台后立即记录，同一电台自动去重并置顶。
- 最多保存 80 条。
- 点击历史项返回首页并重新播放对应电台。
- 支持删除单条或清空全部；清单中已不存在的电台会显示提示。

### 3.6 播放栏布局

播放栏左侧显示封面和电台信息，中间显示示意电平、播放按钮与音量控制，右侧为历史入口。左右区域等宽，因此中间控制组始终相对整个底部面板居中；长电台名称使用省略号避免挤压。

## 4. 项目目录

```text
WinUi-NetRadio/
├── App.xaml / App.xaml.cs          # 全局资源、主题画刷、样式和启动入口
├── MainWindow.xaml(.cs)            # 主窗口、标题栏、Mica 和窗口尺寸
├── MainPage.xaml(.cs)              # 主要页面、交互事件和视觉动画
├── Models/                         # 电台、导航、外观、历史及通知基类
├── ViewModels/
│   └── MainViewModel.cs            # 页面状态与业务编排
├── Services/
│   ├── StationCatalogService.cs    # 电台目录读取与规范化
│   ├── RadioPlaybackService.cs     # 直播播放和媒体生命周期
│   ├── LocalStateService.cs        # 本地设置、收藏和历史
│   ├── ThemeService.cs             # 动态强调色
│   └── StationArtworkColorService.cs # 封面主色采样与缓存
├── Data/
│   └── CountryNavigationData.cs    # 大洲和国家导航数据
├── Converters/                     # XAML 值转换器
├── Helpers/                        # 颜色解析等辅助方法
├── Assets/
│   ├── Data/stations.json          # 随应用打包的电台清单
│   └── ...                         # 图标、Logo 和启动画面
├── Properties/
│   ├── launchSettings.json         # 调试启动配置
│   └── PublishProfiles/            # win-x64、win-x86、win-arm64 发布配置
├── Package.appxmanifest            # MSIX 身份、版本、图标和网络能力
└── WinUi-NetRadio.csproj           # 目标框架、NuGet 和发布属性
```

## 5. 数据文件与本地状态

### 5.1 电台清单

电台文件位于 `Assets/Data/stations.json`，运行时通过以下 URI 读取：

```text
ms-appx:///Assets/Data/stations.json
```

支持三种 JSON 根结构：

```json
[
  { "name": "Radio", "url_resolved": "https://example.com/live.mp3" }
]
```

```json
{
  "stations": [
    { "name": "Radio", "url": "https://example.com/live.mp3" }
  ]
}
```

```json
{
  "channels": [
    { "title": "Radio", "url_resolved": "https://example.com/live.m3u8" }
  ]
}
```

每条记录至少需要有效的 HTTP 或 HTTPS `url_resolved`/`url`。可选字段包括 `stationuuid`、`country`、`countrycode`、`genre`、`tags`、`description`、`largeimage`、`image`、`favicon`、`bitrate`、`codec`、`listeners`、`popularity`、`lastPlaying` 和 `hls`。修改清单后需要重新构建或打包，使资源进入应用包。

### 5.2 本地保存内容

| 内容 | 存储键或方式 |
| --- | --- |
| 明暗主题 | `net-redio-theme` |
| 当前强调色 | `net-redio-theme-accent` |
| 最近强调色 | `net-redio-theme-accent-recent` |
| 唱片颜色与转速 | `net-redio-vinyl-base-color`、`net-redio-vinyl-spin-speed` |
| 唱臂与电平开关 | `net-redio-show-tonearm`、`net-redio-show-spectrum` |
| 唱臂环绕角度 | `net-redio-tonearm-orbit-angle` |
| 收藏 | `net-redio-favorite-station-ids-v1`，JSON 字符串数组 |
| 收听历史 | `net-redio-listen-history-v1`，JSON 数组 |

音量和静音仅保存于当前运行会话。无打包身份的进程中，如果系统不允许访问 `LocalSettings`，设置会退化为当前进程内存，退出后不会保留。

## 6. 开发、运行与构建

### 6.1 环境要求

- Windows 10 1809 或更高版本；开发时建议使用 Windows 11。
- 支持 .NET 10 目标框架的 .NET SDK；当前验证环境使用 .NET SDK 11.0。
- 与目标框架匹配的 Windows SDK 26100。
- 支持 WinUI 3 和单项目 MSIX 的 Visual Studio 工作负载，或使用当前项目包含的 Windows SDK Build Tools。

### 6.2 Visual Studio

1. 打开 `WinUi-NetRadio.slnx`。
2. 选择 `x64` 和 `WinUi-NetRadio (Package)` 启动配置。
3. 按 `F5` 调试，或按 `Ctrl+F5` 运行。

推荐使用 Package 配置，以获得完整的打包身份、本地设置和应用资源行为。

### 6.3 命令行

在项目根目录执行：

```powershell
dotnet restore .\WinUi-NetRadio.csproj
dotnet build .\WinUi-NetRadio.csproj -p:Platform=x64
dotnet run --project .\WinUi-NetRadio.csproj -p:Platform=x64
```

`Microsoft.Windows.SDK.BuildTools.WinApp` 会为 `dotnet run` 注册调试身份并启动打包应用。如果已完成构建，也可以跳过重复编译：

```powershell
dotnet run --project .\WinUi-NetRadio.csproj -p:Platform=x64 --no-build
```

## 7. 打包与发布

项目支持两种用途不同的发布方式。

| 方式 | 产物 | 适用场景 |
| --- | --- | --- |
| 文件系统发布 | 包含 EXE、DLL 和资源的目录 | 内部测试、熟悉目录部署的用户 |
| 单项目 MSIX | 可签名的 `.msix`/`.msixbundle` 及应用包目录 | 旁加载、企业分发、Microsoft Store |

支持的平台为 `x64`、`x86` 和 `ARM64`，发布目标应与目标机器架构一致。

### 7.1 文件系统发布

`Properties/PublishProfiles` 中的三个配置均启用了 `SelfContained=true` 和 `PublishSingleFile=False`。以 x64 为例：

```powershell
dotnet publish .\WinUi-NetRadio.csproj -c Release -p:Platform=x64 -p:RuntimeIdentifier=win-x64
```

默认输出目录：

```text
bin\Release\net10.0-windows10.0.26100.0\win-x64\publish\
```

其他架构：

```powershell
dotnet publish .\WinUi-NetRadio.csproj -c Release -p:Platform=x86 -p:RuntimeIdentifier=win-x86
dotnet publish .\WinUi-NetRadio.csproj -c Release -p:Platform=ARM64 -p:RuntimeIdentifier=win-arm64
```

该方式生成的是文件目录，**不是 MSIX 安装包，也不是单文件 EXE**。`SelfContained=true` 表示包含 .NET 应用依赖；目标机器仍需具备与项目配置匹配的 Windows App Runtime。发布目录必须整体复制，不能只复制 EXE。

### 7.2 使用 Visual Studio 创建 MSIX

1. 将配置切换为 `Release`，并选择目标平台。
2. 在解决方案资源管理器中右键 `WinUi-NetRadio` 项目。
3. 选择 **“打包和发布” → “创建应用包”**。
4. 根据用途选择旁加载或 Microsoft Store 发布方式。
5. 选择需要生成的架构，并配置签名证书。
6. 完成后使用向导显示的输出目录中的 `.msix`、`.msixbundle` 或相关安装文件。

发布前应检查 `Package.appxmanifest`：

- `Identity.Name`：包标识。
- `Identity.Publisher`：必须与签名证书使用者匹配。
- `Identity.Version`：每次发布应递增，格式为四段版本号。
- `DisplayName`、`Description` 和图标资源。
- `Capabilities` 中的 `internetClient` 是网络播放所需能力。

旁加载时，目标机器需要信任应用签名证书；自签名证书通常需要先安装到受信任证书存储。不要使用开发测试证书作为长期正式发布证书。

### 7.3 Microsoft Store 发布

商店发布需要有效的 Microsoft 合作伙伴中心开发者账户。将应用与商店中的应用身份关联后，再由 Visual Studio 创建商店包并上传。商店会使用分配的身份和签名流程，不应继续沿用当前开发清单中的临时包名和个人发布者值。

### 7.4 发布前检查

- 使用 Release 配置完成构建和启动。
- 验证搜索、国家筛选、收藏、历史及点击即播。
- 分别测试普通直播流和 HLS，并确认失效地址会显示错误提示。
- 切换明暗主题和多个强调色，检查 Slider 与播放控件是否同步。
- 确认 `Assets/Data/stations.json` 和所有图标均已进入应用包。
- 更新 MSIX 版本号，并在干净的目标机器上验证安装、启动和卸载。

## 8. 常见问题

### 点击电台后没有声音

先查看首页错误提示，再确认直播地址仍可访问。公开电台可能下线、限制地区或改变编码格式；应用只能播放 Windows 当前环境支持的媒体流。

### 修改 JSON 后没有看到新电台

确认修改的是本项目的 `Assets/Data/stations.json`，并重新构建或打包。只修改参考项目中的文件不会同步到本应用。

### 设置重启后丢失

使用 Package 配置运行，确保应用具有正常打包身份。无打包身份的回退存储仅在当前进程有效。

## 9. 许可证

本项目根目录提供 [LICENSE.txt](LICENSE.txt)，采用 Apache License 2.0。公开电台的名称、封面、流地址和内容仍归各自权利人所有，分发或商用时应分别确认其授权条件。
