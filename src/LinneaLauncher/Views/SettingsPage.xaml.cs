using System.Diagnostics;
using System.Globalization;
using FufuLauncher.Contracts.Services;
using FufuLauncher.Helpers;
using FufuLauncher.Services;
using LinneaLauncher.Controls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace LinneaLauncher.Views;

public sealed partial class SettingsPage : UserControl
{
    private ILocalSettingsService? _settings;
    private bool _betterGiLoaded;
    private bool _loadingBetterGi;

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        BetterGiToggle.Toggled += (_, _) => SaveBetterGiToggle(BetterGiToggle.IsOn,
            BetterGiIntegration.EnabledKey);
        BetterGiCloseToggle.Toggled += (_, _) => SaveBetterGiToggle(BetterGiCloseToggle.IsOn,
            BetterGiIntegration.CloseOnExitKey);
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        DataDirText.Text = AppPaths.RootDir;
        PluginDirText.Text = PluginConfigStore.MainPluginDirectory;

        if (_betterGiLoaded)
        {
            return;
        }

        _betterGiLoaded = true;
        _settings = App.Services.GetRequiredService<ILocalSettingsService>();
        await LoadBetterGiAsync();
    }

    private async Task LoadBetterGiAsync()
    {
        if (_settings is null)
        {
            return;
        }

        _loadingBetterGi = true;
        try
        {
            BetterGiToggle.IsOn = await BetterGiIntegration.IsEnabledAsync(_settings);
            BetterGiCloseToggle.IsOn = await ReadBoolAsync(BetterGiIntegration.CloseOnExitKey);
            var delay = await BetterGiIntegration.ReadDelaySecondsAsync(_settings);
            BetterGiDelayBox.Text = delay.ToString("0.#", CultureInfo.InvariantCulture);
        }
        finally
        {
            _loadingBetterGi = false;
        }
    }

    private async Task<bool> ReadBoolAsync(string key)
    {
        if (_settings is null)
        {
            return false;
        }

        var value = await _settings.ReadSettingAsync(key);
        return value != null && Convert.ToBoolean(value);
    }

    private void SaveBetterGiToggle(bool value, string key)
    {
        if (_loadingBetterGi || _settings is null)
        {
            return;
        }

        _ = _settings.SaveSettingAsync(key, value);
    }

    private async void OnBetterGiDelayLostFocus(object sender, RoutedEventArgs e)
    {
        if (_settings is null)
        {
            return;
        }

        if (!double.TryParse(BetterGiDelayBox.Text, NumberStyles.Float, CultureInfo.InvariantCulture,
                out var seconds))
        {
            seconds = 0;
        }

        seconds = Math.Clamp(seconds, 0, BetterGiIntegration.MaxDelay.TotalSeconds);
        BetterGiDelayBox.Text = seconds.ToString("0.#", CultureInfo.InvariantCulture);
        try
        {
            await _settings.SaveSettingAsync(BetterGiIntegration.DelayKey, seconds);
        }
        catch
        {
        }
    }

    private void OnOpenDataDirClick(object sender, RoutedEventArgs e)
    {
        OpenDirectory(AppPaths.RootDir);
    }

    private void OnOpenPluginDirClick(object sender, RoutedEventArgs e)
    {
        OpenDirectory(PluginConfigStore.MainPluginDirectory);
    }

    private static void OpenDirectory(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
        }
        catch
        {
        }
    }
}
