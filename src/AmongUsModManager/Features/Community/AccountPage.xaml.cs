using System;
using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using AmongUsModManager.Models.Services;
using Windows.ApplicationModel.DataTransfer;

namespace AmongUsModManager.Pages
{
    public sealed partial class AccountPage : Page
    {
        private CancellationTokenSource? _deviceFlowCts;
        private string _deviceVerificationUri = "https://github.com/login/device";
        private string _deviceUserCode = "";

        public AccountPage()
        {
            this.InitializeComponent();
            this.Loaded += AccountPage_Loaded;
            ApplyStrings();
            LocalizationService.LanguageChanged += ApplyStrings;
            this.Unloaded += (_, _) => LocalizationService.LanguageChanged -= ApplyStrings;
        }

        private void ApplyStrings()
        {
            AccountPageTitle.Text    = LocalizationService.Get("Account_Title");
            AccountPageSubtitle.Text = LocalizationService.Get("Account_Subtitle");

            StartDeviceFlowBtn.Content    = LocalizationService.Get("Account_StartDeviceFlow");
            CancelDeviceFlowBtn.Content   = LocalizationService.Get("Account_CancelFlow");
            GitHubConnectBtn.Content      = LocalizationService.Get("Account_GitHubConnect");
            GitHubDisconnectBtn.Content   = LocalizationService.Get("Account_GitHubDisconnectBtn");
            GitHubDisconnectMainBtn.Content = LocalizationService.Get("Account_GitHubDisconnectMainBtn");

            EpicDescription.Text = LocalizationService.Get("Account_EpicDesc");
            EpicLoginBtn.Content = LocalizationService.Get("Account_EpicLoginBtn");
            EpicLogoutBtn.Content = LocalizationService.Get("Account_EpicLogoutBtn");

            ApiRateLimitTitle.Text         = LocalizationService.Get("Account_ApiRateLimitTitle");
            ApiRateLimitRemainingLabel.Text = LocalizationService.Get("Account_ApiRateLimitRemaining");
            ApiRateLimitMaxLabel.Text       = LocalizationService.Get("Account_ApiRateLimitMax");
            CheckRateLimitBtn.Content       = LocalizationService.Get("Account_CheckRateLimit");
        }

        private void AccountPage_Loaded(object sender, RoutedEventArgs e)
        {
            LoadGitHubStatus();
            LoadEpicStatus();
        }





        private void LoadGitHubStatus()
        {
            var config = ConfigService.Load();
            bool hasToken = !string.IsNullOrEmpty(config.GitHubToken);

            if (hasToken)
            {
                string name = config.GitHubLoginMethod == "device"
                    ? $"@{config.GitHubUserName}"
                    : $"{config.GitHubToken[..Math.Min(4, config.GitHubToken.Length)]}****";
                SetGitHubConnected(string.Format(LocalizationService.Get("Account_ConnectedGH"), name));
            }
            else
            {
                SetGitHubDisconnected();
            }
        }

        private void SetGitHubConnected(string label)
        {
            GitHubStatusIcon.Glyph = "\uE73E";
            GitHubStatusIcon.Foreground = new SolidColorBrush(Colors.SeaGreen);
            GitHubStatusText.Text = label;

            GitHubLoginPanel.Visibility = Visibility.Collapsed;
            GitHubDisconnectMainBtn.Visibility = Visibility.Visible;


            DeviceCodePanel.Visibility = Visibility.Collapsed;
            StartDeviceFlowBtn.Visibility = Visibility.Visible;
            CancelDeviceFlowBtn.Visibility = Visibility.Collapsed;
            GitHubConnectBtn.Visibility = Visibility.Collapsed;
            GitHubDisconnectBtn.Visibility = Visibility.Collapsed;
        }

        private void SetGitHubDisconnected()
        {
            GitHubStatusIcon.Glyph = "\uE711";
            GitHubStatusIcon.Foreground = new SolidColorBrush(Colors.Tomato);
            GitHubStatusText.Text = LocalizationService.Get("Account_NotConnectedGH");

            GitHubLoginPanel.Visibility = Visibility.Visible;
            GitHubDisconnectMainBtn.Visibility = Visibility.Collapsed;
            GitHubTokenBox.Password = "";
            GitHubConnectBtn.Visibility = Visibility.Visible;
            GitHubDisconnectBtn.Visibility = Visibility.Collapsed;
        }



