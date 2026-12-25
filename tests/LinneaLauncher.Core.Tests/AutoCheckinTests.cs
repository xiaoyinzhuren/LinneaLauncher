using FufuLauncher.Contracts.Services;
using FufuLauncher.Data.Repositories;
using FufuLauncher.Services;
using Xunit;

namespace LinneaLauncher.Core.Tests;

public class AutoCheckinTests
{
    [Theory]
    [InlineData(true, true, null, "2026-12-25", true)]
    [InlineData(true, true, "2026-12-24", "2026-12-25", true)]
    [InlineData(true, true, "2026-12-25", "2026-12-25", false)]
    [InlineData(true, false, null, "2026-12-25", false)]
    [InlineData(false, true, null, "2026-12-25", false)]
    [InlineData(true, true, null, "", false)]
    public void ShouldRun_only_when_enabled_accounts_and_not_done_today(
        bool enabled, bool hasAccounts, string? last, string today, bool expected)
    {
        Assert.Equal(expected, AutoCheckinPolicy.ShouldRun(enabled, hasAccounts, last, today));
    }

    [Fact]
    public async Task Auto_checkin_date_round_trips_through_local_settings()
    {
        var repository = new LocalSettingsRepository();
        ILocalSettingsService settings = new LocalSettingsService(repository);

        const string key = "AutoCheckinLastDate";
        var today = DateTime.Now.ToString("yyyy-MM-dd");
        await settings.SaveSettingAsync(key, today);

        var value = await settings.ReadSettingAsync(key);
        Assert.Equal(today, value?.ToString());
    }
}
