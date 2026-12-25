using FufuLauncher.Models;
using LinneaLauncher.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using LinneaLauncher.Controls;

namespace LinneaLauncher.Views;

public sealed partial class CheckinPage : UserControl
{
    public CheckinViewModel ViewModel { get; }

    public CheckinPage()
    {
        ViewModel = App.ViewModel.Checkin;
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += (_, _) => ViewModel.AccountsChanged -= OnAccountsChanged;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        // Subscribe on every (re)entry: PageHost.Content swaps detach the page and
        // raise Unloaded, so a constructor-time subscription would be lost.
        ViewModel.AccountsChanged -= OnAccountsChanged;
        ViewModel.AccountsChanged += OnAccountsChanged;
        await ViewModel.InitializeAsync();
        RebuildAccountRows();
    }

    private void OnAccountsChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(RebuildAccountRows);
    }

    private void RebuildAccountRows()
    {
        AccountListHost.Children.Clear();
        var accounts = ViewModel.Accounts;
        EmptyAccountText.Visibility = accounts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        foreach (var account in accounts)
        {
            AccountListHost.Children.Add(BuildAccountRow(account));
        }
    }

    private UIElement BuildAccountRow(AccountEntry account)
    {
        var isActive = string.Equals(account.Id, ViewModel.ActiveAccountId, StringComparison.Ordinal);
        var grid = new Grid
        {
            ColumnSpacing = 8,
            Padding = new Thickness(14, 10, 10, 10),
            Background = (Brush)Application.Current.Resources["AccentSoftBrush"],
            CornerRadius = new CornerRadius(12)
        };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var serverLabel = string.Equals(account.ServerType, "os", StringComparison.OrdinalIgnoreCase) ? "国际服" : "国服";
        var title = string.IsNullOrWhiteSpace(account.Nickname) || account.Nickname == account.Stuid
            ? account.Stuid
            : $"{account.Nickname}（{account.Stuid}）";

        var info = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        titleRow.Children.Add(new TextBlock
        {
            Text = title,
            FontFamily = (FontFamily)Application.Current.Resources["FontBold"],
            FontSize = 15,
            Foreground = (Brush)Application.Current.Resources["TextPrimaryBrush"],
            VerticalAlignment = VerticalAlignment.Center
        });
        if (isActive)
        {
            titleRow.Children.Add(new Border
            {
                Background = (Brush)Application.Current.Resources["AccentBrush"],
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(8, 2, 8, 3),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "当前",
                    FontSize = 11,
                    Foreground = (Brush)Application.Current.Resources["TextOnAccentBrush"]
                }
            });
        }

        info.Children.Add(titleRow);
        info.Children.Add(new TextBlock
        {
            Text = $"{serverLabel} · UID {account.Stuid}" +
                   (string.IsNullOrWhiteSpace(account.GameUid) ? string.Empty : $" · 游戏 UID {account.GameUid}"),
            FontSize = 12.5,
            Foreground = (Brush)Application.Current.Resources["TextSecondaryBrush"]
        });
        Grid.SetColumn(info, 0);
        grid.Children.Add(info);

        if (!isActive)
        {
            var switchButton = new Button
            {
                Content = "设为当前",
                Style = (Style)Application.Current.Resources["SoftButtonStyle"],
                Height = 32,
                FontSize = 12.5,
                Padding = new Thickness(12, 0, 12, 0)
            };
            AutomationProperties.SetName(switchButton, "设为当前 " + account.Stuid);
            switchButton.Click += async (_, _) => await ViewModel.SwitchAccountAsync(account);
            Grid.SetColumn(switchButton, 1);
            grid.Children.Add(switchButton);
        }

        var removeButton = new Button
        {
            Content = "移除",
            Style = (Style)Application.Current.Resources["SoftButtonStyle"],
            Height = 32,
            FontSize = 12.5,
            Padding = new Thickness(12, 0, 12, 0),
            Foreground = (Brush)Application.Current.Resources["ErrorTextBrush"]
        };
        AutomationProperties.SetName(removeButton, "移除账号 " + account.Stuid);
        removeButton.Click += async (_, _) => await ViewModel.RemoveAccountAsync(account);
        Grid.SetColumn(removeButton, 2);
        grid.Children.Add(removeButton);

        return grid;
    }

    private async void OnAddAccountClick(object sender, RoutedEventArgs e)
    {
        ViewModel.CookieInput = CookieBox.Text ?? string.Empty;
        ViewModel.NicknameInput = NicknameBox.Text ?? string.Empty;
        ViewModel.ServerIndex = Math.Max(0, ServerBox.SelectedIndex);
        await ViewModel.AddAccountAsync();
        if (string.IsNullOrEmpty(ViewModel.CookieInput))
        {
            // Added successfully — the view-model cleared its inputs.
            CookieBox.Text = string.Empty;
            NicknameBox.Text = string.Empty;
        }
    }

    private async void OnWebLoginClick(object sender, RoutedEventArgs e)
    {
        WebLoginButton.IsEnabled = false;
        try
        {
            ViewModel.StatusText = "请在打开的登录窗口中用米游社 App 扫码登录…";
            Dictionary<string, string>? cookies;
            try
            {
                cookies = await MiyousheWebLoginWindow.ShowAsync();
            }
            catch (Exception ex)
            {
                ViewModel.StatusText = "打开米游社登录窗口失败：" + ex.Message;
                return;
            }

            if (cookies == null || cookies.Count == 0)
            {
                ViewModel.StatusText = "已取消米游社登录。";
                return;
            }

            await ViewModel.AddLoggedInAccountAsync(cookies, "cn");
        }
        finally
        {
            WebLoginButton.IsEnabled = true;
        }
    }

    private async void OnCheckinClick(object sender, RoutedEventArgs e)
    {
        await ViewModel.RunCheckinAsync();
    }
}
