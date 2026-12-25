/*
Pure policy for "auto checkin on startup": kept free of WinUI types so it can
be unit tested.
*/

namespace FufuLauncher.Services;

public static class AutoCheckinPolicy
{
    /// <summary>
    /// Runs when the setting is on, at least one account is bound, and today's
    /// successful checkin has not been recorded yet.
    /// </summary>
    public static bool ShouldRun(bool enabled, bool hasAccounts, string? lastSuccessDate, string today)
    {
        if (!enabled || !hasAccounts || string.IsNullOrEmpty(today))
        {
            return false;
        }

        return !string.Equals(lastSuccessDate?.Trim(), today, StringComparison.Ordinal);
    }
}
