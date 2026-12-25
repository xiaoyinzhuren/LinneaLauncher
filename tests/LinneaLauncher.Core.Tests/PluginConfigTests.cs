using System.Runtime.CompilerServices;
using System.Text;
using FufuLauncher.Helpers;
using FufuLauncher.Models;
using FufuLauncher.Services;
using Xunit;

namespace LinneaLauncher.Core.Tests;

internal static class TestEnvironment
{
    // Redirect FufuLauncher.Local (and the Preview profile) to a temp folder before
    // any FufuLauncher type reads AppPaths (static ctor picks LocalProfile.Root).
    [ModuleInitializer]
    internal static void Init()
    {
        var home = Path.Combine(Path.GetTempPath(), "linnea-core-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(home);
        Environment.SetEnvironmentVariable("FUFU_TEST_RECT", "1");
        Environment.SetEnvironmentVariable("FUFU_TEST_PROFILE_HOME", home);
    }
}

public class PluginConfigTests
{
    private static string ShippedDefaultPath =>
        Path.Combine(AppContext.BaseDirectory, "LocalFiles", "config.ini");

    private static async Task<(PluginConfiguration Config, string Path)> LoadTempCopyAsync()
    {
        var temp = Path.Combine(Path.GetTempPath(), "linnea-plugin-" + Guid.NewGuid().ToString("N"), "config.ini");
        Directory.CreateDirectory(Path.GetDirectoryName(temp)!);
        File.Copy(ShippedDefaultPath, temp);
        var config = await PluginConfiguration.LoadAsync(temp, CancellationToken.None);
        return (config, temp);
    }

    [Fact]
    public void Shipped_config_exposes_all_66_options()
    {
        Assert.True(File.Exists(ShippedDefaultPath), "shipped default config missing: " + ShippedDefaultPath);
        var config = PluginConfiguration.LoadAsync(ShippedDefaultPath, CancellationToken.None).GetAwaiter().GetResult();

        Assert.Equal(66, config.Options.Count);
        Assert.Equal(45, config.Options.Count(o => o.Kind == PluginConfigValueKind.Boolean));
        Assert.Equal(7, config.Options.Count(o => o.Kind == PluginConfigValueKind.Key));
        Assert.Equal(14, config.Options.Count(o =>
            o.Kind is PluginConfigValueKind.Integer or PluginConfigValueKind.Number or PluginConfigValueKind.Text));
        Assert.Equal("1.7.2", config.GeneralInfo["Version"]);
    }

    [Fact]
    public async Task Changing_values_saves_only_the_modified_option()
    {
        var (config, path) = await LoadTempCopyAsync();

        var fpsUnlock = config.Options.Single(o => o.SectionName == "FpsUnlock");
        var targetFps = config.Options.Single(o => o.SectionName == "TargetFps");
        var title = config.Options.Single(o => o.SectionName == "CustomTitleText");
        Assert.True(fpsUnlock.BooleanValue);
        Assert.Equal("120", targetFps.Value);

        fpsUnlock.BooleanValue = false;
        targetFps.Value = "90";
        title.Value = "Linnea";
        await config.SaveAsync(path);

        var saved = await File.ReadAllTextAsync(path, Encoding.UTF8);
        var reloaded = await PluginConfiguration.LoadAsync(path, CancellationToken.None);

        Assert.False(reloaded.Options.Single(o => o.SectionName == "FpsUnlock").BooleanValue);
        Assert.Equal("90", reloaded.Options.Single(o => o.SectionName == "TargetFps").Value);
        Assert.Equal("Linnea", reloaded.Options.Single(o => o.SectionName == "CustomTitleText").Value);

        // comments / help lines stay in place, only the Value lines changed
        Assert.Contains("help = Assets/HelpGifs/ResinSkip.gif", saved);
        Assert.Contains("12月25日构建版本 游戏7.3 (源码 83aa338)", saved);
    }

    [Fact]
    public async Task Saved_file_keeps_line_count_and_section_order()
    {
        var (config, path) = await LoadTempCopyAsync();
        var before = (await File.ReadAllTextAsync(path, Encoding.UTF8))
            .Replace("\r\n", "\n").Split('\n');
        config.Options.Single(o => o.SectionName == "VSync").BooleanValue = false;
        await config.SaveAsync(path);
        var after = (await File.ReadAllTextAsync(path, Encoding.UTF8))
            .Replace("\r\n", "\n").Split('\n');

        Assert.Equal(before.Length, after.Length);
        Assert.Equal(before.Select(l => l.Split('=')[0]),
            after.Select(l => l.Split('=')[0]));
    }

    [Fact]
    public void ParseBoolSetting_handles_common_spellings()
    {
        Assert.True(PluginInjectionResolver.ParseBoolSetting("1"));
        Assert.True(PluginInjectionResolver.ParseBoolSetting("true"));
        Assert.False(PluginInjectionResolver.ParseBoolSetting("0"));
        Assert.False(PluginInjectionResolver.ParseBoolSetting("false"));
        Assert.False(PluginInjectionResolver.ParseBoolSetting("garbage"));
        Assert.True(PluginInjectionResolver.ParseBoolSetting("garbage", defaultValue: true));
    }

    [Fact]
    public void Fps_config_exposes_expected_options()
    {
        var fpsPath = Path.Combine(AppContext.BaseDirectory, "LocalFiles", "fps-config.ini");
        Assert.True(File.Exists(fpsPath), "shipped fps config missing: " + fpsPath);
        var config = PluginConfiguration.LoadAsync(fpsPath, CancellationToken.None).GetAwaiter().GetResult();

        Assert.Equal(10, config.Options.Count);
        Assert.Equal(6, config.Options.Count(o => o.Kind == PluginConfigValueKind.Boolean));
        Assert.Equal(1, config.Options.Count(o => o.Kind == PluginConfigValueKind.Key));
        Assert.Equal(3, config.Options.Count(o => o.Kind == PluginConfigValueKind.Text));
        Assert.Equal("1.0.0", config.GeneralInfo["Version"]);
        Assert.Equal("FPS.dll", config.GeneralInfo["File"]);
        Assert.Contains(config.Options, o => o.SectionName == "OverlayX" && o.Value == "460.0");
    }

    [Fact]
    public void Key_catalog_is_populated_for_key_options()
    {
        Assert.NotEmpty(VirtualKeyCatalog.Keys);
        Assert.Contains(VirtualKeyCatalog.Keys, k => k.KeyCode == 122); // F11 = config reload key
    }
}
