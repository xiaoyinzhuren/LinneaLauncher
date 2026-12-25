using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using FufuLauncher.Contracts.Services;
using FufuLauncher.Models;
using FufuLauncher.Services;

namespace LinneaLauncher.ViewModels;

/// <summary>
/// Launch page state. Game path / arguments / running state are real (backed by
/// <see cref="GameLaunchEngine"/>); the four quick toggles and target FPS are
/// direct proxies for the plugin INI, persisted on every change.
/// </summary>
public partial class LaunchViewModel : ObservableObject
{
    public const string LaunchArgumentsKey = "LaunchArguments";
    public const string DefaultLaunchArguments = "-screen-fullscreen 0 -screen-width 1920 -screen-height 1080";
    private const string Legacy1600x900Arguments = "-screen-fullscreen 0 -screen-width 1600 -screen-height 900";

    private readonly GameLaunchEngine _engine;
    private readonly PluginConfigStore _store;
    private readonly ILocalSettingsService _settings;
    private PluginConfiguration? _config;
    private bool _loading;
    private bool _pollingStarted;
    private Microsoft.UI.Dispatching.DispatcherQueue? _dispatcher;

    public LaunchViewModel(GameLaunchEngine engine, PluginConfigStore store, ILocalSettingsService settings)
    {
        _engine = engine;
        _store = store;
        _settings = settings;
    }

    [ObservableProperty]
    private string gamePath = string.Empty;

    [ObservableProperty]
    private string launchArguments = DefaultLaunchArguments;

    [ObservableProperty]
    private string targetFps = "120";

    [ObservableProperty]
    private bool unlockFps = true;

    [ObservableProperty]
    private bool disableVSync = true;

    [ObservableProperty]
    private bool removeBurstCamera = false;

    [ObservableProperty]
    private bool preventPopup = true;

    [ObservableProperty]
    private bool isRunning;

    [ObservableProperty]
    private string statusLine = "未运行";

    [ObservableProperty]
    private string statusDetail = "选好游戏路径，点一下就开始。";

    [ObservableProperty]
    private string versionLabel = "v1.5 · 本地精简版";

    public async Task InitializeAsync()
    {
        _dispatcher ??= Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _loading = true;
        try
        {
            GamePath = _engine.ReadSavedGamePath();
            var savedArguments = await _settings.ReadSettingAsync(LaunchArgumentsKey);
            if (savedArguments != null)
            {
                var text = savedArguments.ToString() ?? string.Empty;
                if (string.Equals(text, Legacy1600x900Arguments, StringComparison.Ordinal))
                {
                    // 旧默认 1600×900 迁移到 BetterGI 推荐的最适比例 1920×1080（16:9）。
                    text = DefaultLaunchArguments;
                    _ = SaveLaunchArgumentsAsync(text);
                }

                LaunchArguments = text;
            }

            _config = await _store.LoadAsync();
            if (_config != null)
            {
                UnlockFps = Option("FpsUnlock")?.BooleanValue ?? UnlockFps;
                TargetFps = Option("TargetFps")?.Value ?? TargetFps;
                DisableVSync = Option("VSync")?.BooleanValue ?? DisableVSync;
                RemoveBurstCamera = Option("DisableCameraMove")?.BooleanValue ?? RemoveBurstCamera;
                PreventPopup = Option("PreventDetectionPopup")?.BooleanValue ?? PreventPopup;
            }
        }
        finally
        {
            _loading = false;
        }

        ApplyInitialRunningState();
        StartPolling();
    }

    public PluginConfigOption? Option(string section) =>
        _config?.Options.FirstOrDefault(o => string.Equals(o.SectionName, section, StringComparison.OrdinalIgnoreCase));

    public async Task RefreshPluginStateAsync()
    {
        var fresh = await _store.LoadAsync();
        if (fresh == null)
        {
            return;
        }

        _config = fresh;
        _loading = true;
        try
        {
            UnlockFps = Option("FpsUnlock")?.BooleanValue ?? false;
            TargetFps = Option("TargetFps")?.Value ?? "60";
            DisableVSync = Option("VSync")?.BooleanValue ?? false;
            RemoveBurstCamera = Option("DisableCameraMove")?.BooleanValue ?? false;
            PreventPopup = Option("PreventDetectionPopup")?.BooleanValue ?? false;
        }
        finally
        {
            _loading = false;
        }
    }

