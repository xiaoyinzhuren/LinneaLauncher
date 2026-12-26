using FufuLauncher.Contracts.Services;
using FufuLauncher.Data.Repositories;
using FufuLauncher.Services;
using LinneaLauncher.Services;
using LinneaLauncher.ViewModels;
using LinneaLauncher.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace LinneaLauncher;

public partial class App : Application
{
    public static Window? MainWindow { get; private set; }

    public static MainViewModel ViewModel { get; private set; } = null!;

    public static IServiceProvider Services { get; private set; } = null!;

    public static IFilePickerService FilePicker { get; } = new FilePickerService();

    public static ILaunchService LaunchService { get; private set; } = null!;

    public static PluginConfigStore PluginConfigs { get; private set; } = null!;

    public static GameLaunchEngine LaunchEngine { get; private set; } = null!;

    public App()
    {
        // 数据根目录独立：首次从旧的共享目录名复制一份到 %LocalAppData%\LinneaLauncher，之后互不共用文件。
        FufuLauncher.Helpers.AppPaths.ImportLegacyLocalRootIfNeeded();

        InitializeComponent();
        Services = CreateServices();

        // Bridge the ported FufuLauncher service layer to this shell.
        FufuLauncher.App.Services = Services;

        // 米游社社区签到遇到验证码时弹出极验窗口（移植自本地版 MiyousheVerificationWindow）。
        FufuLauncher.Services.CommunityCheckinService.CaptchaHandler = MiyousheVerificationWindow.ShowOnMainThreadAsync;

        LaunchEngine = Services.GetRequiredService<GameLaunchEngine>();
        PluginConfigs = Services.GetRequiredService<PluginConfigStore>();
        LaunchService = new RealLaunchService(LaunchEngine);
        ViewModel = new MainViewModel(Services);
    }

    private static IServiceProvider CreateServices()
    {
        var services = new ServiceCollection();
        services.AddSingleton<LocalSettingsRepository>();
        services.AddSingleton<ILocalSettingsService, LocalSettingsService>();
        services.AddSingleton<PluginConfigStore>();
        services.AddSingleton<GameLaunchEngine>();

        // Accounts + checkin stack ported from the local edition (FufuLauncher).
        services.AddSingleton<AccountManager>();
        services.AddSingleton<FufuLauncher.Services.Device.MobileDeviceService>();
        services.AddSingleton<FufuLauncher.Services.MiHoYo.MiHoYoDeviceStore>();
        services.AddSingleton<FufuLauncher.Services.MiHoYo.Fingerprint.DeviceFpService>();
        services.AddSingleton<FufuLauncher.Services.MiHoYo.AccountIdentityService>();
        services.AddSingleton<IBbsRequestBuilder, FufuLauncher.Services.MiHoYo.Transport.BbsRequestBuilder>();
        services.AddSingleton<FufuLauncher.Services.MiHoYo.Passport.PassportClient>();
        services.AddSingleton<FufuLauncher.Services.MiHoYo.Passport.OverseaPassportClient>();
        services.AddSingleton<GeetestService>();
        services.AddSingleton<IHoyoverseCheckinService, HoyoverseCheckinService>();
        services.AddSingleton<MiyousheGameCheckinService>();
        services.AddSingleton<ICommunityCheckinService, CommunityCheckinService>();
        services.AddSingleton<ICloudGameCheckinService, CloudGameCheckinService>();
        services.AddSingleton<IHoyolabRoleResolverService, HoyolabRoleResolverService>();
        services.AddSingleton<IUnifiedCheckinService, UnifiedCheckinService>();
        services.AddSingleton<CheckinSettingsStore>();

        // Daily note data page.
        services.AddLogging();
        services.AddSingleton<IUserInfoService, UserInfoService>();
        services.AddSingleton<GameRoleService>();
        services.AddSingleton<FufuLauncher.Services.MiHoYo.Record.GameRecordWarmUpService>();
        services.AddSingleton<FufuLauncher.Services.MiHoYo.DailyNote.DailyNoteService>();
        services.AddSingleton<FufuLauncher.Services.MiHoYo.DailyNote.DailyNoteCardService>();
        return services.BuildServiceProvider();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow = new MainWindow();
        FufuLauncher.App.MainWindow = MainWindow;
        MainWindow.Activate();
    }
}
