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
    private bool _loadedOnce;

    public DataViewModel(GameRoleService roles, DailyNoteCardService dailyNote)
    {
        _roles = roles;
        _dailyNote = dailyNote;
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
        if (_loadedOnce)
        {
            return;
        }

        _loadedOnce = true;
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
            UpdatedText = "更新于 " + DateTime.Now.ToString("HH:mm:ss");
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
