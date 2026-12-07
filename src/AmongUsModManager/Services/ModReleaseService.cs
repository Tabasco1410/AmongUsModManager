using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using AmongUsModManager.Models;

namespace AmongUsModManager.Services
{
    public static class ModReleaseService
    {
        private static readonly SemaphoreSlim RequestGate = new(4);

        public static bool IsNebulaRepository(string? owner, string? repository)
            => string.Equals(owner, "Dolly1016", System.StringComparison.OrdinalIgnoreCase)
                && string.Equals(repository, "Nebula", System.StringComparison.OrdinalIgnoreCase);

        public static async Task<List<GitHubRelease>?> GetReleasesAsync(
            HttpClient httpClient, string owner, string repository)
        {
            await RequestGate.WaitAsync();
            try
            {
                return await httpClient.GetFromJsonAsync<List<GitHubRelease>>(
                    $"https://api.github.com/repos/{owner}/{repository}/releases?per_page=50");
            }
            finally
            {
                RequestGate.Release();
            }
        }

        public static async Task<GitHubRelease?> GetLatestReleaseAsync(
            HttpClient httpClient, string owner, string repository)
        {
            var releases = await GetReleasesAsync(httpClient, owner, repository);

            return releases?.FirstOrDefault(release =>
                !release.draft && !string.IsNullOrWhiteSpace(release.tag_name));
        }
    }
}
