using CommunityToolkit.Mvvm.ComponentModel;

namespace LinneaLauncher.ViewModels;

public partial class MainViewModel : ObservableObject
{
    public LaunchViewModel Launch { get; } = new();

    [ObservableProperty]
    private string selectedSection = "launch";
}
