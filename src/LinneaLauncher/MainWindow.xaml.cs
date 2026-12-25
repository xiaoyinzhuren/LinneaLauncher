using System.ComponentModel;
using System.Runtime.InteropServices;
using LinneaLauncher.Controls;
using LinneaLauncher.ViewModels;
using LinneaLauncher.Views;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using WinRT.Interop;

namespace LinneaLauncher;

public sealed partial class MainWindow : Window
{
    private const int TargetClientWidth = 1309;
    private const int TargetClientHeight = 871;

    private readonly LaunchPage _launchPage;
    private readonly PluginPage _pluginPage;
    private readonly CheckinPage _checkinPage;
    private readonly DataPage _dataPage;
    private readonly SettingsPage _settingsPage;
    private readonly AppWindow _appWindow;
    private bool _boundsApplied;

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;

    private DispatcherQueueTimer? _dragTimer;
    private POINT _dragStartCursor;
    private RECT _dragStartWindow;

    public MainViewModel ViewModel { get; }

    public MainWindow()
    {
        ViewModel = App.ViewModel;
        InitializeComponent();

        Title = "莉奈娅启动器";
        TrySetWindowIcon();

        var hwnd = WindowNative.GetWindowHandle(this);
        _appWindow = AppWindow.GetFromWindowId(Win32Interop.GetWindowIdFromWindow(hwnd));
        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = true;
            // Frameless-titlebar host: keep the rounded DWM border/shadow but remove
            // the native title bar and its caption buttons. The visible 1309x871
            // surface and both caption glyphs are drawn entirely by XAML.
            presenter.SetBorderAndTitleBar(true, false);
        }

        ApplyWindowChrome(hwnd);

        _launchPage = new LaunchPage();
        _pluginPage = new PluginPage();
        _checkinPage = new CheckinPage();
        _dataPage = new DataPage();
        _settingsPage = new SettingsPage();
        PageHost.Content = _launchPage;

