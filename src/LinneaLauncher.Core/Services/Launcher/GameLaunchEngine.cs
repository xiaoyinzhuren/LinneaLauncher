/*
Headless launch pipeline for LinneaLauncher, derived from the local edition of
FufuLauncher (MIT). Keeps the original order of checks: game path -> exe ->
plugin injection prerequisites -> trust gate -> elevated injection or normal
launch -> wait for the game process.
*/

using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using FufuLauncher.Contracts.Services;
using FufuLauncher.Helpers;
using FufuLauncher.Services.CodeSigning;

namespace FufuLauncher.Services;

public sealed record GameLaunchOutcome(
    bool Started,
    bool UsedInjection,
    int ProcessId,
    string ErrorMessage,
    string DetailLog);

public sealed class GameLaunchEngine
{
    public const string GamePathKey = "GameInstallationPath";
    public const string UseInjectionKey = "UseInjection";
    public const string InjectionModuleKey = "InjectionModule";
    private const string LogModule = "GameLaunchEngine";

    private readonly ILocalSettingsService _settings;
    private readonly CodeSigningTrustService _trustService = new();

    public GameLaunchEngine(ILocalSettingsService settings)
    {
        _settings = settings;
    }

    public string ReadSavedGamePath()
    {
        try
        {
            var value = _settings.ReadSettingAsync(GamePathKey).GetAwaiter().GetResult();
            return (value?.ToString() ?? string.Empty).Trim('"').Trim();
        }
        catch
        {
            return string.Empty;
        }
    }

    public async Task SaveGamePathAsync(string path)
    {
        await _settings.SaveSettingAsync(GamePathKey, (path ?? string.Empty).Trim('"').Trim());
    }

    public async Task<bool> GetUseInjectionAsync()
    {
        var stored = await _settings.ReadSettingAsync(UseInjectionKey);
        return stored == null || PluginInjectionResolver.ParseBoolSetting(stored.ToString());
    }

    public async Task<List<string>> GetExpectedProcessNamesAsync()
    {
        var exeNames = await GameExeManager.GetExeNamesAsync();
        return exeNames.Select(Path.GetFileNameWithoutExtension)
            .Where(name => !string.IsNullOrEmpty(name))
            .Select(name => name!)
            .ToList();
    }

