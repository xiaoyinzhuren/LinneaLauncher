using LinneaLauncher.Services;
using LinneaLauncher.ViewModels;
using Microsoft.UI.Xaml;

namespace LinneaLauncher;

public partial class App : Application
{
    public static Window? MainWindow { get; private set; }

    public static MainViewModel ViewModel { get; private set; } = null!;

    public static IFilePickerService FilePicker { get; } = new FilePickerService();

    public static ILaunchService LaunchService { get; } = new MockLaunchService();

    public App()
    {
        InitializeComponent();
        ViewModel = new MainViewModel();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow = new MainWindow();
        MainWindow.Activate();
    }
}