    partial void OnGamePathChanged(string value)
    {
        if (!_loading)
        {
            _ = _engine.SaveGamePathAsync(value);
        }
    }

    partial void OnLaunchArgumentsChanged(string value)
    {
        if (!_loading)
        {
            _ = SaveLaunchArgumentsAsync(value);
        }
    }

    private async Task SaveLaunchArgumentsAsync(string value)
    {
        try
        {
            await _settings.SaveSettingAsync(LaunchArgumentsKey, value ?? string.Empty);
        }
        catch
        {
        }
    }

    partial void OnUnlockFpsChanged(bool value) => ApplyBool("FpsUnlock", value);
    partial void OnDisableVSyncChanged(bool value) => ApplyBool("VSync", value);
    partial void OnRemoveBurstCameraChanged(bool value) => ApplyBool("DisableCameraMove", value);
    partial void OnPreventPopupChanged(bool value) => ApplyBool("PreventDetectionPopup", value);
    partial void OnTargetFpsChanged(string value) => ApplyText("TargetFps", value);

    private void ApplyBool(string section, bool value)
    {
        if (_loading) return;
        var option = Option(section);
        if (option == null) return;
        if (option.BooleanValue == value) return;
        option.BooleanValue = value;
        _ = SaveAsync();
    }

    private void ApplyText(string section, string value)
    {
        if (_loading) return;
        var option = Option(section);
        if (option == null) return;
        var trimmed = (value ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed) || option.Value == trimmed) return;
        if (!int.TryParse(trimmed, out var fps)) return;
        fps = Math.Clamp(fps, 1, 999);
        var normalized = fps.ToString();
        if (option.Value != normalized) option.Value = normalized;
        _ = SaveAsync();
        if (normalized != TargetFps)
        {
            _loading = true;
            try
            {
                TargetFps = normalized;
            }
            finally
            {
                _loading = false;
            }
        }
    }

    private async Task SaveAsync()
    {
        if (_config == null) return;
        try
        {
            await _config.SaveAsync(PluginConfigStore.MainPluginConfigPath);
        }
        catch
        {
        }
    }

    private void ApplyInitialRunningState()
    {
        var pid = _engine.FindRunningGameProcess(out _);
        if (pid > 0)
        {
            IsRunning = true;
            StatusLine = $"运行中 · PID {pid}";
            StatusDetail = "游戏正在运行。";
        }
        else
        {
            IsRunning = false;
            StatusLine = "未运行";
            StatusDetail = "选好游戏路径，点一下就开始。";
        }
    }

    private void StartPolling()
    {
        if (_pollingStarted) return;
        _pollingStarted = true;

        _ = Task.Run(async () =>
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1.5));
            try
            {
                while (await timer.WaitForNextTickAsync().ConfigureAwait(false))
                {
                    var pid = _engine.FindRunningGameProcess(out _);
                    var running = pid > 0;
                    if (running == IsRunning && (!running || StatusLine.Contains(pid.ToString(), StringComparison.Ordinal)))
                    {
                        continue;
                    }

                    Post(() =>
                    {
                        if (running && !IsRunning)
                        {
                            IsRunning = true;
                            if (!StatusLine.Contains("PID", StringComparison.Ordinal))
                            {
                                StatusLine = $"运行中 · PID {pid}";
                                StatusDetail = "游戏正在运行。";
                            }
                        }
                        else if (!running && IsRunning)
                        {
                            IsRunning = false;
                            StatusLine = "未运行";
                            StatusDetail = "游戏已退出。";
                        }
                    });
                }
            }
            catch
            {
            }
        });
    }

    private void Post(Action action)
    {
        if (_dispatcher != null)
        {
            _dispatcher.TryEnqueue(() => action());
            return;
        }

        action();
    }
}
