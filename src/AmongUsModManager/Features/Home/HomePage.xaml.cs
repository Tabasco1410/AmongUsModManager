using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using AmongUsModManager.Models;
using AmongUsModManager.Models.Services;
using AmongUsModManager.Services;

namespace AmongUsModManager.Pages
{
    public sealed partial class HomePage : Page
    {

        private HttpClient _http => GitHubAuthService.GetClient();
        private Action? _pendingConfirmAction;
        private Queue<string> _unregisteredFolders = new();
        private ReleaseItem? _detailTarget;

        // Increment this when introducing settings that should be announced after an update.
        private const int CurrentSettingsAnnouncementVersion = 1;

        private bool _initialized = false;
        private static bool _appUpdatePopupCheckInProgress;
        private static string? _lastAppUpdatePopupTag;

        public HomePage()
        {
            this.InitializeComponent();
            ApplyStrings();
            LocalizationService.LanguageChanged += ApplyStrings;
            this.Unloaded += (_, _) => LocalizationService.LanguageChanged -= ApplyStrings;
            LogService.Debug("HomePage", "ホームページを初期化しています");


            _cacheStatusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _cacheStatusTimer.Tick += (_, _) =>
            {
                UpdateCacheStatusUI();
                UpdateReleaseInfoCacheUI();
            };
        }

        private void ApplyStrings()
        {
            HomePageTitle.Text            = LocalizationService.Get("Home_Title");
            RateLimitBar.Title            = LocalizationService.Get("Home_RateLimitTitle");
            RateLimitDesc1.Text           = LocalizationService.Get("Home_RateLimitDesc1");
            RateLimitDesc2.Text           = LocalizationService.Get("Home_RateLimitDesc2");
            LocalInfoBar.Title            = LocalizationService.Get("Home_LocalInfoBarTitle");
            LocalInfoBarButton.Content    = LocalizationService.Get("Home_LocalInfoBarRegister");
            LaunchSectionTitle.Text       = LocalizationService.Get("Home_LaunchTitle");
            ModSelector.PlaceholderText   = LocalizationService.Get("Home_ModSelectorPlaceholder");
            OpenFolderBtn.Content         = LocalizationService.Get("Home_OpenFolder");
            LaunchBtn.Content             = LocalizationService.Get("Home_LaunchBtn");
            LaunchStatusTitle.Text        = LocalizationService.Get("Home_StatusTitle");
            LaunchStatusTargetLabel.Text  = LocalizationService.Get("Home_StatusTarget");
            ReleaseSectionTitle.Text      = LocalizationService.Get("Home_ReleaseSectionTitle");
            ReleaseSectionSubtitle.Text   = LocalizationService.Get("Home_ReleaseSectionSubtitle");
            ReleaseInfoRefreshBtn.Content = LocalizationService.Get("Home_ForceRefresh");
            ToolTipService.SetToolTip(ReleaseInfoRefreshBtn, LocalizationService.Get("Home_ForceRefreshTooltip"));
            ReleaseEmptyText.Text         = LocalizationService.Get("Home_ReleaseEmpty");
            AllReleaseSectionTitle.Text   = LocalizationService.Get("Home_AllReleaseSectionTitle");
            AllReleaseRefreshBtn.Content  = LocalizationService.Get("Home_ForceRefresh");
            ToolTipService.SetToolTip(AllReleaseRefreshBtn, LocalizationService.Get("Home_AllForceRefreshTooltip"));
            AllReleaseModFilter.PlaceholderText  = LocalizationService.Get("Home_FilterByMod");
            AllReleaseLatestOnly.Content         = LocalizationService.Get("Home_LatestOnly");
            AllReleasePeriodFilter.PlaceholderText = LocalizationService.Get("Home_FilterByPeriod");
            PageSizeLabel.Text            = LocalizationService.Get("Home_PageSizeLabel");
            AllReleaseEmptyText.Text      = LocalizationService.Get("Home_AllReleaseLoading");
            UpdateProgressDialog.CloseButtonText = LocalizationService.Get("Common_Close");
            AppUpdateDialog.Title                  = LocalizationService.Get("Home_AppUpdateTitle");
            AppUpdateDialog.PrimaryButtonText      = LocalizationService.Get("Home_AppUpdateDownload");
            AppUpdateDialog.SecondaryButtonText    = LocalizationService.Get("Home_AppUpdateSkip");
            AppUpdateDialog.CloseButtonText        = LocalizationService.Get("Home_AppUpdateLater");
            AppUpdateChangelogBar.Title   = LocalizationService.Get("Home_AppUpdateChangelog");
            AppUpdateChangelogBar.Message = LocalizationService.Get("Home_AppUpdateChangelogMsg");
            NewSettingsDialog.Title = LocalizationService.Get("Home_NewSettingsTitle");
            NewSettingsDialog.PrimaryButtonText = LocalizationService.Get("Home_OpenSettings");
            NewSettingsDialog.CloseButtonText = LocalizationService.Get("Common_Close");
            NewSettingsBody.Text = LocalizationService.Get("Home_NewSettingsMessage");
            RefreshFilterComboBoxes();
            RefreshLaunchOverview();
        }

        private void RefreshFilterComboBoxes()
        {
            int sortSel = AllReleaseSortFilter.SelectedIndex;
            AllReleaseSortFilter.Items.Clear();
            AllReleaseSortFilter.Items.Add(new ComboBoxItem { Content = LocalizationService.Get("Home_SortNewest"), Tag = "newest" });
            AllReleaseSortFilter.Items.Add(new ComboBoxItem { Content = LocalizationService.Get("Home_SortOldest"), Tag = "oldest" });
            AllReleaseSortFilter.Items.Add(new ComboBoxItem { Content = LocalizationService.Get("Home_SortByName"), Tag = "name" });
            AllReleaseSortFilter.SelectedIndex = sortSel >= 0 ? sortSel : 0;

            int periodSel = AllReleasePeriodFilter.SelectedIndex;
            AllReleasePeriodFilter.Items.Clear();
            AllReleasePeriodFilter.Items.Add(new ComboBoxItem { Content = LocalizationService.Get("Home_PeriodAll"),      Tag = "all",     IsSelected = true });
            AllReleasePeriodFilter.Items.Add(new ComboBoxItem { Content = LocalizationService.Get("Home_PeriodToday"),    Tag = "today" });
            AllReleasePeriodFilter.Items.Add(new ComboBoxItem { Content = LocalizationService.Get("Home_PeriodWeek"),     Tag = "week" });
            AllReleasePeriodFilter.Items.Add(new ComboBoxItem { Content = LocalizationService.Get("Home_PeriodMonth"),    Tag = "month" });
            AllReleasePeriodFilter.Items.Add(new ComboBoxItem { Content = LocalizationService.Get("Home_Period3Months"),  Tag = "3months" });
            AllReleasePeriodFilter.Items.Add(new ComboBoxItem { Content = LocalizationService.Get("Home_Period6Months"),  Tag = "6months" });
            AllReleasePeriodFilter.Items.Add(new ComboBoxItem { Content = LocalizationService.Get("Home_Period1Year"),    Tag = "1year" });
            AllReleasePeriodFilter.SelectedIndex = periodSel >= 0 ? periodSel : 0;

            int pageSel = AllReleasePageSizeFilter.SelectedIndex;
            AllReleasePageSizeFilter.Items.Clear();
            AllReleasePageSizeFilter.Items.Add(new ComboBoxItem { Content = string.Format(LocalizationService.Get("Home_ItemCount"), 10),  Tag = "10",  IsSelected = true });
            AllReleasePageSizeFilter.Items.Add(new ComboBoxItem { Content = string.Format(LocalizationService.Get("Home_ItemCount"), 20),  Tag = "20" });
            AllReleasePageSizeFilter.Items.Add(new ComboBoxItem { Content = string.Format(LocalizationService.Get("Home_ItemCount"), 50),  Tag = "50" });
            AllReleasePageSizeFilter.Items.Add(new ComboBoxItem { Content = string.Format(LocalizationService.Get("Home_ItemCount"), 100), Tag = "100" });
            AllReleasePageSizeFilter.Items.Add(new ComboBoxItem { Content = LocalizationService.Get("Home_PeriodAll"), Tag = "all" });
            AllReleasePageSizeFilter.SelectedIndex = pageSel >= 0 ? pageSel : 0;
        }

