using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace LinneaLauncher.Controls;

/// <summary>
/// A reserved icon position. It stays visually empty while no asset exists.
/// Drop an asset at Assets/Icons/&lt;SlotId&gt;.png/.svg/.jpg/.webp and it loads
/// automatically on the next build; Source can also be set explicitly.
/// F12 turns on dashed guides showing every slot id without changing layout.
/// </summary>
public sealed partial class IconSlot : UserControl
{
    public static readonly DependencyProperty SlotIdProperty =
        DependencyProperty.Register(nameof(SlotId), typeof(string), typeof(IconSlot),
            new PropertyMetadata(string.Empty, OnVisualPropertyChanged));

    public static readonly DependencyProperty SourceProperty =
        DependencyProperty.Register(nameof(Source), typeof(ImageSource), typeof(IconSlot),
            new PropertyMetadata(null, OnVisualPropertyChanged));

    public static readonly DependencyProperty GuideCornerRadiusProperty =
        DependencyProperty.Register(nameof(GuideCornerRadius), typeof(CornerRadius), typeof(IconSlot),
            new PropertyMetadata(new CornerRadius(6), OnVisualPropertyChanged));

    public static readonly DependencyProperty ClipCornerRadiusProperty =
        DependencyProperty.Register(nameof(ClipCornerRadius), typeof(CornerRadius), typeof(IconSlot),
            new PropertyMetadata(new CornerRadius(0), OnVisualPropertyChanged));

    private static readonly SolidColorBrush GuideFill = new(Windows.UI.Color.FromArgb(0x1A, 0xF2, 0x83, 0x8E));
    private static readonly SolidColorBrush GuideStroke = new(Windows.UI.Color.FromArgb(0xCC, 0xE2, 0x6F, 0x7B));
    private static readonly string[] AssetExtensions = [".png", ".svg", ".jpg", ".jpeg", ".webp"];

    private bool _subscribed;

    public IconSlot()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        UpdateVisualState();
    }

    public string SlotId
    {
        get => (string)GetValue(SlotIdProperty);
        set => SetValue(SlotIdProperty, value);
    }

    public ImageSource? Source
    {
        get => (ImageSource?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    public CornerRadius GuideCornerRadius
    {
        get => (CornerRadius)GetValue(GuideCornerRadiusProperty);
        set => SetValue(GuideCornerRadiusProperty, value);
    }

    public CornerRadius ClipCornerRadius
    {
        get => (CornerRadius)GetValue(ClipCornerRadiusProperty);
        set => SetValue(ClipCornerRadiusProperty, value);
    }

    public static bool ShowGuides { get; private set; }

    public static event EventHandler? GuidesChanged;

    public static void ToggleGuides()
    {
        ShowGuides = !ShowGuides;
        GuidesChanged?.Invoke(null, EventArgs.Empty);
    }

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((IconSlot)d).UpdateVisualState();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (!_subscribed)
        {
            GuidesChanged += OnGuidesChanged;
            _subscribed = true;
        }

        UpdateVisualState();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_subscribed)
        {
            GuidesChanged -= OnGuidesChanged;
            _subscribed = false;
        }
    }

    private void OnGuidesChanged(object? sender, EventArgs e) => UpdateVisualState();

    private static ImageSource? TryLoadFromAssets(string slotId)
    {
        if (string.IsNullOrWhiteSpace(slotId))
        {
            return null;
        }

        foreach (var extension in AssetExtensions)
        {
            var fileName = slotId + extension;
            var localPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Icons", fileName);
            if (!File.Exists(localPath))
            {
                continue;
            }

            var uri = new Uri($"ms-appx:///Assets/Icons/{fileName}");
            return extension == ".svg"
                ? new SvgImageSource(uri)
                : new BitmapImage(uri);
        }

        return null;
    }

    private void UpdateVisualState()
    {
        if (ImageClip is null || SlotImage is null || GuideBorder is null || GuideText is null)
        {
            return;
        }

        var resolved = Source ?? TryLoadFromAssets(SlotId);
        var hasImage = resolved is not null;

        ImageClip.CornerRadius = ClipCornerRadius;
        ImageClip.Visibility = hasImage ? Visibility.Visible : Visibility.Collapsed;
        SlotImage.Source = resolved;

        var showGuide = !hasImage && ShowGuides;
        GuideBorder.Visibility = showGuide ? Visibility.Visible : Visibility.Collapsed;
        if (showGuide)
        {
            GuideBorder.CornerRadius = GuideCornerRadius;
            GuideBorder.Background = GuideFill;
            GuideBorder.BorderBrush = GuideStroke;
            GuideText.Text = string.IsNullOrEmpty(SlotId) ? "?" : SlotId;
        }
    }
}
