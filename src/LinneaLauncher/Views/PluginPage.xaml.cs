using System.Globalization;
using System.Numerics;
using FufuLauncher.Models;
using FufuLauncher.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using LinneaLauncher.Controls;

namespace LinneaLauncher.Views;

/// <summary>
/// One page for every plugin setting. Controls are generated from the INI
/// options (bool -> PillToggle, number/text -> TextBox, key -> ComboBox) and
/// every change is written back through <see cref="PluginConfiguration.SaveAsync"/>.
/// </summary>
public sealed partial class PluginPage : UserControl
{
    private static readonly (string Key, string Title)[] CategoryOrder =
    {
        ("frame", "帧率与画面"),
        ("view", "视角与镜头"),
        ("gameplay", "玩法与快捷"),
        ("dev", "DEV")
    };

    private static readonly Dictionary<string, string> SectionCategory = BuildCategoryMap();

    private PluginConfiguration? _config;
    private List<PluginConfigOption> _all = new();
    private string _current = "main";
    private string _filter = "all";
    private string _search = string.Empty;
    private bool _rebuilding;
    private readonly SemaphoreSlim _saveLock = new(1, 1);

    public PluginPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Reload on every entry: the launch page writes the same INI (quick toggles),
        // so an in-memory copy kept from an earlier visit would otherwise overwrite
        // those changes with stale values on the next edit.
        await ReloadAsync();
    }

    public async Task ReloadAsync(string? statusOverride = null)
    {
        if (_current == "fps")
        {
            _config = await App.PluginConfigs.LoadFpsAsync();
            if (_config == null)
            {
                _all = new List<PluginConfigOption>();
                StatusText.Text = "未找到帧率显示插件配置";
                Rebuild();
                return;
            }

            _all = _config.Options
                .Where(option => !string.Equals(option.SectionName, "General", StringComparison.OrdinalIgnoreCase))
                .ToList();

            Rebuild();
            var fpsHint = App.PluginConfigs.FpsPluginExists ? string.Empty : " · 未检测到 FPS.dll";
            StatusText.Text = statusOverride ?? $"帧率显示 · 共 {_all.Count} 项{fpsHint}";
            return;
        }

        _config = await App.PluginConfigs.LoadAsync();
        if (_config == null)
        {
            _all = new List<PluginConfigOption>();
            StatusText.Text = "未找到插件配置";
            Rebuild();
            return;
        }

        _all = _config.Options
            .Where(option => !string.Equals(option.SectionName, "General", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Rebuild();
        var dllHint = App.PluginConfigs.PluginExists ? string.Empty : " · 未检测到插件本体";
        StatusText.Text = statusOverride ?? $"共 {_all.Count} 项{dllHint}";
    }

    private void Rebuild()
    {
        _rebuilding = true;
        try
        {
            OptionsHost.Children.Clear();
            var visible = _all.Where(Matches).ToList();

            if (_current == "fps")
            {
                if (visible.Count > 0)
                {
                    OptionsHost.Children.Add(BuildGroupHeader("帧率显示（FPS）", visible.Count));
                    OptionsHost.Children.Add(BuildGroupCard(visible));
                }
            }
            else
            {
                foreach (var (key, title) in CategoryOrder)
                {
                    var items = visible.Where(option => CategoryOf(option.SectionName) == key).ToList();
                    if (items.Count == 0)
                    {
                        continue;
                    }

                    OptionsHost.Children.Add(BuildGroupHeader(title, items.Count));
                    OptionsHost.Children.Add(BuildGroupCard(items));
                }
            }

            if (visible.Count == 0)
            {
                OptionsHost.Children.Add(new TextBlock
                {
                    Text = _all.Count == 0 ? "没有读到任何插件选项。" : "没有匹配的选项，换个关键词试试。",
                    FontSize = 14,
                    Foreground = Brush("TextSecondaryBrush"),
                    Margin = new Thickness(8, 18, 0, 0)
                });
            }
        }
        finally
        {
            _rebuilding = false;
        }
    }

    private bool Matches(PluginConfigOption option)
    {
        if (_current != "fps" && _filter != "all" && CategoryOf(option.SectionName) != _filter)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(_search))
        {
            return true;
        }

        return TitleOf(option).Contains(_search, StringComparison.OrdinalIgnoreCase)
               || option.SectionName.Contains(_search, StringComparison.OrdinalIgnoreCase);
    }

    private UIElement BuildGroupHeader(string title, int count)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(6, 6, 0, 0)
        };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontFamily = BoldFont,
            FontSize = 18,
            Foreground = Brush("TextPrimaryBrush")
        });
        panel.Children.Add(new TextBlock
        {
            Text = $"{count} 项",
            FontSize = 12.5,
            Foreground = Brush("TextSecondaryBrush"),
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 3)
        });
        return panel;
    }

    private UIElement BuildGroupCard(List<PluginConfigOption> options)
    {
        var stack = new StackPanel();
        for (var i = 0; i < options.Count; i++)
        {
            var row = BuildRow(options[i], isLast: i == options.Count - 1);
            stack.Children.Add(row);
        }

        return new Border
        {
            Background = Brush("CardBrush"),
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(28, 6, 24, 6),
            Translation = new Vector3(0, 0, 4),
            Shadow = new ThemeShadow(),
            Child = stack
        };
    }

    private UIElement BuildRow(PluginConfigOption option, bool isLast)
    {
        var grid = new Grid
        {
            ColumnSpacing = 16,
            MinHeight = 56
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var left = new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 6)
        };
        left.Children.Add(new TextBlock
        {
            Text = TitleOf(option),
            FontFamily = BoldFont,
            FontSize = 15.5,
            TextWrapping = TextWrapping.Wrap,
            Foreground = Brush("TextPrimaryBrush")
        });
        if (!string.IsNullOrWhiteSpace(option.Description))
        {
            left.Children.Add(new TextBlock
            {
                Text = option.Description,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brush("TextSecondaryBrush")
            });
        }

        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        var control = BuildControl(option);
        control.HorizontalAlignment = HorizontalAlignment.Right;
        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);

        var host = new Border
        {
            Child = grid,
            BorderBrush = Brush("DividerBrush"),
            BorderThickness = new Thickness(0, 0, 0, isLast ? 0 : 1)
        };
        return host;
    }

    private FrameworkElement BuildControl(PluginConfigOption option)
    {
        switch (option.Kind)
        {
            case PluginConfigValueKind.Boolean:
            {
                var toggle = new PillToggle
                {
                    IsOn = option.BooleanValue,
                    Width = 54,
                    Height = 30
                };
                AutomationProperties.SetName(toggle, TitleOf(option));
                toggle.Toggled += (_, _) =>
                {
                    if (_rebuilding) return;
                    if (option.BooleanValue == toggle.IsOn) return;
                    option.BooleanValue = toggle.IsOn;
                    QueueSave();
                };
                return toggle;
            }
            case PluginConfigValueKind.Key:
            case PluginConfigValueKind.Enumeration:
            {
                var combo = new ComboBox
                {
                    MinWidth = 176,
                    MaxDropDownHeight = 320,
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                AutomationProperties.SetName(combo, TitleOf(option));
                var choices = option.Choices;
                var selected = -1;
                for (var i = 0; i < choices.Count; i++)
                {
                    combo.Items.Add(new ComboBoxItem { Content = choices[i].Label, Tag = choices[i].Value });
                    if (string.Equals(choices[i].Value, option.Value, StringComparison.Ordinal))
                    {
                        selected = i;
                    }
                }

                combo.SelectedIndex = selected;
                combo.SelectionChanged += (_, _) =>
                {
                    if (_rebuilding || combo.SelectedItem is not ComboBoxItem { Tag: string value }) return;
                    if (option.Value == value) return;
                    option.Value = value;
                    QueueSave();
                };
                return combo;
            }
            case PluginConfigValueKind.Integer:
            case PluginConfigValueKind.Number:
            {
                var box = new TextBox
                {
                    Style = (Style)Application.Current.Resources["InputTextBoxStyle"],
                    Width = 116,
                    Height = 40,
                    FontSize = 15,
                    Text = option.Value,
                    TextAlignment = TextAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center
                };
                AutomationProperties.SetName(box, TitleOf(option));
                box.LostFocus += (_, _) => ApplyNumberText(option, box);
                box.KeyDown += (_, e) =>
                {
                    if (e.Key == Windows.System.VirtualKey.Enter)
                    {
                        ApplyNumberText(option, box);
                    }
                };
                return box;
            }
            default:
            {
                var box = new TextBox
                {
                    Style = (Style)Application.Current.Resources["InputTextBoxStyle"],
                    Width = 220,
                    Height = 40,
                    FontSize = 14.5,
                    Text = option.Value,
                    VerticalAlignment = VerticalAlignment.Center
                };
                AutomationProperties.SetName(box, TitleOf(option));
                box.LostFocus += (_, _) => ApplyText(option, box);
                box.KeyDown += (_, e) =>
                {
                    if (e.Key == Windows.System.VirtualKey.Enter)
                    {
                        ApplyText(option, box);
                    }
                };
                return box;
            }
        }
    }

    private void ApplyNumberText(PluginConfigOption option, TextBox box)
    {
        if (_rebuilding) return;

        var text = (box.Text ?? string.Empty).Trim();
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            box.Text = option.Value;
            return;
        }

        // Section-specific sanity limits mirror the values the plugin accepts.
        switch (option.SectionName.ToLowerInvariant())
        {
            case "targetfps":
                value = Math.Clamp(value, 1, 999);
                break;
            case "renderscalevalue":
                value = Math.Clamp(value, 0.01, 1.0);
                break;
            case "cameraoffsetx":
                value = Math.Clamp(value, -5.0, 5.0);
                break;
            case "cameraoffsety":
                value = Math.Clamp(value, -1.5, 5.0);
                break;
            case "cameraoffsetz":
                value = Math.Clamp(value, -3.0, 5.0);
                break;
            case "cameramaxdistance":
                value = Math.Clamp(value, 1.0, 50.0);
                break;
            case "fovvalue":
                value = Math.Clamp(value, 30.0, 150.0);
                break;
        }

        var normalized = option.Kind == PluginConfigValueKind.Integer
            ? ((int)Math.Round(value)).ToString(CultureInfo.InvariantCulture)
            : value.ToString("0.##", CultureInfo.InvariantCulture);

        if (option.Value == normalized)
        {
            box.Text = option.Value;
            return;
        }

        option.Value = normalized;
        box.Text = normalized;
        QueueSave();
    }

    private void ApplyText(PluginConfigOption option, TextBox box)
    {
        if (_rebuilding) return;

        var text = (box.Text ?? string.Empty).Trim();
        if (option.Value == text) return;
        option.Value = text;
        box.Text = text;
        QueueSave();
    }

    // Persist immediately on every change (no debounce) so closing the app or
    // switching plugin views right after an edit never loses it.
    private void QueueSave()
    {
        _ = SaveNowAsync();
    }

    private async Task SaveNowAsync()
    {
        if (_config == null)
        {
            return;
        }

        await _saveLock.WaitAsync();
        try
        {
            if (_current == "fps")
            {
                await App.PluginConfigs.SaveFpsAsync(_config);
            }
            else
            {
                await _config.SaveAsync(PluginConfigStore.MainPluginConfigPath);
            }

            StatusText.Text = $"已保存 {DateTime.Now:HH:mm:ss} · 共 {_all.Count} 项";
            if (_current != "fps")
            {
                await App.ViewModel.Launch.RefreshPluginStateAsync();
            }
        }
        catch (Exception ex)
        {
            StatusText.Text = "保存失败：" + ex.Message;
        }
        finally
        {
            _saveLock.Release();
        }
    }

    private async void OnRestoreDefaultsClick(object sender, RoutedEventArgs e)
    {
        RestoreButton.IsEnabled = false;
        try
        {
            await SaveNowAsync();
            var restored = _current == "fps"
                ? await App.PluginConfigs.RestoreFpsDefaultsAsync()
                : await App.PluginConfigs.RestoreDefaultsAsync();
            await ReloadAsync(restored ? "已恢复默认配置" : "未能恢复默认配置");
            if (_current != "fps")
            {
                await App.ViewModel.Launch.RefreshPluginStateAsync();
            }
        }
        finally
        {
            RestoreButton.IsEnabled = true;
        }
    }

    private async void OnPluginSwitchClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton chip || chip.Tag is not string key)
        {
            return;
        }

        if (chip.IsChecked != true)
        {
            chip.IsChecked = true;
            return;
        }

        if (_current == key)
        {
            return;
        }

        // Flush any in-flight change of the current plugin before swapping configs.
        await SaveNowAsync();
        _current = key;
        PluginMainChip.IsChecked = key == "main";
        PluginFpsChip.IsChecked = key == "fps";
        FilterPanel.Visibility = key == "fps" ? Visibility.Collapsed : Visibility.Visible;
        _search = string.Empty;
        SearchBox.Text = string.Empty;
        await ReloadAsync();
    }

    private static string TitleOf(PluginConfigOption option) => option.SectionName switch
    {
        // The FPS plugin's overlay position sections carry only a Value (no Name key).
        "OverlayX" => "浮层 X 坐标（OverlayX）",
        "OverlayY" => "浮层 Y 坐标（OverlayY）",
        _ => option.DisplayName
    };

    private void OnFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton chip || chip.Tag is not string key)
        {
            return;
        }

        if (chip.IsChecked != true)
        {
            chip.IsChecked = true;
            return;
        }

        _filter = key;
        foreach (var other in new[] { ChipAll, ChipFrame, ChipView, ChipGameplay, ChipDev })
        {
            other.IsChecked = ReferenceEquals(other, chip);
        }

        Rebuild();
    }

    private async void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        _search = (SearchBox.Text ?? string.Empty).Trim();
        Rebuild();
        await Task.CompletedTask;
    }

    private static string CategoryOf(string section)
    {
        return SectionCategory.TryGetValue(section, out var category) ? category : "gameplay";
    }

    private static Dictionary<string, string> BuildCategoryMap()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        void Add(string category, params string[] sections)
        {
            foreach (var section in sections)
            {
                map[section] = category;
            }
        }

        Add("frame",
            "FpsUnlock", "TargetFps", "PreventDetectionPopup", "LowRenderScale", "RenderScaleValue", "VSync",
            "DisableFog", "HideGrass", "HideGrassIndiscriminate", "DisableUnderwaterMask", "EnableRainbowDamage",
            "RainbowDamageMode", "RainbowFixedColorIdx", "FovLimitCheck",
            // 7.3 plugin additions (v1.7.2 build): visual fixes / UI hiding live on the frame page.
            "EnableVolumetricCloud", "EnableTransparentJitter", "HideMainUI");
        Add("view",
            "FovUnlock", "FovValue", "DisableCameraSmooth", "DisableCameraBlend", "DisableCameraMove",
            "EnableCameraOffset", "CameraOffsetKey", "CameraOffsetX", "CameraOffsetY", "CameraOffsetZ",
            "EnableFreeCam", "FreeCamKey", "FreeCamLockKey", "FreeCamMoveSpeed", "FreeCamSprintMult",
            "FreeCamMouseSensitivity", "EnableCameraDistance", "CameraMaxDistance", "DisableCameraCollision");
        Add("gameplay",
            "TouchScreen", "DisableDamageText", "ResinItem000106", "ResinItem000201", "ResinItem107009",
            "ResinItem107012", "ResinItem220007", "EnablePaimonFollow", "EnableAntiCensor", "DisableCharFade",
            "RedirectCraft", "RemoveTeamAnim", "EnableDomainMap", "UseSystemCursor", "EnableCustomTitle",
            "CustomTitleText", "ToggleKey", "CraftKey", "HideQuestBanner", "HideUID", "HideProfileUID",
            "HideProfileBirthday", "ClockSpeedup", "AutoCook", "AutoExpedition", "AutoCookKey", "AutoExpeditionKey");
        Add("dev", "DEV", "DebugConsole", "DumpOffsets");

        return map;
    }

    private static FontFamily BoldFont => (FontFamily)Application.Current.Resources["FontBold"];

    private static Brush Brush(string key) => (Brush)Application.Current.Resources[key];
}