        private async void StartDeviceFlow_Click(object sender, RoutedEventArgs e)
        {
            StartDeviceFlowBtn.IsEnabled = false;
            StartDeviceFlowBtn.Content = LocalizationService.Get("Account_Fetching");

            var codeRes = await GitHubDeviceFlowService.RequestDeviceCodeAsync();

            if (codeRes == null)
            {
                StartDeviceFlowBtn.IsEnabled = true;
                StartDeviceFlowBtn.Content = LocalizationService.Get("Account_StartDeviceFlow");
                await ShowDialog(LocalizationService.Get("Common_Error"), LocalizationService.Get("Account_DeviceCodeFailed"));
                return;
            }


            _deviceVerificationUri = codeRes.verification_uri;
            _deviceUserCode = codeRes.user_code;
            DeviceUserCodeText.Text = codeRes.user_code;
            CopyDeviceCodeBtn.Content = LocalizationService.Get("Account_CopyCode");
            DeviceCodePanel.Visibility = Visibility.Visible;
            CancelDeviceFlowBtn.Visibility = Visibility.Visible;
            StartDeviceFlowBtn.Visibility = Visibility.Collapsed;


            Process.Start(new ProcessStartInfo(codeRes.verification_uri) { UseShellExecute = true });


            _deviceFlowCts = new CancellationTokenSource();
            DeviceFlowStatusText.Text = LocalizationService.Get("Account_WaitingAuth");
            DeviceFlowProgress.IsActive = true;

            var result = await GitHubDeviceFlowService.PollForTokenAsync(
                codeRes.device_code, codeRes.interval, _deviceFlowCts.Token);

            if (result.Success)
            {

                var (ok, userName) = await GitHubAuthService.VerifyTokenAsync(result.AccessToken);
                var config = ConfigService.Load();
                config.GitHubToken = result.AccessToken;
                config.GitHubLoginMethod = "device";
                config.GitHubUserName = ok ? userName : "";
                ConfigService.Save(config);

                LogService.Info("AccountPage", $"GitHub Device Flow ログイン成功: @{config.GitHubUserName}");
                SetGitHubConnected(string.Format(LocalizationService.Get("Account_ConnectedGH"), $"@{config.GitHubUserName}"));
            }
            else
            {

                DeviceCodePanel.Visibility = Visibility.Collapsed;
                StartDeviceFlowBtn.Visibility = Visibility.Visible;
                StartDeviceFlowBtn.IsEnabled = true;
                StartDeviceFlowBtn.Content = LocalizationService.Get("Account_StartDeviceFlow");
                CancelDeviceFlowBtn.Visibility = Visibility.Collapsed;

                if (!result.Error.Contains("キャンセル"))
                    await ShowDialog(LocalizationService.Get("Account_LoginFailed"), result.Error);
            }
        }

        private void CancelDeviceFlow_Click(object sender, RoutedEventArgs e)
        {
            _deviceFlowCts?.Cancel();
            DeviceCodePanel.Visibility = Visibility.Collapsed;
            StartDeviceFlowBtn.Visibility = Visibility.Visible;
            StartDeviceFlowBtn.IsEnabled = true;
            StartDeviceFlowBtn.Content = LocalizationService.Get("Account_StartDeviceFlow");
            CancelDeviceFlowBtn.Visibility = Visibility.Collapsed;
            DeviceFlowStatusText.Text = "";
        }

        private void CopyDeviceCode_Click(object sender, RoutedEventArgs e)
        {
            var dp = new DataPackage();
            dp.SetText(_deviceUserCode);
            Clipboard.SetContent(dp);
            CopyDeviceCodeBtn.Content = LocalizationService.Get("Account_CopiedCode");
        }

