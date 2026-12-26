using CommunityToolkit.Mvvm.ComponentModel;
using FufuLauncher.Services;
using FufuLauncher.Services.MiHoYo.DailyNote;

namespace LinneaLauncher.ViewModels;

/// <summary>
/// 数据页：实时便笺（原粹树脂 / 每日委托 / 洞天宝钱 / 探索派遣），
/// 通过本地版移植的 GameRoleService + DailyNoteCardService 读取当前角色的数据。
/// </summary>
public partial class DataViewModel : ObservableObject
{
    private readonly GameRoleService _roles;
    private readonly DailyNoteCardService _dailyNote;
    private readonly AccountManager _accounts;
    private bool _loadedOnce;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _refreshTimer;

    /// <summary>自动刷新间隔：进入软件先获取一次，之后每 5 分钟自动获取。</summary>
    public static readonly TimeSpan AutoRefreshInterval = TimeSpan.FromMinutes(5);

    public DataViewModel(GameRoleService roles, DailyNoteCardService dailyNote, AccountManager accounts)
    {
        _roles = roles;
        _dailyNote = dailyNote;
        _accounts = accounts;
    }

    [ObservableProperty]
    private bool isLoading;

    [ObservableProperty]
    private bool hasData;

    [ObservableProperty]
    private string statusText = "打开数据页后会自动读取实时便笺。";

    [ObservableProperty]
    private string updatedText = string.Empty;

    [ObservableProperty]
    private string resinText = "-";

    [ObservableProperty]
    private string taskText = "-";

    [ObservableProperty]
    private string homeCoinText = "-";

    [ObservableProperty]
    private string expeditionText = "-";

    [ObservableProperty]
    private string transformerText = string.Empty;

    public async Task EnsureLoadedAsync()
    {
        StartAutoRefresh();

        // Retry on later page entries if the first attempt failed (e.g. account list not ready yet).
        if (_loadedOnce && HasData)
        {
            return;
        }

        _loadedOnce = true;
        await RefreshAsync();
    }

    /// <summary>Starts the 5-minute repeating refresh timer on the UI dispatcher (idempotent).</summary>
    public void StartAutoRefresh()
    {
        if (_refreshTimer != null)
        {
            return;
        }

        var dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        if (dispatcher == null)
        {
            return;
        }

        _refreshTimer = dispatcher.CreateTimer();
        _refreshTimer.Interval = AutoRefreshInterval;
        _refreshTimer.IsRepeating = true;
        _refreshTimer.Tick += (_, _) => _ = AutoRefreshAsync();
        _refreshTimer.Start();
    }

    /// <summary>Timer tick: refresh silently; skip when no account is bound or a refresh is already running.</summary>
    public async Task AutoRefreshAsync()
    {
        if (IsLoading || _accounts.GetActiveAccountEntry() == null)
        {
            return;
        }

        await RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (IsLoading)
        {
            return;
        }

        IsLoading = true;
        StatusText = "正在获取实时便笺…";
        try
        {
            // AccountManager 的账号列表由签到页初始化；这里等待同一个初始化任务，
            // 避免启动时数据页先跑导致“当前账号没有可用的游戏角色”。
            await _accounts.InitializeAsync();
            var selected = await _roles.GetCurrentAsync();
            if (selected == null)
            {
                HasData = false;
                StatusText = "当前账号没有可用的游戏角色。请先在「签到」页绑定有效 Cookie，再回到这里刷新。";
                return;
            }

            var data = await _dailyNote.LoadCardDataAsync(
                selected.Role.game_uid, selected.Role.region, selected.AccountId);

            ResinText = $"{data.CurrentResin} / {data.MaxResin}";
            TaskText = $"{data.FinishedTaskNum} / {data.TotalTaskNum}";
            HomeCoinText = $"{data.CurrentHomeCoin} / {data.MaxHomeCoin}";
            ExpeditionText = $"{data.CurrentExpeditionNum} / {data.MaxExpeditionNum}";
            TransformerText = string.IsNullOrWhiteSpace(data.TransformerRecoveryTime)
                ? string.Empty
                : "参量质变仪：" + data.TransformerRecoveryTime;
            UpdatedText = "更新于 " + DateTime.Now.ToString("HH:mm:ss") + " · 每 5 分钟自动刷新";
            HasData = true;
            StatusText = $"{selected.Role.nickname} · UID {selected.Role.game_uid} · {selected.Role.region}";
        }
        catch (Exception ex)
        {
            HasData = false;
            ResinText = "-";
            TaskText = "-";
            HomeCoinText = "-";
            ExpeditionText = "-";
            TransformerText = string.Empty;
            StatusText = "获取实时便笺失败：" + ex.Message;
        }
        finally
        {
            IsLoading = false;
        }
    }
}