        protected override void OnNavigatedTo(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);
            _cacheStatusTimer.Start();
            RefreshLaunchOverview();

            if (!_initialized)
            {
                _initialized = true;
                _ = InitializeAsync();
            }
            else
            {
                _ = CheckAppUpdatePopupAsync();
            }
        }

        protected override void OnNavigatedFrom(Microsoft.UI.Xaml.Navigation.NavigationEventArgs e)
        {
            base.OnNavigatedFrom(e);
            _cacheStatusTimer.Stop();
        }

        private readonly DispatcherTimer _cacheStatusTimer;

        private async Task InitializeAsync()
        {
            LogService.Debug("HomePage", "初期化処理を開始しています");

            var cfg = ConfigService.Load();
            if (!string.IsNullOrEmpty(cfg?.ModDataPath))
                FolderSwapService.RecoverIfNeeded(cfg.ModDataPath);

            LoadModSelector();
            await CheckAppUpdatePopupAsync();
            if (await ShowNewSettingsAnnouncementAsync())
                return;
            LogService.Debug("HomePage", "すべてのModリリース一覧を自動的にロード中");
            await Task.WhenAll(LoadReleaseInfoAsync(), LoadAllReleasesAsync());
            LogService.Debug("HomePage", "初期化処理が完了しました");
        }

        private async Task<bool> ShowNewSettingsAnnouncementAsync()
        {
            var config = ConfigService.Load() ?? new AppConfig();
            if (config.LastSeenSettingsAnnouncementVersion >= CurrentSettingsAnnouncementVersion)
                return false;

            NewSettingsDialog.XamlRoot = XamlRoot;
            var result = await NewSettingsDialog.ShowAsync();
            config.LastSeenSettingsAnnouncementVersion = CurrentSettingsAnnouncementVersion;
            ConfigService.Save(config);

            if (result != ContentDialogResult.Primary)
                return false;

            if (App.MainWindowInstance is MainWindow mainWindow)
                mainWindow.NavigateToPage("Settings");
            return true;
        }


        private void LoadModSelector()
        {
            var config = ConfigService.Load();
            ModSelector.Items.Clear();
            if (config?.VanillaPaths != null)
                foreach (var info in config.VanillaPaths)
                    ModSelector.Items.Add(MakeModSelectorItem(info, config.Platform));

            bool restored = false;
            if (!string.IsNullOrEmpty(config?.LastLaunchModPath))
            {
                for (int i = 0; i < ModSelector.Items.Count; i++)
                {
                    if (ModSelector.Items[i] is ComboBoxItem ci &&
                        ci.Tag is VanillaPathInfo vi &&
                        string.Equals(vi.Path, config.LastLaunchModPath, StringComparison.OrdinalIgnoreCase))
                    {
                        ModSelector.SelectedIndex = i;
                        restored = true;
                        break;
                    }
                }
            }
            if (!restored && ModSelector.Items.Count > 0) ModSelector.SelectedIndex = 0;

            _unregisteredFolders.Clear();
            if (!string.IsNullOrEmpty(config?.ModDataPath) && Directory.Exists(config.ModDataPath))
            {
                foreach (var dir in Directory.GetDirectories(config.ModDataPath))
                {
                    if (!File.Exists(Path.Combine(dir, "Among Us.exe"))) continue;
                    bool registered = config.VanillaPaths?.Any(v =>
                        string.Equals(Path.GetFullPath(v.Path).TrimEnd('\\'),
                                      Path.GetFullPath(dir).TrimEnd('\\'),
                                      StringComparison.OrdinalIgnoreCase)) ?? false;
                    if (!registered) _unregisteredFolders.Enqueue(dir);
                }
            }
            ShowNextBanner();
            RefreshLaunchOverview();
        }

        private void ModSelector_SelectionChanged(object sender, SelectionChangedEventArgs e)
            => RefreshLaunchOverview();

        private void RefreshLaunchOverview()
        {
            var selected = (ModSelector.SelectedItem as ComboBoxItem)?.Tag as VanillaPathInfo;

            LaunchStatusTarget.Text = selected?.Name ?? LocalizationService.Get("Home_NoGameFolder");
            LaunchStatusPath.Text = selected?.Path ?? "";
        }

        private void ShowNextBanner()
        {
            if (_unregisteredFolders.Count == 0) { LocalInfoBar.IsOpen = false; return; }
            string folder = _unregisteredFolders.Peek();
            LocalInfoBar.Message = $"「{Path.GetFileName(folder)}」を登録しますか？";
            _pendingConfirmAction = () =>
            {
                var config = ConfigService.Load();
                config.VanillaPaths.Add(new VanillaPathInfo
                {
                    Name = Path.GetFileName(folder),
                    Path = folder,
                    CurrentVersion = "Unknown"
                });
                ConfigService.Save(config);
                ModSelector.Items.Add(new ComboBoxItem { Content = Path.GetFileName(folder), Tag = new VanillaPathInfo { Name = Path.GetFileName(folder), Path = folder } });
            };
            LocalInfoBar.IsOpen = true;
        }

        private void LocalInfoBarButton_Click(object sender, RoutedEventArgs e)
        { _pendingConfirmAction?.Invoke(); _unregisteredFolders.Dequeue(); ShowNextBanner(); }

        private void LocalInfoBar_CloseButtonClick(InfoBar sender, object args)
        { _unregisteredFolders.Dequeue(); ShowNextBanner(); }


        private System.Diagnostics.Process? _gameProcess;

        private const string SteamAppId = "945360";
        private const string SteamAppIdFileName = "steam_appid.txt";

