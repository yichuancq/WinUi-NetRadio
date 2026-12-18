using Microsoft.UI.Xaml;

namespace WinUi_NetRadio;

public partial class App : Application
{
    // 保存主窗口引用，便于应用级服务在需要时访问当前窗口。
    public static Window? CurrentWindow { get; private set; }

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // 单窗口应用：创建并激活 MainWindow，由其导航到 MainPage。
        CurrentWindow = new MainWindow();
        CurrentWindow.Activate();
    }
}