        private void OpenGitHubBrowser_Click(object sender, RoutedEventArgs e)
        {
            Process.Start(new ProcessStartInfo(_deviceVerificationUri) { UseShellExecute = true });
        }



        private async void GitHubConnect_Click(object sender, RoutedEventArgs e)
        {
            string token = GitHubTokenBox.Password.Trim();
            if (string.IsNullOrEmpty(token))
            {
                await ShowDialog(LocalizationService.Get("Account_InputError"), LocalizationService.Get("Account_TokenRequired"));
                return;
            }

            GitHubConnectBtn.IsEnabled = false;
            GitHubConnectBtn.Content = LocalizationService.Get("Account_Verifying");

            var (ok, result) = await GitHubAuthService.VerifyTokenAsync(token);

            if (ok)
            {
                var config = ConfigService.Load();
                config.GitHubToken = token;
                config.GitHubLoginMethod = "pat";
                config.GitHubUserName = result;
                ConfigService.Save(config);
                LogService.Info("AccountPage", $"GitHub PAT 接続成功: @{result}");
                SetGitHubConnected(string.Format(LocalizationService.Get("Account_ConnectedGH"), $"@{result}"));
            }
            else
            {
                LogService.Warn("AccountPage", $"GitHub PAT 接続失敗: {result}");
                GitHubConnectBtn.IsEnabled = true;
                GitHubConnectBtn.Content = LocalizationService.Get("Account_GitHubConnect");
                await ShowDialog(LocalizationService.Get("Account_ConnectFailed"), result);
            }
        }

        private async void GitHubDisconnect_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new ContentDialog
            {
                Title = LocalizationService.Get("Account_GitHubDisconnectTitle"),
                Content = LocalizationService.Get("Account_GitHubDisconnectContent"),
                PrimaryButtonText = LocalizationService.Get("Account_GitHubDisconnectPrimary"),
                CloseButtonText = LocalizationService.Get("Common_Cancel"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = this.XamlRoot
            };
            if (await dlg.ShowAsync() != ContentDialogResult.Primary) return;

            var config = ConfigService.Load();
            config.GitHubToken = "";
            config.GitHubLoginMethod = "";
            config.GitHubUserName = "";
            ConfigService.Save(config);
            LogService.Info("AccountPage", "GitHub 接続を解除");
            SetGitHubDisconnected();
        }


        private void LoadEpicStatus()
        {
            var config = ConfigService.Load();
            if (EpicLoginService.IsLoggedIn(config))
                SetEpicConnected(config.EpicDisplayName, config.EpicAccountId);
            else
                SetEpicDisconnected();
        }

        private void SetEpicConnected(string displayName, string accountId)
        {
            EpicStatusIcon.Glyph = "\uE73E";
            EpicStatusIcon.Foreground = new SolidColorBrush(Colors.SeaGreen);
            EpicStatusText.Text = string.Format(LocalizationService.Get("Account_EpicLoggedIn"), displayName);
            EpicDisplayNameText.Text = displayName;
            EpicAccountIdText.Text = $"Account ID: {accountId}";
            EpicProfilePanel.Visibility = Visibility.Visible;
            EpicLoginPanel.Visibility = Visibility.Collapsed;
            EpicLogoutBtn.Visibility = Visibility.Visible;
        }

        private void SetEpicDisconnected()
        {
            EpicStatusIcon.Glyph = "\uE711";
            EpicStatusIcon.Foreground = new SolidColorBrush(Colors.Tomato);
            EpicStatusText.Text = LocalizationService.Get("Account_EpicNotLoggedIn");
            EpicLoginStatusText.Text = LocalizationService.Get("Account_EpicLoginRequired");
            EpicProfilePanel.Visibility = Visibility.Collapsed;
            EpicLoginPanel.Visibility = Visibility.Visible;
            EpicLogoutBtn.Visibility = Visibility.Collapsed;
            EpicLoginBtn.IsEnabled = true;
        }

