/*
BetterGI 联动：启动游戏后通过 bettergi://start 唤起 BetterGI；退出游戏时可选结束
BetterGI 进程。设置键与本地版 / 原版 FufuLauncher 保持一致：
  IsBetterGIIntegrationEnabled / BetterGIStartupDelaySeconds / IsBetterGICloseOnExitEnabled
*/

using System.Diagnostics;
using FufuLauncher.Contracts.Services;
using FufuLauncher.Helpers;

namespace FufuLauncher.Services;

public static class BetterGiIntegration
{
    public const string EnabledKey = "IsBetterGIIntegrationEnabled";
    public const string DelayKey = "BetterGIStartupDelaySeconds";
    public const string CloseOnExitKey = "IsBetterGICloseOnExitEnabled";
    public const string ProcessName = "BetterGI";
    public const string StartUri = "bettergi://start";
    public static readonly TimeSpan MaxDelay = TimeSpan.FromSeconds(60);

    public static async Task<bool> IsEnabledAsync(ILocalSettingsService settings)
    {
        var value = await settings.ReadSettingAsync(EnabledKey).ConfigureAwait(false);
        return value != null && Convert.ToBoolean(value);
    }

    public static async Task<double> ReadDelaySecondsAsync(ILocalSettingsService settings)
    {
        try
        {
            var value = await settings.ReadSettingAsync(DelayKey).ConfigureAwait(false);
            if (value == null) return 0;
            return double.TryParse(value.ToString(), out var seconds)
                ? Math.Clamp(seconds, 0, MaxDelay.TotalSeconds)
                : 0;
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>Applies BetterGI's documented minimum: 16:9 family, recommended 1920x1080.</summary>
    public static bool IsBetterGiFriendlyResolution(int width, int height) =>
        width > 0 && height > 0 && Math.Abs(width / (double)height - 16.0 / 9.0) < 0.02;

    public static async Task LaunchAsync(ILocalSettingsService settings, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await IsEnabledAsync(settings).ConfigureAwait(false))
            {
                return;
            }

            var delay = TimeSpan.FromSeconds(await ReadDelaySecondsAsync(settings).ConfigureAwait(false));
            if (delay > TimeSpan.Zero)
            {
                try
                {
                    await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    DebugLog.Info("BetterGiIntegration", "[BetterGI] launch cancelled while waiting delay");
                    return;
                }
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = StartUri,
                UseShellExecute = true,
                CreateNoWindow = true
            });
            DebugLog.Info("BetterGiIntegration", "[BetterGI] bettergi://start sent");
        }
        catch (Exception ex)
        {
            DebugLog.Info("BetterGiIntegration", $"[BetterGI] launch failed: {ex.Message}");
        }
    }

    public static async Task StopAsync(ILocalSettingsService settings)
    {
        try
        {
            if (!await IsEnabledAsync(settings).ConfigureAwait(false))
            {
                return;
            }

            var closeOnExit = await settings.ReadSettingAsync(CloseOnExitKey).ConfigureAwait(false);
            if (closeOnExit == null || !Convert.ToBoolean(closeOnExit))
            {
                return;
            }

            await StopProcessesAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DebugLog.Info("BetterGiIntegration", $"[BetterGI] stop failed: {ex.Message}");
        }
    }

    public static async Task StopProcessesAsync()
    {
        foreach (var process in Process.GetProcessesByName(ProcessName))
        {
            try
            {
                if (process.HasExited) continue;
                process.Kill();
                await process.WaitForExitAsync().ConfigureAwait(false);
                DebugLog.Info("BetterGiIntegration", $"[BetterGI] process terminated (PID {process.Id})");
            }
            catch (Exception ex)
            {
                DebugLog.Info("BetterGiIntegration", $"[BetterGI] failed to terminate process: {ex.Message}");
            }
        }
    }
}
