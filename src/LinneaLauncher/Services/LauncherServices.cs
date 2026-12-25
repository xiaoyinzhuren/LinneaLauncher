using System.Diagnostics;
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
/// UI-phase stand-in for the real game launcher. Keeps the status card interactive
/// while the actual launch/injection backend is wired later.
/// </summary>
public sealed class MockLaunchService : ILaunchService
{
    public Task<LaunchResult> LaunchAsync(string gamePath, string arguments)
    {
        if (string.IsNullOrWhiteSpace(gamePath))
        {
            return Task.FromResult(new LaunchResult(false, "未运行", "请先选择游戏路径。"));
        }

        return Task.FromResult(new LaunchResult(true, "运行中 · PID 26260", "已发送启动请求（演示模式）。"));
    }

    public LaunchResult EndGame(bool isRunning)
    {
        return isRunning
            ? new LaunchResult(false, "未运行", "游戏已结束。")
            : new LaunchResult(false, "未运行", "当前没有运行中的游戏。");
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
            directory = Path.GetDirectoryName(gamePath);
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