        private async void EpicLogin_Click(object sender, RoutedEventArgs e)
        {
            EpicLoginBtn.IsEnabled = false;
            var completion = new TaskCompletionSource<EpicLoginResult>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            var loginWindow = new EpicLoginWindow(result =>
                DispatcherQueue.TryEnqueue(() => completion.TrySetResult(result)));

            loginWindow.AppWindow.Resize(new Windows.Graphics.SizeInt32(500, 700));
            var displayArea = Microsoft.UI.Windowing.DisplayArea.GetFromWindowId(
                loginWindow.AppWindow.Id,
                Microsoft.UI.Windowing.DisplayAreaFallback.Nearest);
            if (displayArea != null)
            {
                loginWindow.AppWindow.Move(new Windows.Graphics.PointInt32(
                    displayArea.WorkArea.X + (displayArea.WorkArea.Width - 500) / 2,
                    displayArea.WorkArea.Y + (displayArea.WorkArea.Height - 700) / 2));
            }
            loginWindow.Activate();

            var result = await completion.Task;
            if (result.Success)
            {
                LogService.Info("AccountPage", $"Epic ログイン成功: {result.DisplayName} ({result.AccountId})");
                SetEpicConnected(result.DisplayName, result.AccountId);
            }
            else
            {
                SetEpicDisconnected();
                if (!result.Error.Contains("キャンセル", StringComparison.Ordinal))
                    await ShowDialog("Epicログイン失敗", result.Error);
            }
        }

        private async void EpicLogout_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new ContentDialog
            {
                Title = LocalizationService.Get("Account_EpicLogoutTitle"),
                Content = LocalizationService.Get("Account_EpicLogoutContent"),
                PrimaryButtonText = LocalizationService.Get("Account_EpicLogoutPrimary"),
                CloseButtonText = LocalizationService.Get("Common_Cancel"),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = XamlRoot
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

            EpicLoginService.Logout();
            SetEpicDisconnected();
            LogService.Info("AccountPage", "Epicアカウントの連携を解除");
        }

        private async void CheckRateLimit_Click(object sender, RoutedEventArgs e)
        {
            RateLimitRemaining.Text = LocalizationService.Get("Account_RateLimitFetching");
            RateLimitMax.Text = LocalizationService.Get("Account_RateLimitFetching");
            RateLimitResetText.Text = "";

            try
            {
                var client = GitHubAuthService.GetClient();
                var response = await client.GetAsync("https://api.github.com/rate_limit");
                if (!response.IsSuccessStatusCode)
                {
                    RateLimitRemaining.Text = LocalizationService.Get("Account_RateLimitError");
                    RateLimitMax.Text = "--";
                    return;
                }

                var data = await response.Content.ReadFromJsonAsync<RateLimitResponse>();
                if (data?.rate == null) return;

                int remaining = data.rate.remaining;
                int limit = data.rate.limit;
                long reset = data.rate.reset;

                RateLimitRemaining.Text = remaining.ToString("N0");
                RateLimitMax.Text = limit.ToString("N0");
                RateLimitBar.Maximum = limit;
                RateLimitBar.Value = remaining;

                var resetTime = DateTimeOffset.FromUnixTimeSeconds(reset).ToLocalTime();
                RateLimitResetText.Text = string.Format(LocalizationService.Get("Account_RateLimitReset"), resetTime.ToString("HH:mm:ss"));

                LogService.Info("AccountPage", $"GitHub API 残り: {remaining}/{limit}, リセット: {resetTime:HH:mm}");
            }
            catch (Exception ex)
            {
                RateLimitRemaining.Text = LocalizationService.Get("Account_RateLimitError");
                RateLimitMax.Text = "--";
                LogService.Error("AccountPage", "レートリミット確認エラー", ex);
            }
        }





        private async Task ShowDialog(string title, string message)
        {
            await new ContentDialog
            {
                Title = title,
                Content = message,
                CloseButtonText = "OK",
                XamlRoot = this.XamlRoot
            }.ShowAsync();
        }

        private class RateLimitResponse
        {
            public RateInfo? rate { get; set; }
        }
        private class RateInfo
        {
            public int remaining { get; set; }
            public int limit { get; set; }
            public long reset { get; set; }
        }
    }
}
