using CommunityToolkit.Mvvm.ComponentModel;

namespace LinneaLauncher.ViewModels;

public partial class LaunchViewModel : ObservableObject
{
    [ObservableProperty]
    private string gamePath = @"D:\Yuanshen\Genshin Impact\Genshin Impact Game\YuanShen.exe";

    [ObservableProperty]
    private string launchArguments = "-screen-fullscreen 1";

    [ObservableProperty]
    private string targetFps = "120";

    [ObservableProperty]
    private bool unlockFps = true;

    [ObservableProperty]
    private bool disableVSync = true;

    [ObservableProperty]
    private bool removeBurstCamera = true;

    [ObservableProperty]
    private bool preventPopup = true;

    [ObservableProperty]
    private bool isRunning = true;

    [ObservableProperty]
    private string statusLine = "运行中 · PID 26260";

    [ObservableProperty]
    private string statusDetail = "已取消启动。";

    [ObservableProperty]
    private string versionLabel = "v1.5 · 本地精简版";
}
