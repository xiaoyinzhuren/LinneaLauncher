/*
Plugin INI store on top of the ported FufuLauncher plugin configuration model
(MIT). Round-trips the files, preserving encoding, line endings and comments.
Covers both the main function plugin (Plugins\FuFuPlugin) and the FPS display
plugin (Plugins\FPS).
*/

using FufuLauncher.Helpers;
using FufuLauncher.Models;

namespace FufuLauncher.Services;

public sealed class PluginConfigStore
{
    // ---- main plugin: Plugins\FuFuPlugin\config.ini ----
    public static string MainPluginDirectory => Path.Combine(AppContext.BaseDirectory, "Plugins", "FuFuPlugin");

    public static string MainPluginConfigPath => Path.Combine(MainPluginDirectory, "config.ini");

    public static string MainPluginDllPath => Path.Combine(MainPluginDirectory, "FufuLauncher.UnlockerIsland.dll");

    public static string ShippedDefaultConfigPath => LocalFiles.Resolve("config.ini");

    public bool ConfigExists => File.Exists(MainPluginConfigPath);

    public bool PluginExists => File.Exists(MainPluginDllPath);

    // ---- FPS display plugin: Plugins\FPS\config.ini ----
    public static string FpsPluginDirectory => Path.Combine(AppContext.BaseDirectory, "Plugins", "FPS");

    public static string FpsPluginConfigPath => Path.Combine(FpsPluginDirectory, "config.ini");

    public static string FpsPluginDllPath => Path.Combine(FpsPluginDirectory, "FPS.dll");

    public static string FpsShippedDefaultConfigPath => LocalFiles.Resolve("fps-config.ini");

    public bool FpsConfigExists => File.Exists(FpsPluginConfigPath);

    public bool FpsPluginExists => File.Exists(FpsPluginDllPath);

    public async Task<PluginConfiguration?> LoadAsync(CancellationToken cancellationToken = default)
    {
        await EnsureDefaultAsync(cancellationToken).ConfigureAwait(false);
        return await LoadFromAsync(MainPluginConfigPath, cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveAsync(PluginConfiguration configuration, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(MainPluginConfigPath))
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        await configuration.SaveAsync(MainPluginConfigPath).ConfigureAwait(false);
    }

    public async Task<PluginConfiguration?> LoadFpsAsync(CancellationToken cancellationToken = default)
    {
        await EnsureDefaultFpsAsync(cancellationToken).ConfigureAwait(false);
        return await LoadFromAsync(FpsPluginConfigPath, cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveFpsAsync(PluginConfiguration configuration, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(FpsPluginConfigPath))
        {
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        await configuration.SaveAsync(FpsPluginConfigPath).ConfigureAwait(false);
    }

    private static async Task<PluginConfiguration?> LoadFromAsync(string path, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return await PluginConfiguration.LoadAsync(path, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DebugLog.Info("PluginConfigStore", $"Failed to load plugin config '{path}': {ex.Message}");
            return null;
        }
    }

    /// <summary>Creates Plugins\FuFuPlugin\config.ini from the shipped default when missing.</summary>
    public async Task EnsureDefaultAsync(CancellationToken cancellationToken = default)
    {
        if (File.Exists(MainPluginConfigPath))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(MainPluginDirectory);
            var bytes = await File.ReadAllBytesAsync(ShippedDefaultConfigPath, cancellationToken).ConfigureAwait(false);
            await File.WriteAllBytesAsync(MainPluginConfigPath, bytes, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DebugLog.Info("PluginConfigStore", $"Failed to create default plugin config: {ex.Message}");
        }
    }

    /// <summary>Creates Plugins\FPS\config.ini from the shipped default when missing.</summary>
    public async Task EnsureDefaultFpsAsync(CancellationToken cancellationToken = default)
    {
        if (File.Exists(FpsPluginConfigPath))
        {
            return;
        }

        var source = FpsShippedDefaultConfigPath;
        if (!File.Exists(source))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(FpsPluginDirectory);
            var bytes = await File.ReadAllBytesAsync(source, cancellationToken).ConfigureAwait(false);
            await File.WriteAllBytesAsync(FpsPluginConfigPath, bytes, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            DebugLog.Info("PluginConfigStore", $"Failed to create default FPS plugin config: {ex.Message}");
        }
    }

    /// <summary>Restores the shipped default config (used by the "恢复默认" action).</summary>
    public Task<bool> RestoreDefaultsAsync(CancellationToken cancellationToken = default) =>
        RestoreConfigAsync(ShippedDefaultConfigPath, MainPluginDirectory, MainPluginConfigPath, cancellationToken);

    /// <summary>Restores the shipped default FPS plugin config.</summary>
    public Task<bool> RestoreFpsDefaultsAsync(CancellationToken cancellationToken = default) =>
        RestoreConfigAsync(FpsShippedDefaultConfigPath, FpsPluginDirectory, FpsPluginConfigPath, cancellationToken);

    private static async Task<bool> RestoreConfigAsync(string source, string directory, string destination,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(source))
        {
            return false;
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            Directory.CreateDirectory(directory);
            var temporary = destination + ".tmp";
            File.Copy(source, temporary, overwrite: true);
            File.Move(temporary, destination, overwrite: true);
            await Task.CompletedTask.ConfigureAwait(false);
            return true;
        }
        catch (Exception ex)
        {
            DebugLog.Info("PluginConfigStore", $"Failed to restore default plugin config '{destination}': {ex.Message}");
            return false;
        }
    }
}
