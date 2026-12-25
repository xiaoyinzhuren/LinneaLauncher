using LinneaLauncher.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace LinneaLauncher.Views;

public sealed partial class LaunchPage : UserControl
{
    private static readonly Dictionary<string, string> PresetArguments = new()
    {
        ["fullscreen"] = "-screen-fullscreen 1",
        ["borderless"] = "-popupwindow",
        ["1920x1080"] = "-screen-fullscreen 0 -screen-width 1920 -screen-height 1080",
        ["1280x720"] = "-screen-fullscreen 0 -screen-width 1280 -screen-height 720",
        ["default"] = ""
    };

    public LaunchViewModel ViewModel { get; }

    public LaunchPage()
    {
        ViewModel = App.ViewModel.Launch;
        InitializeComponent();
        Loaded += (_, _) => SyncChipsFromArguments();
        ViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LaunchViewModel.LaunchArguments))
            {
                SyncChipsFromArguments();
            }
        };
    }

    /// <summary>Reflects the persisted launch arguments back onto the preset chips.</summary>
    private void SyncChipsFromArguments()
    {
        var args = ViewModel.LaunchArguments ?? string.Empty;
        var matched = PresetArguments.FirstOrDefault(kv =>
            string.Equals(kv.Value, args, StringComparison.Ordinal)).Key;
        foreach (var chip in new[] { ChipFullscreen, ChipBorderless, Chip1920, Chip1280, ChipDefault })
        {
            chip.IsChecked = matched != null &&
                             string.Equals(chip.Tag as string, matched, StringComparison.Ordinal);
        }
    }

    private void OnPresetClick(object sender, RoutedEventArgs e)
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

        ApplyPreset(key);
    }

    private void ApplyPreset(string key)
    {
        var chips = new[] { ChipFullscreen, ChipBorderless, Chip1920, Chip1280, ChipDefault };
        foreach (var chip in chips)
        {
            chip.IsChecked = string.Equals(chip.Tag as string, key, StringComparison.Ordinal);
        }

        if (PresetArguments.TryGetValue(key, out var arguments))
        {
            ViewModel.LaunchArguments = arguments;
        }
    }

    private async void OnBrowseClick(object sender, RoutedEventArgs e)
    {
        var path = await App.FilePicker.PickExecutableAsync();
        if (!string.IsNullOrWhiteSpace(path))
        {
            ViewModel.GamePath = path;
        }
    }

    private void OnFpsBeforeTextChanging(TextBox sender, TextBoxBeforeTextChangingEventArgs args)
    {
        var text = args.NewText ?? string.Empty;
        if (text.Length > 3)
        {
            args.Cancel = true;
            return;
        }

        foreach (var ch in text)
        {
            if (ch is < '0' or > '9')
            {
                args.Cancel = true;
                return;
            }
        }
    }

    private void OnFpsLostFocus(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(FpsBox.Text, out var value) || value < 1)
        {
            value = 60;
        }
        else if (value > 999)
        {
            value = 999;
        }

        FpsBox.Text = value.ToString();
        ViewModel.TargetFps = FpsBox.Text;
    }

    private async void OnLaunchClick(object sender, RoutedEventArgs e)
    {
        // Read the box directly so a value typed/programmatically set without a
        // focus change is still used (x:Bind TwoWay for TextBox updates on LostFocus).
        var path = (GamePathBox.Text ?? string.Empty).Trim();
        if (ViewModel.GamePath != path)
        {
            ViewModel.GamePath = path;
        }

        var result = await App.LaunchService.LaunchAsync(path, ViewModel.LaunchArguments);
        ViewModel.IsRunning = result.Running;
        ViewModel.StatusLine = result.StatusLine;
        ViewModel.StatusDetail = result.StatusDetail;
    }
}
