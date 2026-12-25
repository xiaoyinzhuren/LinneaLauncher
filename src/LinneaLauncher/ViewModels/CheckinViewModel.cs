using System.Collections.ObjectModel;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using FufuLauncher.Contracts.Services;
using FufuLauncher.Models;
using FufuLauncher.Services;
using Microsoft.UI.Dispatching;

namespace LinneaLauncher.ViewModels;

/// <summary>
/// 签到页：米游社账号绑定（Cookie）、一键签到、启动时自动签到。
/// 账号与签到逻辑全部来自本地版移植的 AccountManager / UnifiedCheckinService。
/// </summary>
public partial class CheckinViewModel : ObservableObject
{
    private const string AutoCheckinSettingKey = "AutoCheckinOnStart";
    private const string AutoCheckinDateKey = "AutoCheckinLastDate";

    private readonly AccountManager _accounts;
    private readonly IUnifiedCheckinService _checkin;
    private readonly ILocalSettingsService _settings;
    private readonly CheckinSettingsStore _store;
    private DispatcherQueue? _dispatcher;
    private bool _initialized;
    private bool _loadingSettings;

    public ObservableCollection<AccountEntry> Accounts { get; } = new();

    public event EventHandler? AccountsChanged;

    public CheckinViewModel(
        AccountManager accounts,
        IUnifiedCheckinService checkin,
        ILocalSettingsService settings,
        CheckinSettingsStore store)
    {
        _accounts = accounts;
        _checkin = checkin;
        _settings = settings;
        _store = store;
    }

    [ObservableProperty]
    private string cookieInput = string.Empty;

    [ObservableProperty]
    private string nicknameInput = string.Empty;

    [ObservableProperty]
    private int serverIndex;

    [ObservableProperty]
    private bool hasAccounts;

    [ObservableProperty]
    private bool isCheckingIn;

    [ObservableProperty]
    private bool autoCheckinOnStart;

    [ObservableProperty]
    private bool batchCheckin;

    [ObservableProperty]
    private string statusText = "绑定米游社账号后即可签到。";

    [ObservableProperty]
    private string progressText = string.Empty;

    [ObservableProperty]
    private string resultText = string.Empty;

    public string ActiveAccountId => _accounts.ActiveAccountId ?? string.Empty;

    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        _dispatcher ??= DispatcherQueue.GetForCurrentThread();

        await _accounts.InitializeAsync();
        _loadingSettings = true;
        try
        {
            AutoCheckinOnStart = await _store.ReadBoolAsync(AutoCheckinSettingKey, false);
            BatchCheckin = await _store.ReadBoolAsync("IsBatchCheckinEnabled", false);
        }
        finally
        {
            _loadingSettings = false;
        }

