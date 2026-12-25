using LinneaLauncher.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LinneaLauncher.Views;

public sealed partial class DataPage : UserControl
{
    public DataViewModel ViewModel { get; }

    public DataPage()
    {
        ViewModel = App.ViewModel.Data;
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        await ViewModel.EnsureLoadedAsync();
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        RefreshButton.IsEnabled = false;
        try
        {
            await ViewModel.RefreshAsync();
        }
        finally
        {
            RefreshButton.IsEnabled = true;
        }
    }
}
