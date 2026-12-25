using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace LinneaLauncher.Controls;

public sealed partial class PillToggle : UserControl
{
    public static readonly DependencyProperty IsOnProperty =
        DependencyProperty.Register(nameof(IsOn), typeof(bool), typeof(PillToggle),
            new PropertyMetadata(false, OnIsOnChanged));

    private static readonly SolidColorBrush OnBrush = new(Windows.UI.Color.FromArgb(0xFF, 0xE3, 0x84, 0x88));
    private static readonly SolidColorBrush OffBrush = new(Windows.UI.Color.FromArgb(0xFF, 0xE9, 0xDA, 0xD8));

    private bool _pressed;

    public PillToggle()
    {
        InitializeComponent();
        IsTabStop = true;
        KeyDown += OnKeyDown;
        ApplyVisual();
    }

    public bool IsOn
    {
        get => (bool)GetValue(IsOnProperty);
        set => SetValue(IsOnProperty, value);
    }

    public event EventHandler? Toggled;

    protected override AutomationPeer OnCreateAutomationPeer() => new PillToggleAutomationPeer(this);

    private static void OnIsOnChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var toggle = (PillToggle)d;
        toggle.ApplyVisual();
        toggle.Toggled?.Invoke(toggle, EventArgs.Empty);
    }

    private void ApplyVisual()
    {
        if (Track is null || Thumb is null)
        {
            return;
        }

        Track.Background = IsOn ? OnBrush : OffBrush;
        Thumb.HorizontalAlignment = IsOn ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        Thumb.Margin = IsOn ? new Thickness(0, 0, 3, 0) : new Thickness(3, 0, 0, 0);
    }

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(HitArea);
        if (e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Mouse && !point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        _pressed = true;
        HitArea.CapturePointer(e.Pointer);
    }

    private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_pressed)
        {
            return;
        }

        _pressed = false;
        HitArea.ReleasePointerCapture(e.Pointer);

        var point = e.GetCurrentPoint(HitArea);
        if (point.Position.X >= 0 && point.Position.X <= HitArea.ActualWidth &&
            point.Position.Y >= 0 && point.Position.Y <= HitArea.ActualHeight)
        {
            IsOn = !IsOn;
        }

        e.Handled = true;
    }

    private void OnPointerCaptureLost(object sender, PointerRoutedEventArgs e)
    {
        _pressed = false;
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is Windows.System.VirtualKey.Space or Windows.System.VirtualKey.Enter)
        {
            IsOn = !IsOn;
            e.Handled = true;
        }
    }
}

public sealed class PillToggleAutomationPeer : FrameworkElementAutomationPeer, IToggleProvider
{
    private readonly PillToggle _owner;

    public PillToggleAutomationPeer(PillToggle owner) : base(owner)
    {
        _owner = owner;
    }

    public ToggleState ToggleState => _owner.IsOn ? ToggleState.On : ToggleState.Off;

    public void Toggle()
    {
        _owner.IsOn = !_owner.IsOn;
    }

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.CheckBox;

    protected override object GetPatternCore(PatternInterface patternInterface)
    {
        return patternInterface == PatternInterface.Toggle ? this : base.GetPatternCore(patternInterface);
    }

    protected override string GetNameCore()
    {
        var name = AutomationProperties.GetName(_owner);
        return string.IsNullOrEmpty(name) ? base.GetNameCore() : name;
    }
}
