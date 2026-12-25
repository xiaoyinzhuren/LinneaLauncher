/*
Elevated injection entry point, ported from FufuLauncher.Program.RunElevatedInjection
(MIT). Invoked as: LinneaLauncher.exe --elevated-inject <gameExe> -- <gameArgs...>
*/

using System.Diagnostics;
using FufuLauncher.Helpers;
using FufuLauncher.Services.CodeSigning;

namespace FufuLauncher.Services;

public static class ElevatedInjectionRunner
{
    public static int Run(string[] args)
    {
        try
        {
            if (args.Length < 2)
            {
                return 1;
            }

            var gameExePath = args[1];
            var separatorIndex = Array.IndexOf(args, "--", 2);
            if (separatorIndex < 0)
            {
                return 1;
            }

            var launcher = new LauncherService();
            string dllPath;
            string commandLineArgs;

            if (separatorIndex == -1)
            {
                // Legacy form: --elevated-inject <game> <dll> <pid> <args>
                return 1;
            }

            foreach (var quarantined in PluginInjectionGuard.QuarantineRootStrayFiles())
            {
                DebugLog.Info("ElevatedInjection", $"Renamed leftover file in plugin root: {quarantined}");
            }

            var conflicts = PluginInjectionGuard.FindDuplicateDllNames(PluginConflictSettings.Read());
            if (conflicts.Count > 0)
            {
                ElevatedInjectionResultFile.Write(PluginInjectionGuard.BuildConflictReport(conflicts));
                return 4;
            }

            dllPath = ResolveInjectDllPath(launcher);
            if (string.IsNullOrEmpty(dllPath))
            {
                ElevatedInjectionResultFile.Write("找不到可用的插件 DLL，已取消注入启动。");
                return 2;
            }

            commandLineArgs = string.Join(" ", args.Skip(separatorIndex + 1)
                .Select(GameLaunchEngine.QuoteArgument));

            try
            {
                var decision = new ModTrustGate(new CodeSigningTrustService()).EvaluateForLoading(dllPath);
                if (!decision.Allowed)
                {
                    ElevatedInjectionResultFile.Write(
                        string.Format("ModTrust_BlockedMsg".GetLocalized(), decision.Reason));
                    return 3;
                }
            }
            catch (Exception ex)
            {
                DebugLog.Info("ElevatedInjection", $"Pre-injection trust check failed: {ex.Message}");
                ElevatedInjectionResultFile.Write("插件信任检查失败：" + ex.Message);
                return 3;
            }

            var result = launcher.LaunchGameAndInject(gameExePath, dllPath, commandLineArgs, out var errorMessage, out _);
            if (result != 0)
            {
                var failure = string.IsNullOrWhiteSpace(errorMessage)
                    ? $"注入模块返回错误代码 {result}。"
                    : $"注入失败：{errorMessage}（代码 {result}）";
                ElevatedInjectionResultFile.Write(failure);
                return 1;
            }

            return 0;
        }
        catch (Exception ex)
        {
            DebugLog.Error("ElevatedInjection", "Elevated injection failed", ex);
            ElevatedInjectionResultFile.Write("注入启动异常：" + ex.Message);
            return 1;
        }
    }

    private static string ResolveInjectDllPath(LauncherService launcher)
    {
        var isLightweightMode = ReadIsLightweightMode();
        return PluginInjectionResolver.ResolvePrimaryDllPath(
            LightweightPluginService.PluginsDir,
            isLightweightMode,
            launcher.GetDefaultDllPath(),
            PluginGameVersionGuard.IsPluginUsable);
    }

    private static bool ReadIsLightweightMode()
    {
        try
        {
            var repository = new Data.Repositories.LocalSettingsRepository();
            var (success, found, value) = repository.TryGetSettingAsync(LightweightPluginService.SettingKey)
                .GetAwaiter().GetResult();
            return success && found && PluginInjectionResolver.ParseBoolSetting(value);
        }
        catch (Exception ex)
        {
            DebugLog.Info("ElevatedInjection", $"Failed to read lightweight mode setting: {ex.Message}");
            return false;
        }
    }
}