        ViewModel.Launch.PropertyChanged += OnLaunchPropertyChanged;
        RootGrid.Loaded += OnRootLoaded;
        Closed += OnClosed;
    }

    private void TrySetWindowIcon()
    {
        try
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "Launcher.ico");
            if (File.Exists(iconPath))
            {
                AppWindow.SetIcon(iconPath);
            }
        }
        catch
        {
        }
    }

    private void ApplyWindowChrome(IntPtr hwnd)
    {
        try
        {
            var round = 2; // DWMWCP_ROUND
            DwmSetWindowAttribute(hwnd, 33, ref round, sizeof(int));

            var warmBorder = 0x00D2D7E9; // COLORREF #E9D7D2
            DwmSetWindowAttribute(hwnd, 34, ref warmBorder, sizeof(int));
        }
        catch
        {
            // Non-fatal on systems where the DWM attributes are unavailable.
        }
    }

    private void OnTitleBarPointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(TitleBarDragRegion);
        if (e.Pointer.PointerDeviceType == Microsoft.UI.Input.PointerDeviceType.Mouse &&
            !point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        var hwnd = WindowNative.GetWindowHandle(this);
        if (!GetCursorPos(out _dragStartCursor) || !GetWindowRect(hwnd, out _dragStartWindow))
        {
            return;
        }

        if (_dragTimer is null)
        {
            _dragTimer = DispatcherQueue.CreateTimer();
            _dragTimer.Interval = TimeSpan.FromMilliseconds(15);
            _dragTimer.IsRepeating = true;
            _dragTimer.Tick += OnDragTimerTick;
        }

        _dragTimer.Start();
        e.Handled = true;
    }

    private void OnDragTimerTick(DispatcherQueueTimer sender, object args)
    {
        // Polling the cursor while the left button is held stays reliable even
        // when the window moves out from under the pointer and XAML capture ends.
        if ((GetAsyncKeyState(0x01) & 0x8000) == 0 || !GetCursorPos(out var cursor))
        {
            sender.Stop();
            return;
        }

        var hwnd = WindowNative.GetWindowHandle(this);
        var x = _dragStartWindow.Left + (cursor.X - _dragStartCursor.X);
        var y = _dragStartWindow.Top + (cursor.Y - _dragStartCursor.Y);
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SwpNoSize | SwpNoZOrder | SwpNoActivate);
    }

    private void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        if (_boundsApplied)
        {
            return;
        }

        _boundsApplied = true;
        ApplyClientBounds();
        RefreshStatusVisual();
        _ = ViewModel.Launch.InitializeAsync();
        _ = ViewModel.Checkin.InitializeAsync();
        _ = ViewModel.Data.EnsureLoadedAsync();
    }

    private void ApplyClientBounds()
    {
        var hwnd = WindowNative.GetWindowHandle(this);
        if (!GetWindowRect(hwnd, out var windowRect) || !GetClientRect(hwnd, out var clientRect))
        {
            return;
        }

        var extraWidth = (windowRect.Right - windowRect.Left) - (clientRect.Right - clientRect.Left);
        var extraHeight = (windowRect.Bottom - windowRect.Top) - (clientRect.Bottom - clientRect.Top);

        // XAML lays out in DIPs: keep 1309x871 DIPs at every monitor scale.
        var dpi = GetDpiForWindow(hwnd);
        var scale = dpi == 0 ? 1.0 : dpi / 96.0;
        var outer = new SizeInt32(
            (int)Math.Round(TargetClientWidth * scale) + Math.Max(0, extraWidth),
            (int)Math.Round(TargetClientHeight * scale) + Math.Max(0, extraHeight));

        _appWindow.Resize(outer);

        var display = DisplayArea.GetFromWindowId(_appWindow.Id, DisplayAreaFallback.Primary);
        var work = display.WorkArea;
        var x = work.X + Math.Max(0, (work.Width - outer.Width) / 2);
        var y = work.Y + Math.Max(0, (work.Height - outer.Height) / 2);
        _appWindow.Move(new PointInt32(x, y));
    }

    private void OnLaunchPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LaunchViewModel.IsRunning))
        {
            RefreshStatusVisual();
        }
    }

    private void RefreshStatusVisual()
    {
        if (StatusDot is null)
        {
            return;
        }

        var key = ViewModel.Launch.IsRunning ? "StatusGreenBrush" : "StatusIdleBrush";
        StatusDot.Fill = (Brush)Application.Current.Resources[key];
    }

    private void OnNavClicked(object? sender, EventArgs e)
    {
        if (sender is not NavItem item || item.Tag is not string key)
        {
            return;
        }

        SetActiveNav(key);
        PageHost.Content = GetSectionPage(key);
        ViewModel.SelectedSection = key;
    }

    private void SetActiveNav(string key)
    {
        NavLaunch.IsSelected = key == "launch";
        NavPlugin.IsSelected = key == "plugin";
        NavCheckin.IsSelected = key == "checkin";
        NavData.IsSelected = key == "data";
        NavSettings.IsSelected = key == "settings";
    }

    private FrameworkElement GetSectionPage(string key)
    {
        if (key == "launch")
        {
            return _launchPage;
        }

        if (key == "plugin")
        {
            return _pluginPage;
        }

        if (key == "checkin")
        {
            return _checkinPage;
        }

        if (key == "data")
        {
            return _dataPage;
        }

        if (key == "settings")
        {
            return _settingsPage;
        }

        return _launchPage;
    }

    private void OnMinimizeClick(object sender, RoutedEventArgs e)
    {
        if (_appWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.Minimize();
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnGuidesInvoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        IconSlot.ToggleGuides();
        args.Handled = true;
    }

    private void OnEndGameClick(object sender, RoutedEventArgs e)
    {
        var result = App.LaunchService.EndGame(ViewModel.Launch.IsRunning);
        ViewModel.Launch.IsRunning = result.Running;
        ViewModel.Launch.StatusLine = result.StatusLine;
        ViewModel.Launch.StatusDetail = result.StatusDetail;
    }

    private async void OnOpenDirectoryClick(object sender, RoutedEventArgs e)
    {
        ViewModel.Launch.StatusDetail = await App.LaunchService.OpenGameDirectoryAsync(ViewModel.Launch.GamePath);
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _dragTimer?.Stop();
        ViewModel.Launch.PropertyChanged -= OnLaunchPropertyChanged;
        RootGrid.Loaded -= OnRootLoaded;
    }
}
