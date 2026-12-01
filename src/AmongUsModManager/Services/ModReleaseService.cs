using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using AmongUsModManager.Models;

namespace AmongUsModManager.Services
{
    public static class ModReleaseService
    {
        public static async Task<GitHubRelease?> GetLatestReleaseAsync(
            HttpClient httpClient, string owner, string repository)
        {
            var releases = await httpClient.GetFromJsonAsync<List<GitHubRelease>>(
                $"https://api.github.com/repos/{owner}/{repository}/releases?per_page=50");

            return releases?.FirstOrDefault(release =>
                !release.draft && !string.IsNullOrWhiteSpace(release.tag_name));
        }
    }
}