    public async Task<GameLaunchOutcome> LaunchAsync(string gamePath, string arguments, bool enablePlugin,
        CancellationToken cancellationToken = default)
    {
        var log = new StringBuilder();
        void Log(string line)
        {
            log.AppendLine(line);
            DebugLog.Info(LogModule, line);
        }

        try
        {
            gamePath = (gamePath ?? string.Empty).Trim('"').Trim();
            if (string.IsNullOrEmpty(gamePath) || !Directory.Exists(gamePath))
            {
                return Fail("游戏目录不存在，请检查游戏路径。", log);
            }

            var exeNames = await GameExeManager.GetExeNamesAsync();
            var processNames = exeNames.Select(Path.GetFileNameWithoutExtension).ToList();
            var foundExes = exeNames.Where(name => File.Exists(Path.Combine(gamePath, name))).ToList();
            if (foundExes.Count == 0)
            {
                return Fail($"在游戏目录中找不到启动程序（需要 {string.Join(" / ", exeNames)}）。", log);
            }

            if (foundExes.Count > 1 && exeNames.Count > 1)
            {
                return Fail("游戏目录中同时存在多个启动程序，无法判断要启动哪一个。", log);
            }

            var gameExePath = Path.Combine(gamePath, foundExes[0]);
            Log($"[Launch] Game executable: {gameExePath}");

            cancellationToken.ThrowIfCancellationRequested();

            var useInjection = false;
            var targetDllPath = string.Empty;
            string? blockMessage = null;

            if (enablePlugin && await GetUseInjectionAsync() && File.Exists(Path.Combine(AppContext.BaseDirectory, "Launcher.dll")))
            {
                var isLiteMode = await ReadIsLightweightModeAsync();
                targetDllPath = PluginInjectionResolver.ResolvePrimaryDllPath(
                    LightweightPluginService.PluginsDir, isLiteMode, null, PluginGameVersionGuard.IsPluginUsable);

                if (!string.IsNullOrEmpty(targetDllPath) && File.Exists(targetDllPath))
                {
                    foreach (var quarantined in PluginInjectionGuard.QuarantineRootStrayFiles())
                    {
                        Log($"[Launch] Quarantined stray file in plugin root: {quarantined}");
                    }

                    var conflicts = PluginInjectionGuard.FindDuplicateDllNames(PluginConflictSettings.Read());
                    if (conflicts.Count > 0)
                    {
                        Log($"[Launch] Duplicate plugin DLL names found: {conflicts.Count}");
                        blockMessage = PluginInjectionGuard.BuildConflictReport(conflicts);
                    }
                    else
                    {
                        var decision = new ModTrustGate(_trustService).EvaluateForLoading(targetDllPath);
                        Log($"[Launch] Trust check: mode={decision.Mode}, status={decision.Result.Status}, allowed={decision.Allowed}");
                        if (!decision.Allowed)
                        {
                            blockMessage = string.Format("ModTrust_BlockedMsg".GetLocalized(), decision.Reason);
                        }
                        else
                        {
                            useInjection = true;
                        }
                    }
                }
            }
            else if (enablePlugin)
            {
                Log("[Launch] Injection prerequisites missing (Launcher.dll or plugin disabled); using normal launch");
            }

            if (!string.IsNullOrEmpty(blockMessage))
            {
                return Fail(blockMessage, log);
            }

            bool started;
            if (useInjection)
            {
                Log($"[Launch] Elevated injection with '{targetDllPath}'");
                var elevated = await LaunchViaElevatedProcessAsync(gameExePath, arguments, cancellationToken, Log);
                started = elevated.Started;
                if (!started)
                {
                    return Fail(elevated.Failure ?? "注入启动失败：提权被取消或注入模块返回错误。", log);
                }
            }
            else
            {
                started = StartNormally(gameExePath, gamePath, arguments, Log);
                if (!started)
                {
                    return Fail("启动游戏失败：无法创建游戏进程。", log);
                }
            }

            if (cancellationToken.IsCancellationRequested)
            {
                KillGameProcesses(processNames, gamePath, Log);
                return Fail("启动已取消。", log);
            }

            Log("[Launch] Waiting for game process");
            var pid = await WaitForGameProcessAsync(processNames, TimeSpan.FromSeconds(60), cancellationToken);
            if (pid <= 0)
            {
                KillGameProcesses(processNames, gamePath, Log);
                return Fail("等待游戏进程超时，请确认游戏能正常启动。", log);
            }

            Log($"[Launch] Game process found, PID {pid}");

            // BetterGI 联动（可选）：游戏起来后按设置的延迟后台唤起 bettergi://start，不阻塞启动结果。
            _ = Task.Run(async () =>
            {
                try
                {
                    await BetterGiIntegration.LaunchAsync(_settings).ConfigureAwait(false);
                }
                catch
                {
                }
            });

            return new GameLaunchOutcome(true, useInjection, pid, string.Empty, log.ToString());
        }
        catch (OperationCanceledException)
        {
            return Fail("启动已取消。", log);
        }
        catch (Exception ex)
        {
            DebugLog.Error(LogModule, "[Launch] Unhandled exception", ex);
            return Fail("启动失败：" + ex.Message, log);
        }
    }

    public int FindRunningGameProcess(out string? exePath)
    {
        exePath = null;
        try
        {
            var names = GetExpectedProcessNamesAsync().GetAwaiter().GetResult();
            foreach (var name in names)
            {
                foreach (var process in Process.GetProcessesByName(name))
                {
                    exePath ??= SafeGetPath(process);
                    return process.Id;
                }
            }
        }
        catch
        {
        }

        return 0;
    }

    public bool EndGame(string gamePath, out string message)
    {
        var names = GetExpectedProcessNamesAsync().GetAwaiter().GetResult();
        var killed = KillGameProcesses(names, (gamePath ?? string.Empty).Trim('"').Trim(), null);
        message = killed > 0 ? "游戏已退出。" : "当前没有运行中的游戏。";
        if (killed > 0)
        {
            // 退出游戏时按设置联动关闭 BetterGI（后台执行，不阻塞界面）。
            _ = Task.Run(async () =>
            {
                try
                {
                    await BetterGiIntegration.StopAsync(_settings).ConfigureAwait(false);
                }
                catch
                {
                }
            });
        }

        return killed > 0;
    }

    private async Task<bool> ReadIsLightweightModeAsync()
    {
        try
        {
            var value = await _settings.ReadSettingAsync(LightweightPluginService.SettingKey);
            return PluginInjectionResolver.ParseBoolSetting(value?.ToString());
        }
        catch
        {
            return false;
        }
    }