        private static bool HasBepInEx(string path) =>
            File.Exists(Path.Combine(path, "BepInEx", "core", "BepInEx.Unity.IL2CPP.dll"));

        private async void LaunchButton_Click(object sender, RoutedEventArgs e)
        {
            if (ModSelector.SelectedItem is not ComboBoxItem item) return;

            var selectedInfo = item.Tag as AmongUsModManager.Models.VanillaPathInfo;
            string path = selectedInfo?.Path ?? item.Tag?.ToString() ?? "";
            string exe = Path.Combine(path, "Among Us.exe");
            LogService.Info("HomePage", $"ゲーム起動: {exe}");

            if (!File.Exists(exe))
            {
                LogService.Warn("HomePage", $"実行ファイルが見つかりません: {exe}");
                return;
            }

            if (selectedInfo != null &&
                !string.IsNullOrEmpty(selectedInfo.GitHubOwner) &&
                _releaseInfoCache != null)
            {
                var releaseItem = _releaseInfoCache.FirstOrDefault(r =>
                    r.OriginalMod != null &&
                    string.Equals(r.OriginalMod.Path, selectedInfo.Path, StringComparison.OrdinalIgnoreCase));
                if (releaseItem?.CanUpdate == true)
                {
                    LogService.Info("HomePage", $"起動前更新確認: {selectedInfo.Name} → {releaseItem.LatestTag}");
                    if (releaseItem.IsPreRelease)
                    {
                        var preReleaseDlg = new ContentDialog
                        {
                            Title = "プレリリースの更新確認",
                            Content = $"{selectedInfo.Name} のプレリリース {releaseItem.LatestTag} が見つかりました。\n" +
                                      "プレリリースは正式リリース前のバージョンです。更新してから起動しますか？",
                            PrimaryButtonText = "更新して起動",
                            SecondaryButtonText = "更新せず起動",
                            CloseButtonText = LocalizationService.Get("Common_Cancel"),
                            DefaultButton = ContentDialogButton.Primary,
                            XamlRoot = this.XamlRoot
                        };
                        var preReleaseResult = await preReleaseDlg.ShowAsync();
                        if (preReleaseResult == ContentDialogResult.Primary)
                        {
                            await PerformUpdateAsync(releaseItem, preReleaseConfirmed: true);
                            return;
                        }
                        if (preReleaseResult != ContentDialogResult.Secondary)
                            return;
                    }
                    else
                    {
                        var updateDlg = new ContentDialog
                        {
                            Title   = LocalizationService.Get("Home_LaunchUpdateTitle"),
                            Content = string.Format(LocalizationService.Get("Home_LaunchUpdateContent"),
                                                    selectedInfo.Name, releaseItem.LatestTag),
                            PrimaryButtonText   = LocalizationService.Get("Home_DetailUpdate"),
                            SecondaryButtonText = LocalizationService.Get("Home_LaunchAnyway"),
                            CloseButtonText     = LocalizationService.Get("Common_Cancel"),
                            DefaultButton       = ContentDialogButton.Primary,
                            XamlRoot            = this.XamlRoot
                        };
                        var updateResult = await updateDlg.ShowAsync();
                        if (updateResult == ContentDialogResult.Primary)
                        {
                            await PerformUpdateAsync(releaseItem);
                            return;
                        }
                        else if (updateResult == ContentDialogResult.None)
                        {
                            return;
                        }
                    }
                }
            }

            var config = ConfigService.Load();
            string folderPlatform = !string.IsNullOrEmpty(selectedInfo?.Platform)
                ? selectedInfo.Platform
                : config.Platform;
            RefreshLaunchOverview();
            if (folderPlatform == "Epic")
            {
                await new ContentDialog
                {
                    Title = "Epic Games",
                    Content = "Epic版のAmong UsはEpic Games Launcherから起動してください。",
                    CloseButtonText = LocalizationService.Get("Common_Close"),
                    XamlRoot = XamlRoot
                }.ShowAsync();
                return;
            }

            if (folderPlatform == "Steam")
            {
                string appIdPath = Path.Combine(path, SteamAppIdFileName);
                if (!File.Exists(appIdPath))
                {
                    try
                    {
                        File.WriteAllText(appIdPath, SteamAppId);
                        LogService.Info("HomePage", $"steam_appid.txt を自動生成しました: {appIdPath}");
                    }
                    catch (Exception ex)
                    {
                        LogService.Warn("HomePage", $"steam_appid.txt の生成に失敗: {ex.Message}");
                    }
                }
                else
                {

                    try
                    {
                        string existing = File.ReadAllText(appIdPath).Trim();
                        if (existing != SteamAppId)
                        {
                            File.WriteAllText(appIdPath, SteamAppId);
                            LogService.Info("HomePage", $"steam_appid.txt の内容を修正しました ({existing} → {SteamAppId})");
                        }
                        else
                        {
                            LogService.Debug("HomePage", $"steam_appid.txt 確認済み: {appIdPath}");
                        }
                    }
                    catch (Exception ex)
                    {
                        LogService.Warn("HomePage", $"steam_appid.txt の読み取りに失敗: {ex.Message}");
                    }
                }
            }



            LaunchBtn.IsEnabled = false;
            LaunchBtn.Content = "⏳  起動中...";


            string modName = (item.Tag as VanillaPathInfo)?.Name ?? item.Content?.ToString() ?? "Unknown";
            LaunchHistoryService.Add(modName);
            var launchConfig = ConfigService.Load();
            launchConfig.LastLaunchTime = DateTime.Now;
            launchConfig.LastLaunchModPath = path;
            ConfigService.Save(launchConfig);
            LogService.Info("HomePage", $"起動履歴記録: {modName}");

            try
            {
                string bepinexDll2 = Path.Combine(path, "BepInEx", "core", "BepInEx.Unity.IL2CPP.dll");
                string dotnetDir2 = Path.Combine(path, "dotnet");
                string coreclrPath2 = Path.Combine(path, "dotnet", "coreclr.dll");

                var argParts2 = new List<string>();
                if (File.Exists(bepinexDll2))
                {
                    DoorstopLaunchHelper.EnsureIgnoreDisableSwitch(path);
                    argParts2.Add("--doorstop-enabled");
                    argParts2.Add("true");
                    argParts2.Add("--doorstop-target-assembly");
                    argParts2.Add(DoorstopLaunchHelper.QuoteArg(bepinexDll2));
                    argParts2.Add("--doorstop-clr-corlib-dir");
                    argParts2.Add(DoorstopLaunchHelper.QuoteArg(dotnetDir2));
                    argParts2.Add("--doorstop-clr-runtime-coreclr-path");
                    argParts2.Add(DoorstopLaunchHelper.QuoteArg(coreclrPath2));
                    LogService.Info("HomePage", $"Doorstop 引数を追加: {bepinexDll2}");
                }

                var psi = new ProcessStartInfo(exe)
                {
                    WorkingDirectory = path,
                    UseShellExecute = true,
                    Arguments = argParts2.Count > 0 ? string.Join(" ", argParts2) : ""
                };
                _gameProcess = Process.Start(psi);
                LogService.Info("HomePage", $"Among Us プロセス起動 PID={_gameProcess?.Id}");


                await Task.Delay(2000);
                if (_gameProcess != null && !_gameProcess.HasExited)
                {
                    LaunchBtn.Content = "🎮  プレイ中";
                    _ = WatchGameProcessAsync(_gameProcess);
                }
                else
                {
                    ResetLaunchButton();
                }
            }
            catch (Exception ex)
            {
                LogService.Error("HomePage", "ゲーム起動エラー", ex);
                ResetLaunchButton();
                await new ContentDialog
                {
                    Title = "起動エラー",
                    Content = ex.Message,
                    CloseButtonText = "OK",
                    XamlRoot = this.XamlRoot
                }.ShowAsync();
            }
        }

