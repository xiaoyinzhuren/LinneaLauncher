using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FufuLauncher.Contracts.Services;
using FufuLauncher.Services;
using Microsoft.Extensions.DependencyInjection;

namespace LinneaLauncher.ViewModels;

public partial class MainViewModel : ObservableObject
{
    public LaunchViewModel Launch { get; }

    public CheckinViewModel Checkin { get; }

    public DataViewModel Data { get; }

    public MainViewModel(IServiceProvider services)
    {
        Launch = new LaunchViewModel(
            services.GetRequiredService<GameLaunchEngine>(),
            services.GetRequiredService<PluginConfigStore>(),
            services.GetRequiredService<ILocalSettingsService>());
        Checkin = new CheckinViewModel(
            services.GetRequiredService<AccountManager>(),
            services.GetRequiredService<IUnifiedCheckinService>(),
            services.GetRequiredService<ILocalSettingsService>(),
            services.GetRequiredService<CheckinSettingsStore>());
        Data = new DataViewModel(
            services.GetRequiredService<GameRoleService>(),
            services.GetRequiredService<FufuLauncher.Services.MiHoYo.DailyNote.DailyNoteCardService>(),
            services.GetRequiredService<AccountManager>());
    }

    [ObservableProperty]
    private string selectedSection = "launch";
}
