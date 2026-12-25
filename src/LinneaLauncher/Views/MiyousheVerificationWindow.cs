using System.Runtime.InteropServices;
using System.Text.Json;
using FufuLauncher.Constants;
using FufuLauncher.Services.Miyoushe;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Windows.Graphics;

namespace LinneaLauncher.Views;

/// <summary>
/// 米游社安全验证（极验）窗口。移植自本地版 MiyousheVerificationWindow：
/// 内嵌 WebView2 加载极验 SDK，成功后把校验结果（v3/v4 字段）回传给
/// <see cref="FufuLauncher.Services.CommunityCheckinService"/> 重试签到。
/// </summary>
internal sealed class MiyousheVerificationWindow : Window
{
    private const string DocumentSource = "about:blank";
    private const int BaseWidth = 520;
    private const int BaseHeight = 680;

    private readonly WebView2 _web = new();
    private readonly TaskCompletionSource<JsonElement?> _result =
        new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly JsonElement _parameters;
    private readonly string? _session;
    private readonly string _nonce = Guid.NewGuid().ToString("N");

    private MiyousheVerificationWindow(JsonElement parameters, string? session)
    {
        _parameters = parameters;
        _session = session;

        Title = "米游社安全验证";
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var hint = new TextBlock
        {
            Text = "按提示完成安全验证；验证成功后窗口会自动关闭并继续签到。",
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13.5,
            Margin = new Thickness(20, 16, 20, 12)
        };
        root.Children.Add(hint);
        Grid.SetRow(_web, 1);
        root.Children.Add(_web);
        Content = root;

        SizeAndCenter();

        _web.Loaded += OnLoaded;
        Closed += (_, _) =>
        {
            _result.TrySetResult(null);
            _web.Close();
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

    internal static Task<JsonElement?> ShowOnMainThreadAsync(JsonElement parameters, string? session)
    {
        var completion = new TaskCompletionSource<JsonElement?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var owner = App.MainWindow;
        if (owner?.DispatcherQueue.TryEnqueue(async () =>
            {
                try
                {
                    completion.TrySetResult(await ShowAsync(parameters, session));
                }
                catch (Exception ex)
                {
                    completion.TrySetException(ex);
                }
            }) != true)
        {
            completion.TrySetException(new InvalidOperationException("无法打开米游社验证窗口。"));
        }

        return completion.Task;
    }

    private static async Task<JsonElement?> ShowAsync(JsonElement parameters, string? session)
    {
        var window = new MiyousheVerificationWindow(parameters.Clone(), session);
        window.Activate();
        return await window._result.Task;
    }

    private async void OnLoaded(object sender, RoutedEventArgs args)
    {
        _web.Loaded -= OnLoaded;
        try
        {
            await _web.EnsureCoreWebView2Async();
            var core = _web.CoreWebView2;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDefaultScriptDialogsEnabled = false;
            core.NewWindowRequested += (_, e) => e.Handled = true;
            core.PermissionRequested += (_, e) =>
                e.State = CoreWebView2PermissionState.Deny;

            var useV4 = Flag(_parameters, "use_v4") || Text(_parameters, "challenge").Length == 0;
            var html = CreateDocument(useV4);
            var documentUri = CommunityContent.ToDocumentUri(html);
            var documentStarted = false;

            core.NavigationStarting += (_, e) =>
            {
                // NavigateToString starts with the generated data URI and exposes the page as about:blank.
                if (!documentStarted && (e.Uri == documentUri || e.Uri == DocumentSource))
                {
                    documentStarted = true;
                    return;
                }

                e.Cancel = true;
            };

            core.WebMessageReceived += (_, e) =>
            {
                if (!documentStarted || e.Source != DocumentSource || core.Source != DocumentSource)
                {
                    return;
                }

                try
                {
                    using var message = JsonDocument.Parse(e.WebMessageAsJson);
                    if (Text(message.RootElement, "nonce") != _nonce)
                    {
                        return;
                    }

                    if (!message.RootElement.TryGetProperty("result", out var result) ||
                        result.ValueKind != JsonValueKind.Object)
                    {
                        FailVerification();
                        return;
                    }

                    var valid = useV4
                        ? Text(result, "captcha_id").Length > 0 && Text(result, "lot_number").Length > 0 &&
                          Text(result, "pass_token").Length > 0
                        : Text(result, "geetest_challenge").Length > 0 &&
                          Text(result, "geetest_validate").Length > 0 && Text(result, "geetest_seccode").Length > 0;
                    if (valid)
                    {
                        if (_result.TrySetResult(result.Clone()))
                        {
                            Close();
                        }

                        return;
                    }

                    FailVerification();
                }
                catch (JsonException)
                {
                }
            };

            core.NavigateToString(html);
        }
        catch (Exception ex)
        {
            _result.TrySetException(new InvalidOperationException("安全验证窗口加载失败：" + ex.Message));
            Close();
        }
    }

    private void FailVerification()
    {
        if (_result.TrySetException(new InvalidOperationException("安全验证没有完成，请重试。")))
        {
            Close();
        }
    }

    private string CreateDocument(bool useV4)
    {
        var config = useV4
            ? JsonSerializer.Serialize(new
            {
                captchaId = Text(_parameters, "gt"), riskType = Text(_parameters, "risk_type"), product = "popup",
                nextWidth = "300px", lang = "zho",
                userInfo = JsonSerializer.Serialize(new { session_id = _session }), https = true, protocol = "https"
            })
            : JsonSerializer.Serialize(new
            {
                gt = Text(_parameters, "gt"), challenge = Text(_parameters, "challenge"), offline = false,
                new_captcha = true,
                product = "embed", width = "300px", https = true
            });

        var sdkUrl = useV4 ? ApiEndpoints.GeetestScriptV4Url : ApiEndpoints.GeetestScriptV349Url;
        return $$"""
            <!doctype html><html><head><meta charset="utf-8"><meta name="referrer" content="no-referrer">
            <style>body{margin:0;padding:24px;background:#f7f7f7;color:#333;font:14px 'Segoe UI','Microsoft YaHei UI',sans-serif;text-align:center}#captcha{display:flex;justify-content:center}#error{margin:20px;color:#a13030}</style></head>
            <body><div id="captcha"></div><p id="error"></p><script>
            const nonce = {{JsonSerializer.Serialize(_nonce)}};
            const fail = () => document.getElementById('error').textContent = {{JsonSerializer.Serialize("验证码加载失败，请检查网络后重试。")}};
            const sdk = document.createElement('script');
            sdk.src = '{{sdkUrl}}';
            sdk.onerror = fail;
            sdk.onload = () => {
                try {
                    {{(useV4 ? "initGeetest4" : "initGeetest")}}({{config}}, captcha => {
                        let completed = false;
                        captcha.appendTo('#captcha');
                        captcha.onError(fail);
                        // The SDK can dismiss its widget before reporting success. The window owns cancellation.
                        captcha.onSuccess(() => {
                            if (completed) return;
                            completed = true;
                            let result = null;
                            try { result = captcha.getValidate(); } catch {}
                            window.chrome.webview.postMessage({nonce, result});
                        });
                    });
                } catch { fail(); }
            };
            document.head.appendChild(sdk);
            setTimeout(() => { if (!document.querySelector('#captcha').children.length) fail(); }, 25000);
            </script></body></html>
            """;
    }

    private static string Text(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value))
        {
            return string.Empty;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString() ?? string.Empty,
            JsonValueKind.Number => value.GetRawText(),
            _ => string.Empty
        };
    }

    private static bool Flag(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) &&
        value.ValueKind == JsonValueKind.True;
}
