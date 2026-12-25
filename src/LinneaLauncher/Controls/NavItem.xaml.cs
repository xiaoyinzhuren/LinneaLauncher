using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace LinneaLauncher.Controls;

public sealed partial class NavItem : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(NavItem), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty SlotIdProperty =
        DependencyProperty.Register(nameof(SlotId), typeof(string), typeof(NavItem), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty IsSelectedProperty =
        DependencyProperty.Register(nameof(IsSelected), typeof(bool), typeof(NavItem),
            new PropertyMetadata(false, OnSelectionChanged));

    private static readonly SolidColorBrush AccentText = new(Windows.UI.Color.FromArgb(0xFF, 0xD9, 0x6D, 0x79));
    private static readonly SolidColorBrush IdleText = new(Windows.UI.Color.FromArgb(0xFF, 0x4A, 0x41, 0x41));
    private static readonly FontFamily BoldFamily = new("ms-appx:///Assets/Fonts/MochiMono-Bold.otf#Mochi Mono");
    private static readonly FontFamily RegularFamily = new("ms-appx:///Assets/Fonts/MochiMono-Regular.otf#Mochi Mono");

    public NavItem()
    {
        InitializeComponent();
        IsTabStop = true;
        KeyDown += OnKeyDown;
        UpdateSelectionVisual();
    }

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string SlotId
    {
        get => (string)GetValue(SlotIdProperty);
        set => SetValue(SlotIdProperty, value);
    }

    public bool IsSelected
    {
        get => (bool)GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    public event EventHandler? Clicked;

    public void Activate()
    {
        Clicked?.Invoke(this, EventArgs.Empty);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new NavItemAutomationPeer(this);

    private static void OnSelectionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((NavItem)d).UpdateSelectionVisual();
    }

    private void UpdateSelectionVisual()
    {
        if (ActiveBackdrop is null || Indicator is null || Label is null)
        {
            return;
        }

        var selected = IsSelected;
        ActiveBackdrop.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        Indicator.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        Label.Foreground = selected ? AccentText : IdleText;
        Label.FontFamily = selected ? BoldFamily : RegularFamily;
    }

    private void OnTapped(object sender, TappedRoutedEventArgs e)
    {
        Activate();
        e.Handled = true;
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is Windows.System.VirtualKey.Space or Windows.System.VirtualKey.Enter)
        {
            Activate();
            e.Handled = true;
        }
    }
}

public sealed class NavItemAutomationPeer : FrameworkElementAutomationPeer, IInvokeProvider
{
    private readonly NavItem _owner;

    public NavItemAutomationPeer(NavItem owner) : base(owner)
    {
        _owner = owner;
    }

    public void Invoke()
    {
        _owner.Activate();
    }

    protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;

    protected override object GetPatternCore(PatternInterface patternInterface)
    {
        return patternInterface == PatternInterface.Invoke ? this : base.GetPatternCore(patternInterface);
    }

    protected override string GetNameCore()
    {
        return string.IsNullOrEmpty(_owner.Text) ? base.GetNameCore() : _owner.Text;
    }
}
