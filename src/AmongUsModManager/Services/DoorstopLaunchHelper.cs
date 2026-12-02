using System.IO;
using System.Text;
using AmongUsModManager.Models.Services;

namespace AmongUsModManager.Services
{
    internal static class DoorstopLaunchHelper
    {
        public static string QuoteArg(string value)
            => value.Contains(' ') ? $"\"{value}\"" : value;

        public static void EnsureIgnoreDisableSwitch(string gameDir)
        {
            string iniPath = Path.Combine(gameDir, "doorstop_config.ini");
            if (!File.Exists(iniPath)) return;
            try
            {
                string content = File.ReadAllText(iniPath);
                string updated = System.Text.RegularExpressions.Regex.Replace(
                    content,
                    @"ignore_disable_switch\s*=\s*false",
                    "ignore_disable_switch = true",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (updated != content)
                {
                    File.WriteAllText(iniPath, updated, Encoding.UTF8);
                    LogService.Info("DoorstopLaunchHelper",
                        $"doorstop_config.ini: ignore_disable_switch → true ({iniPath})");
                }
            }
            catch (System.Exception ex)
            {
                LogService.Warn("DoorstopLaunchHelper", $"doorstop_config.ini 更新失敗: {ex.Message}");
            }
        }
    }
}
