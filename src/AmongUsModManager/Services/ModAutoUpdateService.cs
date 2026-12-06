using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AmongUsModManager.Models;
using AmongUsModManager.Models.Services;

namespace AmongUsModManager.Services
{
    public static class ModAutoUpdateService
    {
        private static readonly TimeSpan CheckInterval = TimeSpan.FromHours(1);
        private static readonly SemaphoreSlim CheckLock = new(1, 1);
        private static int _started;

        public static void Start()
        {
            if (Interlocked.Exchange(ref _started, 1) != 0)
                return;

            _ = RunAsync();
        }

        private static async Task RunAsync()
        {
            while (true)
            {
                try
                {
                    await CheckAndUpdateAsync();
                }
                catch (Exception ex)
                {
                    LogService.Error("ModAutoUpdate", "Modの自動更新チェックに失敗しました", ex);
                }

                await Task.Delay(CheckInterval);
            }
        }

        private static async Task CheckAndUpdateAsync()
        {
            if (!await CheckLock.WaitAsync(0))
                return;

            try
            {
                var config = ConfigService.Load();
                var mods = config.VanillaPaths?
                    .Where(mod => mod.IsAutoUpdateEnabled
                        && !string.IsNullOrWhiteSpace(mod.GitHubOwner)
                        && !string.IsNullOrWhiteSpace(mod.GitHubRepo))
                    .ToList() ?? new List<VanillaPathInfo>();
                var updated = new List<string>();
                var httpClient = GitHubAuthService.GetClient();

                foreach (var mod in mods)
                {
                    try
                    {
                        string? tag = await UpdateModIfNeededAsync(
                            httpClient, mod, config.AutoUpdateModPreReleases);
                        if (tag != null)
                            updated.Add($"{mod.Name} ({tag})");
                    }
                    catch (Exception ex)
                    {
                        LogService.Error("ModAutoUpdate", $"自動更新に失敗しました: {mod.Name}", ex);
                    }
                }

                if (updated.Count > 0 && config.NotifyModUpdate)
                {
                    NotificationService.Push(
                        LocalizationService.Get("ModAutoUpdate_CompletedTitle"),
                        string.Format(
                            LocalizationService.Get("ModAutoUpdate_CompletedMessage"),
                            string.Join(", ", updated)),
                        NotificationKind.Update);
                }
            }
            finally
            {
                CheckLock.Release();
            }
        }

        private static async Task<string?> UpdateModIfNeededAsync(
            HttpClient httpClient, VanillaPathInfo mod, bool includePreReleases)
        {
            string owner = mod.GitHubOwner!;
            string repository = mod.GitHubRepo!;
            string installedVersion = mod.CurrentVersion ?? "";
            string gameExecutable = Path.Combine(mod.Path, "Among Us.exe");
            if (!File.Exists(gameExecutable) || IsGameRunningFrom(mod.Path))
                return null;

            var releases = await ModReleaseService.GetReleasesAsync(
                httpClient, owner, repository);
            var release = releases?.FirstOrDefault(candidate =>
                !candidate.draft
                && !string.IsNullOrWhiteSpace(candidate.tag_name)
                && (includePreReleases || !candidate.prerelease));
            if (release == null
                || string.Equals(release.tag_name, installedVersion, StringComparison.OrdinalIgnoreCase))
                return null;

            var asset = SelectDllAsset(release, mod.Platform);
            if (asset == null || !Uri.TryCreate(asset.browser_download_url, UriKind.Absolute, out var downloadUri)
                || downloadUri.Scheme != Uri.UriSchemeHttps)
            {
                LogService.Warn("ModAutoUpdate", $"安全に選択できるDLLがありません: {mod.Name} ({release.tag_name})");
                return null;
            }

            string pluginDirectory = Path.Combine(mod.Path, "BepInEx", "plugins");
            bool isNebula = Directory.Exists(pluginDirectory)
                && Directory.GetFiles(pluginDirectory, "NebulaLoader.dll").Length > 0;
            string destinationDirectory = isNebula
                ? Path.Combine(mod.Path, "BepInEx", "nebula")
                : pluginDirectory;
            Directory.CreateDirectory(destinationDirectory);

            string destinationPath = Path.Combine(destinationDirectory, asset.name);
            string temporaryPath = destinationPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using var response = await httpClient.GetAsync(
                    downloadUri, HttpCompletionOption.ResponseHeadersRead);
                response.EnsureSuccessStatusCode();
                if (response.Content.Headers.ContentLength > 128 * 1024 * 1024)
                    throw new InvalidDataException("Mod DLL exceeds the 128 MB auto-update limit.");

                await using (var source = await response.Content.ReadAsStreamAsync())
                await using (var destination = new FileStream(
                    temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                    81920, useAsync: true))
                {
                    var buffer = new byte[81920];
                    long totalBytes = 0;
                    int bytesRead;
                    while ((bytesRead = await source.ReadAsync(buffer.AsMemory(0, buffer.Length))) > 0)
                    {
                        totalBytes += bytesRead;
                        if (totalBytes > 128 * 1024 * 1024)
                            throw new InvalidDataException("Mod DLL exceeds the 128 MB auto-update limit.");
                        await destination.WriteAsync(buffer.AsMemory(0, bytesRead));
                    }
                }

                if (IsGameRunningFrom(mod.Path))
                    return null;

                var currentConfig = ConfigService.Load();
                var currentMod = currentConfig.VanillaPaths?.FirstOrDefault(item =>
                    string.Equals(item.Path, mod.Path, StringComparison.OrdinalIgnoreCase));
                if (currentMod == null
                    || !currentMod.IsAutoUpdateEnabled
                    || !string.Equals(currentMod.GitHubOwner, owner, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(currentMod.GitHubRepo, repository, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(currentMod.CurrentVersion ?? "", installedVersion, StringComparison.OrdinalIgnoreCase))
                    return null;

                File.Move(temporaryPath, destinationPath, overwrite: true);
                currentMod.CurrentVersion = release.tag_name;
                currentMod.LastChecked = DateTime.Now;
                ConfigService.Save(currentConfig);
                LogService.Info("ModAutoUpdate", $"自動更新しました: {mod.Name} → {release.tag_name}");
                return release.tag_name;
            }
            finally
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
        }

        private static GitHubAsset? SelectDllAsset(GitHubRelease release, string? platform)
        {
            var dllAssets = release.assets
                .Where(asset => asset.name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(Path.GetFileName(asset.name), asset.name, StringComparison.Ordinal)
                    && !asset.name.Any(Path.GetInvalidFileNameChars().Contains))
                .ToList();

            if (dllAssets.Count <= 1)
                return dllAssets.FirstOrDefault();

            if (string.IsNullOrWhiteSpace(platform))
                return null;

            var matchingAssets = dllAssets
                .Where(asset => asset.name.Contains(platform, StringComparison.OrdinalIgnoreCase))
                .ToList();
            return matchingAssets.Count == 1 ? matchingAssets[0] : null;
        }

        private static bool IsGameRunningFrom(string modPath)
        {
            string expectedPath = Path.GetFullPath(Path.Combine(modPath, "Among Us.exe"));
            foreach (var process in Process.GetProcessesByName("Among Us"))
            {
                using (process)
                {
                    try
                    {
                        string? processPath = process.MainModule?.FileName;
                        if (!string.IsNullOrEmpty(processPath)
                            && string.Equals(
                                Path.GetFullPath(processPath), expectedPath,
                                StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                    catch (Exception ex)
                    {
                        LogService.Warn("ModAutoUpdate", $"Among Usの起動状態を確認できません: {ex.Message}");
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