        private async Task WatchGameProcessAsync(System.Diagnostics.Process proc)
        {
            try
            {
                await Task.Run(() => proc.WaitForExit());
                LogService.Info("HomePage", $"Among Us プロセス終了 ExitCode={proc.ExitCode}");
            }
            catch (Exception ex)
            {
                LogService.Warn("HomePage", $"プロセス監視エラー: {ex.Message}");
            }
            finally
            {
                DispatcherQueue.TryEnqueue(ResetLaunchButton);
            }
        }

        private static async Task<Process?> WaitForGameProcessAsync(TimeSpan timeout)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < deadline)
            {
                var processes = Process.GetProcessesByName("Among Us");
                if (processes.Length > 0)
                {
                    for (int i = 1; i < processes.Length; i++)
                        processes[i].Dispose();
                    return processes[0];
                }

                await Task.Delay(1000);
            }

            return null;
        }

        private static ComboBoxItem MakeModSelectorItem(VanillaPathInfo info, string fallbackPlatform)
        {
            string plat = !string.IsNullOrEmpty(info.Platform) ? info.Platform : fallbackPlatform;
            string platLabel = plat switch
            {
                "Epic"    => "Epic",
                "Steam"   => "Steam",
                "MSStore" => "MS Store",
                "Itch"    => "itch.io",
                "Manual"  => "手動",
                _         => ""
            };

            var nameBlock = new TextBlock
            {
                Text              = info.Name,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (string.IsNullOrEmpty(platLabel))
                return new ComboBoxItem { Content = nameBlock, Tag = info };

            var platBlock = new TextBlock
            {
                Text              = platLabel,
                FontSize          = 11,
                Opacity           = 0.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin            = new Microsoft.UI.Xaml.Thickness(6, 0, 0, 0)
            };
            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            panel.Children.Add(nameBlock);
            panel.Children.Add(platBlock);
            return new ComboBoxItem { Content = panel, Tag = info };
        }

        private void ResetLaunchButton()
        {
            LaunchBtn.IsEnabled = true;
            LaunchBtn.Content = "▶  ゲームを起動";
            _gameProcess      = null;
        }

        private async void OpenFolderButton_Click(object sender, RoutedEventArgs e)
        {
            if (ModSelector.SelectedItem is ComboBoxItem item)
            {
                var info = item.Tag as AmongUsModManager.Models.VanillaPathInfo;
                string path = info?.Path ?? item.Tag?.ToString() ?? "";
                if (Directory.Exists(path))
                    await Windows.System.Launcher.LaunchFolderPathAsync(path);
            }
        }



        private static List<ReleaseItem>? _releaseInfoCache = null;
        private static DateTime _releaseInfoCachedAt = DateTime.MinValue;

        private async void ReleaseInfoForceRefresh_Click(object sender, RoutedEventArgs e)
        {
            LogService.Info("HomePage", "インストール済みリリース情報 手動強制更新");
            _releaseInfoCache = null;
            _releaseInfoCachedAt = DateTime.MinValue;
            ReleaseInfoRefreshBtn.IsEnabled = false;
            await LoadReleaseInfoAsync();
            ReleaseInfoRefreshBtn.IsEnabled = true;
        }

        private async Task LoadReleaseInfoAsync()
        {
            UpdateLoadingRing.IsActive = true;
            ReleaseEmptyText.Text = LocalizationService.Get("Home_AllReleaseLoading");
            LogService.Info("HomePage", "リリース情報を取得開始します");


            if (_releaseInfoCache != null && DateTime.Now - _releaseInfoCachedAt < CacheTtl)
            {
                LogService.Debug("HomePage", "インストール済みリリース情報: キャッシュを使用");
                var sorted0 = _releaseInfoCache.OrderByDescending(i => i.CanUpdate).ThenByDescending(i => i.CanInstall).ToList();
                ReleaseListView.ItemsSource = sorted0;
                ReleaseEmptyText.Text = sorted0.Count == 0
                    ? LocalizationService.Get("Home_ReleaseEmpty")
                    : "";
                ReleaseEmptyText.Visibility = sorted0.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                UpdateLoadingRing.IsActive = false;
                UpdateReleaseInfoCacheUI();
                return;
            }

            var config = ConfigService.Load();
            var mods = config?.VanillaPaths ?? new List<VanillaPathInfo>();
            var currentModPaths = new HashSet<string>(
                mods.Select(mod => mod.Path), StringComparer.OrdinalIgnoreCase);
            var items = _releaseInfoCache != null
                ? _releaseInfoCache
                    .Where(item => item.OriginalMod != null
                        && currentModPaths.Contains(item.OriginalMod.Path))
                    .ToList()
                : new List<ReleaseItem>();
            var releaseTasks = mods.Select(LoadReleaseItemAsync)
                .ToList();

            while (releaseTasks.Count > 0)
            {
                var completedTask = await Task.WhenAny(releaseTasks);
                releaseTasks.Remove(completedTask);
                var item = await completedTask;
                if (item != null)
                {
                    int existingIndex = items.FindIndex(existing =>
                        string.Equals(existing.OriginalMod?.Path, item.OriginalMod?.Path,
                            StringComparison.OrdinalIgnoreCase));
                    if (existingIndex >= 0)
                        items[existingIndex] = item;
                    else
                        items.Add(item);
                }

                var partialResults = items
                    .OrderByDescending(i => i.CanUpdate)
                    .ThenByDescending(i => i.CanInstall)
                    .ToList();
                ReleaseListView.ItemsSource = partialResults;
                ReleaseEmptyText.Visibility = partialResults.Count == 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }

            var sorted = items.OrderByDescending(i => i.CanUpdate).ThenByDescending(i => i.CanInstall).ToList();
            _releaseInfoCache = sorted;
            _releaseInfoCachedAt = DateTime.Now;

            ReleaseListView.ItemsSource = sorted;
            ReleaseEmptyText.Text = sorted.Count == 0
                ? LocalizationService.Get("Home_ReleaseEmpty")
                : "";
            ReleaseEmptyText.Visibility = sorted.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            UpdateLoadingRing.IsActive = false;
            UpdateReleaseInfoCacheUI();
            LogService.Info("HomePage", $"リリース情報の取得が完了しました。{sorted.Count}件");
        }

        private async Task<ReleaseItem?> LoadReleaseItemAsync(VanillaPathInfo mod)
        {
            if (string.IsNullOrEmpty(mod.GitHubOwner) || string.IsNullOrEmpty(mod.GitHubRepo))
                return MakeReleaseItem(mod, "未連携", Colors.Gray, Colors.Gray, false, false);

            try
            {
                var releases = await ModReleaseService.GetReleasesAsync(
                    _http, mod.GitHubOwner, mod.GitHubRepo);
                var release = releases?.FirstOrDefault(candidate =>
                    !candidate.draft && !string.IsNullOrWhiteSpace(candidate.tag_name));
                if (release == null) return null;
                var currentRelease = releases?.FirstOrDefault(candidate =>
                    !candidate.draft
                    && string.Equals(candidate.tag_name, mod.CurrentVersion, StringComparison.OrdinalIgnoreCase));
                bool isNebula = ModReleaseService.IsNebulaRepository(mod.GitHubOwner, mod.GitHubRepo);

                bool notInstalled = string.IsNullOrEmpty(mod.CurrentVersion);
                bool hasUpdate = !notInstalled && mod.CurrentVersion != "Unknown"
                    && release.tag_name != mod.CurrentVersion;
                bool isUnknownVersion = mod.CurrentVersion == "Unknown";
                LogService.Debug("HomePage", $"{mod.Name}: current={mod.CurrentVersion}, latest={release.tag_name}, hasUpdate={hasUpdate}");

                var item = new ReleaseItem
                {
                    ModName = mod.Name,
                    LatestTag = release.tag_name,
                    LatestDisplayVersion = isNebula ? release.DisplayTitle : release.tag_name,
                    CurrentVersion = notInstalled ? "未インストール"
                        : isUnknownVersion ? "バージョン不明"
                        : isNebula && currentRelease != null ? currentRelease.DisplayTitle
                        : (mod.CurrentVersion ?? "不明"),
                    PublishedAt = release.published_at?.ToString("yyyy/MM/dd") ?? "",
                    ReleaseBody = release.body ?? "",
                    DownloadUrl = release.assets?.FirstOrDefault()?.browser_download_url ?? "",
                    IsPreRelease = release.prerelease,
                    OriginalMod = mod,
                    CanUpdate = hasUpdate && !notInstalled,
                    CanInstall = notInstalled
                };
                if (notInstalled)
                {
                    item.BadgeText = "未インストール";
                    item.BadgeColor = new SolidColorBrush(Colors.SteelBlue);
                    item.StatusColor = new SolidColorBrush(Colors.SteelBlue);
                }
                else if (isUnknownVersion)
                {
                    item.BadgeText = "バージョン不明";
                    item.BadgeColor = new SolidColorBrush(Colors.SlateGray);
                    item.StatusColor = new SolidColorBrush(Colors.SlateGray);
                }
                else if (hasUpdate && release.prerelease)
                {
                    item.BadgeText = "プレリリース更新あり";
                    item.BadgeColor = new SolidColorBrush(Colors.MediumPurple);
                    item.StatusColor = new SolidColorBrush(Colors.MediumPurple);
                }
                else if (hasUpdate)
                {
                    item.BadgeText = "更新あり";
                    item.BadgeColor = new SolidColorBrush(Colors.DarkOrange);
                    item.StatusColor = new SolidColorBrush(Colors.Orange);
                }
                else
                {
                    item.BadgeText = "最新";
                    item.BadgeColor = new SolidColorBrush(Colors.SeaGreen);
                    item.StatusColor = new SolidColorBrush(Colors.SeaGreen);
                }
                return item;
            }
            catch (Exception ex)
            {
                LogService.Error("HomePage", $"{mod.Name} リリース取得エラー", ex);
                if (IsRateLimitError(ex))
                {
                    ShowRateLimitBanner();
                    return MakeReleaseItem(mod, "制限中", Colors.Orange, Colors.Orange, false, false);
                }
                return MakeReleaseItem(mod, "エラー", Colors.Tomato, Colors.Red, false, false);
            }
        }

        private void UpdateReleaseInfoCacheUI()
        {
            if (_releaseInfoCachedAt == DateTime.MinValue)
            {
                ReleaseLastUpdatedText.Text = LocalizationService.Get("Home_LastChecked");
                ReleaseCacheStatusText.Text = "";
                return;
            }
            ReleaseLastUpdatedText.Text = string.Format(LocalizationService.Get("Home_LastCheckedAt"), _releaseInfoCachedAt.ToString("HH:mm:ss"));
            var elapsed = DateTime.Now - _releaseInfoCachedAt;
            if (elapsed >= CacheTtl)
                ReleaseCacheStatusText.Text = "（更新可能）";
            else
            {
                int rem = (int)(CacheTtl - elapsed).TotalSeconds;
                ReleaseCacheStatusText.Text = rem >= 60
                    ? $"（次の更新まで {rem / 60}分{rem % 60}秒）"
                    : $"（次の更新まで {rem}秒）";
            }
        }

        private ReleaseItem MakeReleaseItem(VanillaPathInfo mod, string badge,
            Windows.UI.Color badgeColor, Windows.UI.Color statusColor, bool canUpdate, bool canInstall)
            => new ReleaseItem
            {
                ModName = mod.Name,
                LatestTag = badge,
                LatestDisplayVersion = badge,
                CurrentVersion = mod.CurrentVersion ?? "不明",
                OriginalMod = mod,
                CanUpdate = canUpdate,
                CanInstall = canInstall,
                BadgeText = badge,
                BadgeColor = new SolidColorBrush(badgeColor),
                StatusColor = new SolidColorBrush(statusColor)
            };

        private static bool IsRateLimitError(Exception ex)
        {

            if (ex is System.Net.Http.HttpRequestException hre)
            {
                string msg = hre.Message ?? "";
                return msg.Contains("403") || msg.Contains("rate limit", StringComparison.OrdinalIgnoreCase);
            }
            return ex.Message.Contains("403") || ex.Message.Contains("rate limit", StringComparison.OrdinalIgnoreCase);
        }

        private void ShowRateLimitBanner()
        {

            if (RateLimitBar.IsOpen) return;
            RateLimitBar.IsOpen = true;
            LogService.Warn("HomePage", "GitHub APIレートリミット到達");
        }

        private void RecheckUpdates_Click(object sender, RoutedEventArgs e) => _ = LoadReleaseInfoAsync();

        private void ReleaseItem_Click(object sender, ItemClickEventArgs e)
        { if (e.ClickedItem is ReleaseItem item) _ = ShowDetailAsync(item); }

        private void ReleaseDetail_Click(object sender, RoutedEventArgs e)
        { if (sender is Button btn && btn.Tag is ReleaseItem item) _ = ShowDetailAsync(item); }

        private async Task ShowDetailAsync(ReleaseItem item)
        {
            _detailTarget = item;
            DetailModName.Text = item.ModName;
            DetailTag.Text = item.IsPreRelease
                ? item.LatestDisplayVersion + " ・プレリリース"
                : item.LatestDisplayVersion;
            DetailDate.Text = item.PublishedAt;

            bool isDark = ActualTheme == Microsoft.UI.Xaml.ElementTheme.Dark;
            string mdHtml = MarkdownHelper.ToHtml(item.ReleaseBody, isDark);
            await DetailBodyWebView.EnsureCoreWebView2Async();
            DetailBodyWebView.NavigateToString(mdHtml);
            ReleaseDetailDialog.PrimaryButtonText = item.CanUpdate ? LocalizationService.Get("Home_DetailUpdate") : "";
            ReleaseDetailDialog.SecondaryButtonText = item.CanInstall ? LocalizationService.Get("Home_DetailInstall") : LocalizationService.Get("Home_DetailFileDL");
            ReleaseDetailDialog.CloseButtonText = LocalizationService.Get("Common_Close");
            ReleaseDetailDialog.XamlRoot = this.XamlRoot;

            var result = await ReleaseDetailDialog.ShowAsync();
            if (result == ContentDialogResult.Primary && item.CanUpdate)
                await PerformUpdateAsync(item);
            else if (result == ContentDialogResult.Secondary)
            {
                if (item.CanInstall) NavigateToInstall();
                else if (!string.IsNullOrEmpty(item.DownloadUrl))
                    Process.Start(new ProcessStartInfo(item.DownloadUrl) { UseShellExecute = true });
            }
        }

        private async void QuickUpdate_Click(object sender, RoutedEventArgs e)
        { if (sender is Button btn && btn.Tag is ReleaseItem item) await PerformUpdateAsync(item); }

        private async Task PerformUpdateAsync(ReleaseItem item, bool preReleaseConfirmed = false)
        {
            if (item.IsPreRelease && !preReleaseConfirmed)
            {
                var preReleaseDlg = new ContentDialog
                {
                    Title = "プレリリースの更新確認",
                    Content = $"{item.ModName} のプレリリース {item.LatestTag} に更新しますか？\n" +
                              "プレリリースは正式リリース前のバージョンです。",
                    PrimaryButtonText = "更新する",
                    CloseButtonText = "今回は更新しない",
                    DefaultButton = ContentDialogButton.Close,
                    XamlRoot = this.XamlRoot
                };
                if (await preReleaseDlg.ShowAsync() != ContentDialogResult.Primary)
                    return;
            }

            UpdateProgressDialog.Title = string.Format(LocalizationService.Get("Home_UpdatingMod"), item.ModName);
            UpdateStatusText.Text = LocalizationService.Get("Home_UpdateReady");
            UpdateProgressBar.IsIndeterminate = true;
            UpdateProgressDialog.XamlRoot = this.XamlRoot;
            _ = UpdateProgressDialog.ShowAsync();
            LogService.Info("HomePage", $"{item.ModName} から {item.LatestTag} へのアップデートを開始します");
            try
            {
                var libPage = new LibraryPage();
                await libPage.PerformUpdateLogic(item.OriginalMod, item.LatestTag);
                var config = ConfigService.Load();
                var target = config.VanillaPaths.FirstOrDefault(v => v.Path == item.OriginalMod.Path);
                if (target != null) { target.CurrentVersion = item.LatestTag; ConfigService.Save(config); }
                NotificationService.Push($"{item.ModName} を更新しました", $"{item.CurrentVersion} → {item.LatestTag}", NotificationKind.Update, "Library");
                LogService.Info("HomePage", $"アップデート完了: {item.ModName}");
                UpdateStatusText.Text = LocalizationService.Get("Home_UpdateDone");
                await Task.Delay(800);
            }
            catch (Exception ex)
            {
                LogService.Error("HomePage", $"アップデートエラー: {item.ModName}", ex);
                UpdateStatusText.Text = $"エラー: {ex.Message}";
                await Task.Delay(2000);
            }
            finally { UpdateProgressDialog.Hide(); await LoadReleaseInfoAsync(); }
        }

        private void QuickInstall_Click(object sender, RoutedEventArgs e) => NavigateToInstall();
        private void NavigateToInstall()
        { if (App.MainWindowInstance is MainWindow mw) mw.NavigateToPendingPage("ModInstall"); }


        private List<AllReleaseItem> _allReleaseRaw = new();
        private bool _isLoadingAllReleases;

        private static List<AllReleaseItem>? _allReleaseCache = null;
        private static DateTime _allReleaseCachedAt = DateTime.MinValue;


        private static readonly TimeSpan CacheTtl = TimeSpan.FromMinutes(5);


        private async void LoadAllReleases_Click(object sender, RoutedEventArgs e)
            => await LoadAllReleasesAsync();


        private async void AllReleaseForceRefresh_Click(object sender, RoutedEventArgs e)
        {
            LogService.Info("HomePage", "全Modリリース一覧 手動強制更新");

            _allReleaseCache = null;
            _allReleaseCachedAt = DateTime.MinValue;
            AllReleaseRefreshBtn.IsEnabled = false;
            await LoadAllReleasesAsync();
            AllReleaseRefreshBtn.IsEnabled = true;
        }

        private async Task LoadAllReleasesAsync()
        {
            AllReleaseLoadingRing.IsActive = true;
            _isLoadingAllReleases = true;
            AllReleaseEmptyText.Text = LocalizationService.Get("Home_AllReleaseLoading");
            AllReleaseEmptyText.Visibility = Visibility.Visible;


            if (_allReleaseCache != null && DateTime.Now - _allReleaseCachedAt < CacheTtl)
            {
                LogService.Debug("HomePage", "全Modリリース一覧: キャッシュを使用");
                _allReleaseRaw = new List<AllReleaseItem>(_allReleaseCache);
                RebuildModFilterFromCache();
                _isLoadingAllReleases = false;
                AllReleaseLoadingRing.IsActive = false;
                ApplyAllReleaseFilter();
                UpdateCacheStatusUI();
                return;
            }

            _allReleaseRaw.Clear();
            AllReleaseModFilter.Items.Clear();
            AllReleaseModFilter.Items.Add(new ComboBoxItem { Content = "すべて", Tag = "all" });
            LogService.Info("HomePage", "全Modリリース一覧取得開始");
            LogService.Debug("HomePage", $"対象Mod数: {ModInstallPage.SupportedMods.Count}");

            var pendingReleaseTasks = ModInstallPage.SupportedMods.Select(async mod =>
            {
                LogService.Debug("HomePage", $"リリース取得中: {mod.Name} ({mod.Owner}/{mod.Repository})");
                try
                {
                    var releases = await ModReleaseService.GetReleasesAsync(
                        _http, mod.Owner, mod.Repository);
                    if (releases == null || releases.Count == 0)
                    {
                        LogService.Warn("HomePage", $"  → リリースなし: {mod.Name}");
                        return (Mod: mod, Items: new List<AllReleaseItem>(), Succeeded: false);
                    }

                    LogService.Debug("HomePage", $"  → 取得成功: {releases.Count}件");
                    var items = releases.Select((release, index) => new AllReleaseItem
                    {
                        ModName = mod.Name,
                        TagName = release.tag_name,
                        DisplayTitle = ModReleaseService.IsNebulaRepository(mod.Owner, mod.Repository)
                            ? release.DisplayTitle
                            : release.tag_name,
                        PublishedAt = release.published_at?.ToString("yyyy/MM/dd") ?? "",
                        PublishedAtDate = release.published_at,
                        GitHubRepo = $"{mod.Owner}/{mod.Repository}",
                        ModType = mod.IsReactor ? "Reactor" : "Mod",
                        ReleaseBody = release.body ?? "",
                        ReleaseUrl = release.html_url ?? $"https://github.com/{mod.Owner}/{mod.Repository}/releases",
                        IsLatest = index == 0,
                        IsPreRelease = release.prerelease,
                        StatusColor = index == 0
                            ? new SolidColorBrush(Colors.SeaGreen)
                            : new SolidColorBrush(Colors.Gray),
                        TypeColor = mod.IsReactor
                            ? new SolidColorBrush(Colors.MediumPurple)
                            : new SolidColorBrush(Colors.SteelBlue)
                    }).ToList();
                    return (Mod: mod, Items: items, Succeeded: true);
                }
                catch (Exception ex)
                {
                    LogService.Error("HomePage", $"全リリース取得エラー: {mod.Name}", ex);
                    if (IsRateLimitError(ex)) ShowRateLimitBanner();
                    return (Mod: mod, Items: new List<AllReleaseItem>(), Succeeded: false);
                }
            }).ToList();

            int successCount = 0;
            int errorCount = 0;
            while (pendingReleaseTasks.Count > 0)
            {
                var completedTask = await Task.WhenAny(pendingReleaseTasks);
                pendingReleaseTasks.Remove(completedTask);
                var result = await completedTask;
                _allReleaseRaw.AddRange(result.Items);
                if (result.Succeeded)
                {
                    successCount++;
                    AllReleaseModFilter.Items.Add(new ComboBoxItem
                    {
                        Content = result.Mod.Name,
                        Tag = result.Mod.Name
                    });
                }
                else
                {
                    errorCount++;
                }

                ApplyAllReleaseFilter();
            }

            _allReleaseCache = new List<AllReleaseItem>(_allReleaseRaw);
            _allReleaseCachedAt = DateTime.Now;

            _isLoadingAllReleases = false;
            AllReleaseLoadingRing.IsActive = false;
            ApplyAllReleaseFilter();
            UpdateCacheStatusUI();
            LogService.Info("HomePage", $"全Modリリース一覧取得完了: 成功={successCount} 件, エラー={errorCount} 件, 合計={_allReleaseRaw.Count} 件");
        }


        private void RebuildModFilterFromCache()
        {
            AllReleaseModFilter.Items.Clear();
            AllReleaseModFilter.Items.Add(new ComboBoxItem { Content = "すべて", Tag = "all" });
            foreach (var modName in _allReleaseRaw.Select(item => item.ModName).Distinct())
                AllReleaseModFilter.Items.Add(new ComboBoxItem { Content = modName, Tag = modName });
        }


        private void UpdateCacheStatusUI()
        {
            if (_allReleaseCachedAt == DateTime.MinValue)
            {
                AllReleaseLastUpdatedText.Text = LocalizationService.Get("Home_LastChecked");
                AllReleaseCacheStatusText.Text = "";
                return;
            }

            AllReleaseLastUpdatedText.Text = string.Format(LocalizationService.Get("Home_LastCheckedAt"), _allReleaseCachedAt.ToString("HH:mm:ss"));

            var elapsed = DateTime.Now - _allReleaseCachedAt;
            if (elapsed >= CacheTtl)
            {
                AllReleaseCacheStatusText.Text = "（更新可能）";
            }
            else
            {
                int remaining = (int)(CacheTtl - elapsed).TotalSeconds;
                if (remaining >= 60)
                    AllReleaseCacheStatusText.Text = $"（次の更新まで {remaining / 60}分{remaining % 60}秒）";
                else
                    AllReleaseCacheStatusText.Text = $"（次の更新まで {remaining}秒）";
            }
        }


        private void AllReleaseFilter_Changed(object sender, RoutedEventArgs e)
        { if (_allReleaseRaw.Count > 0) ApplyAllReleaseFilter(); }
        private void AllReleaseFilter_Changed(object sender, SelectionChangedEventArgs e)
        { if (_allReleaseRaw.Count > 0) ApplyAllReleaseFilter(); }

        private void ApplyAllReleaseFilter()
        {
            var filtered = _allReleaseRaw.AsEnumerable();


            if (AllReleaseModFilter.SelectedItem is ComboBoxItem modItem &&
                modItem.Tag?.ToString() is string modTag && modTag != "all" && modTag.Length > 0)
                filtered = filtered.Where(r => r.ModName == modTag);


            if (AllReleaseLatestOnly.IsChecked == true)
                filtered = filtered.Where(r => r.IsLatest);


            if (AllReleasePeriodFilter.SelectedItem is ComboBoxItem periodItem)
            {
                var cutoff = periodItem.Tag?.ToString() switch
                {
                    "today" => DateTime.Now.Date,
                    "week" => DateTime.Now.AddDays(-7),
                    "month" => DateTime.Now.AddDays(-30),
                    "3months" => DateTime.Now.AddMonths(-3),
                    "6months" => DateTime.Now.AddMonths(-6),
                    "1year" => DateTime.Now.AddYears(-1),
                    _ => DateTime.MinValue
                };
                if (cutoff > DateTime.MinValue) filtered = filtered.Where(r => r.PublishedAtDate >= cutoff);
            }


            filtered = AllReleaseSortFilter.SelectedItem is ComboBoxItem sortItem
                ? sortItem.Tag?.ToString() switch
                {
                    "oldest" => filtered.OrderBy(r => r.PublishedAtDate),
                    "name" => filtered.OrderBy(r => r.ModName).ThenByDescending(r => r.PublishedAtDate),
                    _ => filtered.OrderByDescending(r => r.PublishedAtDate)
                }
                : filtered.OrderByDescending(r => r.PublishedAtDate);

            var all = filtered.ToList();
            int total = all.Count;


            int pageSize = AllReleasePageSizeFilter.SelectedItem is ComboBoxItem psItem
                && psItem.Tag?.ToString() is string ps && ps != "all" && int.TryParse(ps, out int n) ? n : int.MaxValue;
            var result = all.Take(pageSize).ToList();

            AllReleaseListView.ItemsSource = result;
            AllReleaseTotalText.Text = total == result.Count
                ? string.Format(LocalizationService.Get("Home_TotalCount"), total)
                : string.Format(LocalizationService.Get("Home_TotalCountFiltered"), result.Count, total);
            AllReleaseEmptyText.Visibility = result.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            AllReleaseEmptyText.Text = result.Count == 0
                ? _isLoadingAllReleases
                    ? LocalizationService.Get("Home_AllReleaseLoading")
                    : "該当するリリースが見つかりませんでした"
                : "";
        }

        private async void AllReleaseItem_Click(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is AllReleaseItem item)
                await ShowReleaseDetailDialogAsync(item);
        }

        private async void AllReleaseDetail_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is AllReleaseItem item)
                await ShowReleaseDetailDialogAsync(item);
        }



        private async Task ShowReleaseDetailDialogAsync(AllReleaseItem item)
        {

            var webView = new Microsoft.UI.Xaml.Controls.WebView2
            {
                Height = 320,
                HorizontalAlignment = HorizontalAlignment.Stretch
            };

            var panel = new StackPanel { Spacing = 8, Width = 480 };
            panel.Children.Add(new TextBlock { Text = $"{item.ModName}  {item.DisplayTitle}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 15 });
            panel.Children.Add(new TextBlock { Text = $"公開日: {item.PublishedAt}  |  {item.GitHubRepo}", FontSize = 12, Opacity = 0.7 });
            panel.Children.Add(new Border { Height = 1, Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Gray), Opacity = 0.3 });
            panel.Children.Add(webView);

            var dialog = new ContentDialog
            {
                Title = "リリース詳細",
                Content = panel,
                PrimaryButtonText = "GitHubで開く",
                CloseButtonText = "閉じる",
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = this.XamlRoot
            };


            await webView.EnsureCoreWebView2Async();
            bool isDark = ActualTheme == Microsoft.UI.Xaml.ElementTheme.Dark;
            webView.NavigateToString(MarkdownHelper.ToHtml(item.ReleaseBody, isDark));

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
                Process.Start(new ProcessStartInfo(item.ReleaseUrl) { UseShellExecute = true });
        }


        private async Task CheckAppUpdatePopupAsync()
        {
            if (_appUpdatePopupCheckInProgress) return;
            _appUpdatePopupCheckInProgress = true;
            try
            {
                var config = ConfigService.Load() ?? new AppConfig();
                if (!config.NotifyAppUpdate)
                {
                    _lastAppUpdatePopupTag = null;
                    return;
                }

                var result = await AppUpdateService.CheckAsync(config.IncludeAppPreReleases);
                if (result?.HasUpdate != true ||
                    string.Equals(_lastAppUpdatePopupTag, result.LatestTag, StringComparison.OrdinalIgnoreCase))
                    return;

                _lastAppUpdatePopupTag = result.LatestTag;
                LogService.Info("HomePage", $"アプリ更新あり: {result.LatestTag}");
                AppUpdateBody.Text = $"バージョン {result.LatestTag} が利用可能です。\n現在のバージョン: {App.AppVersion}";
                AppUpdateDialog.XamlRoot = this.XamlRoot;
                var answer = await AppUpdateDialog.ShowAsync();

                if (answer == ContentDialogResult.Primary)
                {
                    if (!string.IsNullOrEmpty(result.DownloadUrl))
                        await DownloadAppUpdateAsync(result);
                    else
                        Process.Start(new ProcessStartInfo(result.ReleaseUrl) { UseShellExecute = true });
                }
                else if (answer == ContentDialogResult.Secondary)
                {
                    config.NotifyAppUpdate = false;
                    ConfigService.Save(config);
                }
            }
            finally
            {
                _appUpdatePopupCheckInProgress = false;
            }
        }


        private async Task DownloadAppUpdateAsync(UpdateResult result)
        {
            var progressBar = new ProgressBar { IsIndeterminate = false, Value = 0, Minimum = 0, Maximum = 100, Width = 320 };
            var statusText = new TextBlock { Text = "ダウンロード中... 0%" };
            var panel = new StackPanel { Spacing = 10 };
            panel.Children.Add(new TextBlock { Text = $"v{result.LatestTag} をダウンロード中" });
            panel.Children.Add(progressBar);
            panel.Children.Add(statusText);

            var dlDialog = new ContentDialog
            {
                Title = "アップデートをダウンロード中",
                Content = panel,
                CloseButtonText = "",
                XamlRoot = this.XamlRoot
            };
            _ = dlDialog.ShowAsync();

            var progress = new Progress<int>(pct =>
            {
                progressBar.Value = pct;
                statusText.Text = $"ダウンロード中... {pct}%";
            });

            bool ok = await AppUpdateService.DownloadAndApplyAsync(result, progress);
            dlDialog.Hide();

            if (ok)
            {
                await new ContentDialog
                {
                    Title = "ダウンロード完了",
                    Content = "インストーラーを起動します。このアプリは自動で終了されます。終了しない場合は手動で終了してください。",
                    CloseButtonText = "OK",
                    XamlRoot = this.XamlRoot
                }.ShowAsync();
                Application.Current.Exit();
            }
            else
            {
                Process.Start(new ProcessStartInfo(result.ReleaseUrl) { UseShellExecute = true });
            }
        }


    }




    public class AllReleaseItem
    {
        public string ModName { get; set; } = "";
        public string TagName { get; set; } = "";
        public string DisplayTitle { get; set; } = "";
        public string PreReleaseLabel => IsPreRelease ? " ・プレリリース" : "";
        public string PublishedAt { get; set; } = "";
        public string GitHubRepo { get; set; } = "";
        public string ModType { get; set; } = "Mod";
        public string ReleaseBody { get; set; } = "";
        public string ReleaseUrl { get; set; } = "";
        public DateTime? PublishedAtDate { get; set; }
        public bool IsLatest { get; set; } = false;
        public string LatestBadge => IsLatest ? (IsPreRelease ? "最新・プレリリース" : "最新") : (IsPreRelease ? "プレリリース" : "");
        public bool IsPreRelease { get; set; }
        public SolidColorBrush StatusColor { get; set; } = new(Colors.Gray);
        public SolidColorBrush TypeColor { get; set; } = new(Colors.SteelBlue);
    }

    public class ReleaseItem
    {
        public string ModName { get; set; } = "";
        public string LatestTag { get; set; } = "";
        public string LatestDisplayVersion { get; set; } = "";
        public string PreReleaseLabel => IsPreRelease ? " ・プレリリース" : "";
        public string CurrentVersion { get; set; } = "";
        public string PublishedAt { get; set; } = "";
        public string ReleaseBody { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public bool CanUpdate { get; set; }
        public bool CanInstall { get; set; }
        public bool IsPreRelease { get; set; }
        public string BadgeText { get; set; } = "";
        public SolidColorBrush BadgeColor { get; set; } = new(Colors.Gray);
        public SolidColorBrush StatusColor { get; set; } = new(Colors.Gray);
        public VanillaPathInfo OriginalMod { get; set; } = new();
    }
}
