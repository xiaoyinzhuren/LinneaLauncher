using System.Diagnostics;
using FufuLauncher.Services;
using Microsoft.Windows.Storage.Pickers;

namespace LinneaLauncher.Services;

public sealed record LaunchResult(bool Running, string StatusLine, string StatusDetail);

public interface IFilePickerService
{
    Task<string?> PickExecutableAsync();
}

public interface ILaunchService
{
    Task<LaunchResult> LaunchAsync(string gamePath, string arguments);

    LaunchResult EndGame(bool isRunning);

    Task<string> OpenGameDirectoryAsync(string gamePath);
}

public sealed class FilePickerService : IFilePickerService
{
    public async Task<string?> PickExecutableAsync()
    {
        var window = App.MainWindow;
        if (window is null)
        {
            return null;
        }

        try
        {
            // Windows App SDK picker: parented directly by WindowId and supported
            // for unpackaged desktop apps (the legacy WinRT picker fails here).
            var picker = new FileOpenPicker(window.AppWindow.Id);
            picker.FileTypeFilter.Add(".exe");

            var result = await picker.PickSingleFileAsync();
            return result?.Path;
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>
/// Real launch backend: forwards to <see cref="GameLaunchEngine"/> (ported local
/// edition launch/injection pipeline) and keeps the status card in sync.
/// </summary>
public sealed class RealLaunchService : ILaunchService
{
    private readonly GameLaunchEngine _engine;

    public RealLaunchService(GameLaunchEngine engine)
    {
        _engine = engine;
    }

    public async Task<LaunchResult> LaunchAsync(string gamePath, string arguments)
    {
        try
        {
            var outcome = await _engine.LaunchAsync(gamePath, arguments, enablePlugin: true);
            if (!outcome.Started)
            {
                return new LaunchResult(false, "未运行", outcome.ErrorMessage);
            }

            await _engine.SaveGamePathAsync(gamePath);
            var detail = outcome.UsedInjection
                ? $"已通过插件注入启动 · PID {outcome.ProcessId}"
                : $"已启动游戏 · PID {outcome.ProcessId}";
            return new LaunchResult(true, $"运行中 · PID {outcome.ProcessId}", detail);
        }
        catch (Exception ex)
        {
            return new LaunchResult(false, "未运行", "启动失败：" + ex.Message);
        }
    }

    public LaunchResult EndGame(bool isRunning)
    {
        var result = _engine.EndGame("", out var message);
        return result
            ? new LaunchResult(false, "未运行", message)
            : new LaunchResult(isRunning, isRunning ? "运行中" : "未运行", message);
    }

    public Task<string> OpenGameDirectoryAsync(string gamePath)
    {
        if (string.IsNullOrWhiteSpace(gamePath))
        {
            return Task.FromResult("请先填写游戏路径。");
        }

        string? directory;
        try
        {
            directory = Directory.Exists(gamePath) ? gamePath : Path.GetDirectoryName(gamePath);
        }
        catch
        {
            directory = null;
        }

        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            return Task.FromResult("游戏目录不存在。");
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{directory}\"") { UseShellExecute = true });
            return Task.FromResult("已在资源管理器中打开游戏目录。");
        }
        catch
        {
            return Task.FromResult("打开游戏目录失败。");
        }
    }
}
