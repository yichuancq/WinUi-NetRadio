using Microsoft.UI.Dispatching;
using Windows.Media.Core;
using Windows.Media.Playback;
using WinUi_NetRadio.Models;

namespace WinUi_NetRadio.Services;

/// <summary>
/// 对 Windows MediaPlayer 的轻量封装，负责直播源切换、自动播放、音量和错误通知。
/// </summary>
public sealed class RadioPlaybackService : IDisposable
{
    private readonly MediaPlayer _player = new();
    private readonly DispatcherQueue? _dispatcher = DispatcherQueue.GetForCurrentThread();
    private MediaSource? _source;
    // 切台期间旧源会触发 Paused；此标记保证旧事件不会取消新电台的自动播放。
    private bool _autoPlayPending;
    private bool _disposed;

    public event Action<bool>? PlayingChanged;
    public event Action<string>? StatusChanged;
    public event Action<string>? PlaybackFailed;

    public RadioPlaybackService()
    {
        _player.AudioCategory = MediaPlayerAudioCategory.Media;
        _player.Volume = 0.85;
        _player.CurrentStateChanged += OnCurrentStateChanged;
        _player.MediaFailed += OnMediaFailed;
        _player.MediaOpened += OnMediaOpened;
    }

    public bool IsPlaying => _player.CurrentState == MediaPlayerState.Playing;
    public double Volume { get; set; } = 85;
    public bool IsMuted { get; set; }

    /// <summary>释放上一个直播源，加载新地址并立即请求播放。</summary>
    public void Play(RadioStation station)
    {
        if (_disposed) return;
        _autoPlayPending = true;
        ClearSource();

        if (!Uri.TryCreate(station.StreamUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            _autoPlayPending = false;
            Dispatch(PlayingChanged, false);
            Dispatch(PlaybackFailed, "该电台没有有效播放地址");
            return;
        }

        try
        {
            ApplyVolume();
            Dispatch(StatusChanged, station.IsHls ? "正在连接 HLS 直播流…" : "正在连接直播流…");
            // MediaSource 同时交给 Windows 处理普通 MP3/AAC 直链和系统支持的 HLS。
            _source = MediaSource.CreateFromUri(uri);
            _player.Source = _source;
            _player.Play();
        }
        catch (Exception exception)
        {
            Dispatch(PlaybackFailed, $"无法连接直播流：{exception.Message}");
        }
    }

    /// <summary>底部播放按钮沿用同一个媒体源，不会重新记录一次收听历史。</summary>
    public void TogglePlay()
    {
        if (_player.Source is null) return;
        if (_player.CurrentState is MediaPlayerState.Playing or MediaPlayerState.Buffering or MediaPlayerState.Opening)
        {
            _autoPlayPending = false;
            _player.Pause();
        }
        else
        {
            _autoPlayPending = true;
            ApplyVolume();
            _player.Play();
        }
    }

    public void ApplyVolume()
    {
        _player.Volume = Math.Clamp(Volume / 100d, 0, 1);
        _player.IsMuted = IsMuted;
    }

    /// <summary>媒体打开后再次确认 Play，覆盖需要等待 HLS 或网络流就绪的情况。</summary>
    private void OnMediaOpened(MediaPlayer sender, object args)
    {
        Dispatch(StatusChanged, "直播流已连接，正在播放…");
        if (_autoPlayPending) sender.Play();
    }

    /// <summary>把播放器状态转换为界面状态，并过滤换台时旧源产生的暂停事件。</summary>
    private void OnCurrentStateChanged(MediaPlayer sender, object args)
    {
        var state = sender.CurrentState;
        if (state == MediaPlayerState.Paused && _autoPlayPending)
        {
            // Pause from the previous source must not cancel the newly selected station.
            return;
        }

        var playing = state == MediaPlayerState.Playing;
        if (playing) _autoPlayPending = false;
        Dispatch(PlayingChanged, playing);
        if (state == MediaPlayerState.Buffering)
        {
            Dispatch(StatusChanged, "正在缓冲…");
        }
        else if (state == MediaPlayerState.Playing)
        {
            Dispatch(StatusChanged, "在线直播");
        }
        else if (state == MediaPlayerState.Paused)
        {
            Dispatch(StatusChanged, "已暂停");
        }
    }

    private void OnMediaFailed(MediaPlayer sender, MediaPlayerFailedEventArgs args)
    {
        _autoPlayPending = false;
        var message = string.IsNullOrWhiteSpace(args.ErrorMessage) ? "无法播放此电台，请尝试其他电台" : args.ErrorMessage;
        Dispatch(PlayingChanged, false);
        Dispatch(PlaybackFailed, $"播放失败：{message}");
    }

    /// <summary>清理 Source 与 Dispose 必须成对执行，防止切台后旧流继续播放。</summary>
    private void ClearSource()
    {
        _player.Pause();
        _player.Source = null;
        _source?.Dispose();
        _source = null;
    }

    /// <summary>MediaPlayer 回调不一定位于 UI 线程，统一通过 DispatcherQueue 通知界面。</summary>
    private void Dispatch<T>(Action<T>? handler, T value)
    {
        if (handler is null) return;
        if (_dispatcher is null || _dispatcher.HasThreadAccess)
        {
            handler(value);
        }
        else
        {
            _dispatcher.TryEnqueue(() => handler(value));
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _player.CurrentStateChanged -= OnCurrentStateChanged;
        _player.MediaFailed -= OnMediaFailed;
        _player.MediaOpened -= OnMediaOpened;
        ClearSource();
        _player.Dispose();
    }
}
