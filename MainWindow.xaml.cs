using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace WinUi_NetRadio;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/NetRadioLogo.png");
        ResizeAndCenter(1200, 820);
        RootFrame.Navigate(typeof(MainPage));
        Closed += OnClosed;
    }

    // 设置适合三列电台卡片的初始尺寸，并尽量居中到当前工作区。
    private void ResizeAndCenter(int width, int height)
    {
        AppWindow.Resize(new SizeInt32(width, height));
        var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        if (displayArea is null) return;

        var workArea = displayArea.WorkArea;
        AppWindow.Move(new PointInt32(
            workArea.X + Math.Max(0, (workArea.Width - width) / 2),
            workArea.Y + Math.Max(0, (workArea.Height - height) / 2)));
    }

    // 关闭窗口即停止直播，避免应用在后台继续占用网络与音频资源。
    private void OnClosed(object sender, WindowEventArgs args)
    {
        if (RootFrame.Content is MainPage page) page.Shutdown();
    }
}
