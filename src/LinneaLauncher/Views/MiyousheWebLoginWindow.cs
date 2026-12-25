using System.Runtime.InteropServices;
using System.Text.Json;
using FufuLauncher.Constants;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.Graphics;

namespace LinneaLauncher.Views;

/// <summary>
/// 米游社网页登录窗口（内嵌 WebView2）：在官方通行证页面用米游社 App 扫码 /
/// 手机号验证码登录，响应返回后读取 mihoyo.com 域 Cookie 并交给账号管理保存。
/// 流程取自本地版 LoginQrWindow.WebPassport（MIT）。
/// </summary>
internal sealed class MiyousheWebLoginWindow : Window
{
    private const int BaseWidth = 480;
    private const int BaseHeight = 780;

    private readonly WebView2 _web = new();
    private readonly TaskCompletionSource<Dictionary<string, string>?> _result =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private bool _completed;

    private MiyousheWebLoginWindow()
    {
        Title = "米游社登录";

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        root.Children.Add(new TextBlock
        {
            Text = "请在下方用米游社 App 扫码登录（或手机号验证码登录）；登录成功后窗口会自动关闭并添加账号。",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13.5,
            Margin = new Thickness(16, 12, 16, 10)
        });
        Grid.SetRow(_web, 1);
        root.Children.Add(_web);
        Content = root;

        SizeAndCenter();
        _web.Loaded += OnLoaded;
        Closed += (_, _) =>
        {
            if (!_completed)
            {
                _result.TrySetResult(null);
            }

            try
            {
                _web.Close();
            }
            catch
            {
            }
        };
    }

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    private void SizeAndCenter()
    {
        try
        {
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
            var id = Win32Interop.GetWindowIdFromWindow(hwnd);
            var appWindow = AppWindow.GetFromWindowId(id);
            var scale = GetDpiForWindow(hwnd) / 96.0;
            if (scale <= 0)
            {
                scale = 1.0;
            }

            var width = (int)(BaseWidth * scale);
            var height = (int)(BaseHeight * scale);
            appWindow.Resize(new SizeInt32(width, height));
            var area = DisplayArea.GetFromWindowId(id, DisplayAreaFallback.Primary).WorkArea;
            appWindow.Move(new PointInt32(
                area.X + Math.Max(0, (area.Width - width) / 2),
                area.Y + Math.Max(0, (area.Height - height) / 2)));
        }
        catch
        {
        }
    }

    internal static Task<Dictionary<string, string>?> ShowAsync()
    {
        var tcs = new TaskCompletionSource<Dictionary<string, string>?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = App.MainWindow;
        if (owner?.DispatcherQueue.TryEnqueue(() =>
            {
                try
                {
                    var window = new MiyousheWebLoginWindow();
                    window.Activate();
                    _ = TrackAsync(window, tcs);
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            }) != true)
        {
            tcs.TrySetResult(null);
        }

        return tcs.Task;
    }

    private static async Task TrackAsync(MiyousheWebLoginWindow window, TaskCompletionSource<Dictionary<string, string>?> tcs)
    {
        try
        {
            tcs.TrySetResult(await window._result.Task);
        }
        catch (Exception ex)
        {
            tcs.TrySetException(ex);
        }
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        _web.Loaded -= OnLoaded;
        try
        {
            await _web.EnsureCoreWebView2Async();
            var core = _web.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultScriptDialogsEnabled = true;
            core.NewWindowRequested += (_, args) => args.Handled = true;
            core.WebResourceResponseReceived += OnWebResourceResponseReceived;

            var url = ApiEndpoints.GetWebPassportLoginUrl(
                DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            core.Navigate(url);
        }
        catch (Exception ex)
        {
            _completed = true;
            _result.TrySetException(new InvalidOperationException("登录页面加载失败：" + ex.Message));
            Close();
        }
    }

    private async void OnWebResourceResponseReceived(CoreWebView2 sender,
        CoreWebView2WebResourceResponseReceivedEventArgs e)
    {
        try
        {
            if (_completed)
            {
                return;
            }

            var uri = e.Request.Uri;
            if (!uri.Contains(ApiEndpoints.PassportWebLoginByPasswordPath, StringComparison.OrdinalIgnoreCase) &&
                !uri.Contains(ApiEndpoints.PassportWebLoginByMobileCaptchaPath, StringComparison.OrdinalIgnoreCase) &&
                !uri.Contains(ApiEndpoints.PassportWebQueryQrLoginStatusPath, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (e.Response.StatusCode != 200)
            {
                return;
            }

            var cookies = await _web.CoreWebView2.CookieManager.GetCookiesAsync(ApiEndpoints.MihoyoWebBase);
            var dict = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var cookie in cookies)
            {
                if (!string.IsNullOrEmpty(cookie.Name))
                {
                    dict[cookie.Name] = cookie.Value;
                }
            }

            var hasLoginToken = dict.ContainsKey("cookie_token") || dict.ContainsKey("cookie_token_v2");
            var uids = new[] { "stuid", "account_id_v2", "account_id", "ltuid_v2", "ltuid" }
                .Select(key => dict.TryGetValue(key, out var v) ? v : null)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (hasLoginToken && uids.Length == 1)
            {
                _completed = true;
                _result.TrySetResult(dict);
                Close();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[MiyousheWebLoginWindow] Cookie capture failed: {ex.Message}");
        }
    }
}