    private static bool StartNormally(string gameExePath, string gamePath, string arguments, Action<string> log)
    {
        try
        {
            log("[Launch] Starting game normally");
            Process.Start(new ProcessStartInfo
            {
                FileName = gameExePath,
                Arguments = arguments ?? string.Empty,
                WorkingDirectory = gamePath,
                UseShellExecute = true
            });
            return true;
        }
        catch (Exception ex)
        {
            log("[Launch] Normal start failed: " + ex.Message);
            return false;
        }
    }

    private async Task<(bool Started, string? Failure)> LaunchViaElevatedProcessAsync(
        string gameExePath, string arguments, CancellationToken cancellationToken, Action<string> log)
    {
        try
        {
            var currentExe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(currentExe))
            {
                return (false, "找不到启动器自身的可执行文件路径。");
            }

            var launchArgs = $"--elevated-inject {QuoteArgument(gameExePath)} --";
            if (!string.IsNullOrWhiteSpace(arguments))
            {
                launchArgs += " " + arguments;
            }

            var psi = new ProcessStartInfo
            {
                FileName = currentExe,
                Arguments = launchArgs,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = Path.GetDirectoryName(currentExe) ?? AppContext.BaseDirectory
            };

            ElevatedInjectionResultFile.Clear();
            using var process = Process.Start(psi);
            if (process == null)
            {
                return (false, "无法启动提权注入进程。");
            }

            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    if (!process.HasExited) process.Kill();
                }
                catch
                {
                }

                throw;
            }

            log($"[Launch] Elevated injection exited with code {process.ExitCode}");
            if (process.ExitCode == 0)
            {
                return (true, null);
            }

            var failure = ElevatedInjectionResultFile.Consume();
            return (false, failure ?? $"提权注入进程异常退出（代码 {process.ExitCode}）。");
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            return (false, "已取消管理员授权，无法进行插件注入启动。");
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return (false, "提权注入失败：" + ex.Message);
        }
    }

    internal static async Task<int> WaitForGameProcessAsync(IEnumerable<string> processNames,
        TimeSpan timeout, CancellationToken cancellationToken)
    {
        var names = processNames.ToList();
        var started = Stopwatch.StartNew();
        while (started.Elapsed < timeout)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var name in names)
            {
                var processes = Process.GetProcessesByName(name);
                if (processes.Length > 0)
                {
                    try
                    {
                        await Task.Delay(1200, cancellationToken).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                    }

                    return processes[0].Id;
                }
            }

            await Task.Delay(700, cancellationToken).ConfigureAwait(false);
        }

        return 0;
    }

    internal static int KillGameProcesses(IEnumerable<string> processNames, string gamePath, Action<string>? log)
    {
        var killed = 0;
        try
        {
            foreach (var name in processNames)
            {
                foreach (var process in Process.GetProcessesByName(name))
                {
                    try
                    {
                        if (process.HasExited) continue;
                        if (!string.IsNullOrEmpty(gamePath))
                        {
                            var path = SafeGetPath(process);
                            if (!string.IsNullOrEmpty(path) &&
                                !path.StartsWith(gamePath, StringComparison.OrdinalIgnoreCase))
                            {
                                continue;
                            }
                        }

                        process.Kill(true);
                        killed++;
                        log?.Invoke($"[Launch] Terminated game process {process.ProcessName} (PID {process.Id})");
                    }
                    catch
                    {
                    }
                }
            }
        }
        catch (Exception ex)
        {
            log?.Invoke("[Launch] Failed to terminate game processes: " + ex.Message);
        }

        return killed;
    }

    private static string? SafeGetPath(Process process)
    {
        try
        {
            return process.MainModule?.FileName;
        }
        catch
        {
            return null;
        }
    }

    internal static string QuoteArgument(string argument)
    {
        if (string.IsNullOrEmpty(argument)) return "\"\"";
        if (!argument.Contains(' ') && !argument.Contains('\t') && !argument.Contains('\n') &&
            !argument.Contains('\v') && !argument.Contains('"'))
        {
            return argument;
        }

        var sb = new StringBuilder();
        sb.Append('"');
        for (var i = 0; i < argument.Length; i++)
        {
            var backslashes = 0;
            while (i < argument.Length && argument[i] == '\\')
            {
                backslashes++;
                i++;
            }

            if (i == argument.Length)
            {
                sb.Append('\\', backslashes * 2);
                break;
            }

            if (argument[i] == '"')
            {
                sb.Append('\\', backslashes * 2 + 1);
                sb.Append('"');
            }
            else
            {
                sb.Append('\\', backslashes);
                sb.Append(argument[i]);
            }
        }

        sb.Append('"');
        return sb.ToString();
    }

    private static GameLaunchOutcome Fail(string message, StringBuilder log) =>
        new(false, false, 0, message, log.ToString());
}