        RefreshAccounts();
        await TryAutoCheckinAsync();
    }

    partial void OnAutoCheckinOnStartChanged(bool value)
    {
        if (!_loadingSettings)
        {
            _ = _settings.SaveSettingAsync(AutoCheckinSettingKey, value);
        }
    }

    partial void OnBatchCheckinChanged(bool value)
    {
        if (!_loadingSettings)
        {
            _ = _settings.SaveSettingAsync("IsBatchCheckinEnabled", value);
        }
    }

    public async Task AddAccountAsync()
    {
        var raw = (CookieInput ?? string.Empty).Trim();
        if (raw.Length == 0)
        {
            StatusText = "请先粘贴米游社 Cookie。";
            return;
        }

        var cookies = ParseCookieString(raw);
        if (cookies.Count == 0)
        {
            StatusText = "没有识别到有效的 Cookie 键值对，请检查粘贴内容。";
            return;
        }

        var serverType = ServerIndex == 1 ? "os" : "cn";
        try
        {
            var entry = await _accounts.AddAccountAsync(cookies, serverType, (NicknameInput ?? string.Empty).Trim());
            CookieInput = string.Empty;
            NicknameInput = string.Empty;
            if (string.IsNullOrEmpty(_accounts.ActiveAccountId))
            {
                await _accounts.SwitchAccountAsync(entry.Id);
            }

            RefreshAccounts();
            StatusText = $"已添加账号 {entry.Nickname}（UID {entry.Stuid}）";
        }
        catch (Exception ex)
        {
            StatusText = "添加账号失败：" + ex.Message;
        }
    }

    public async Task AddLoggedInAccountAsync(Dictionary<string, string> cookies, string serverType)
    {
        try
        {
            var entry = await _accounts.AddAccountAsync(cookies, serverType, string.Empty);
            if (string.IsNullOrEmpty(_accounts.ActiveAccountId))
            {
                await _accounts.SwitchAccountAsync(entry.Id);
            }

            RefreshAccounts();
            StatusText = $"已登录并绑定账号 UID {entry.Stuid}";
        }
        catch (Exception ex)
        {
            StatusText = "登录成功但保存账号失败：" + ex.Message;
        }
    }

    public async Task SwitchAccountAsync(AccountEntry entry)
    {
        try
        {
            await _accounts.SwitchAccountAsync(entry.Id);
            RefreshAccounts();
            StatusText = $"当前账号已切换为 {entry.Nickname}";
        }
        catch (Exception ex)
        {
            StatusText = "切换账号失败：" + ex.Message;
        }
    }

    public async Task RemoveAccountAsync(AccountEntry entry)
    {
        try
        {
            await _accounts.DeleteAccountAsync(entry.Id);
            RefreshAccounts();
            StatusText = $"已移除账号 {entry.Nickname}";
        }
        catch (Exception ex)
        {
            StatusText = "移除账号失败：" + ex.Message;
        }
    }

    public async Task RunCheckinAsync()
    {
        if (IsCheckingIn)
        {
            return;
        }

        if (Accounts.Count == 0)
        {
            StatusText = "还没有绑定账号，请先在上面粘贴 Cookie 添加。";
            return;
        }

        IsCheckingIn = true;
        ResultText = string.Empty;
        ProgressText = "正在签到…";
        StatusText = "正在签到…";
        try
        {
            var progress = new Progress<string>(message =>
            {
                if (!string.IsNullOrWhiteSpace(message))
                {
                    ProgressText = message;
                }
            });

            var result = await _checkin.ExecuteAllCheckinsAsync(progress);
            ProgressText = result.SummaryMessage;
            ResultText = result.GetDetailedSummary();
            StatusText = result.OverallSuccess ? "签到完成" : "签到已执行，部分项目未成功";
            if (result.OverallSuccess)
            {
                await _settings.SaveSettingAsync(AutoCheckinDateKey, Today());
            }
        }
        catch (Exception ex)
        {
            StatusText = "签到失败：" + ex.Message;
            ProgressText = string.Empty;
        }
        finally
        {
            IsCheckingIn = false;
        }
    }

    private async Task TryAutoCheckinAsync()
    {
        if (!AutoCheckinOnStart || IsCheckingIn || Accounts.Count == 0)
        {
            return;
        }

        var last = (await _settings.ReadSettingAsync(AutoCheckinDateKey))?.ToString();
        if (!AutoCheckinPolicy.ShouldRun(AutoCheckinOnStart, Accounts.Count > 0, last, Today()))
        {
            StatusText = "今天已自动签到过。";
            return;
        }

        await RunCheckinAsync();
    }

    private void RefreshAccounts()
    {
        void Update()
        {
            Accounts.Clear();
            foreach (var entry in _accounts.GetAllAccounts())
            {
                Accounts.Add(entry);
            }

            HasAccounts = Accounts.Count > 0;
            AccountsChanged?.Invoke(this, EventArgs.Empty);
        }

        if (_dispatcher != null && !_dispatcher.HasThreadAccess)
        {
            _dispatcher.TryEnqueue(Update);
        }
        else
        {
            Update();
        }
    }

    private static string Today() => DateTime.Now.ToString("yyyy-MM-dd");

    internal static Dictionary<string, string> ParseCookieString(string raw)
    {
        var cookies = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var part in raw.Split(';'))
        {
            var segment = part.Trim();
            if (segment.Length == 0) continue;
            var index = segment.IndexOf('=');
            if (index <= 0) continue;
            var key = segment[..index].Trim();
            var value = segment[(index + 1)..].Trim();
            if (key.Length == 0 || value.Length == 0) continue;
            cookies[key] = value;
        }

        return cookies;
    }
}
