using System;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace MonBazouCoopLauncher
{
    public class OtaManifest
    {
        public string Version { get; set; } = "1.4.0";
        public string PluginUrl { get; set; } = "";
        public string Notes { get; set; } = "";
    }

    public static class OtaManager
    {
        public const string CurrentVersion = "1.4.0";
        public const string DefaultManifestUrl = "https://raw.githubusercontent.com/segfaulrr/MonBazouCoop/main/ota.json";

        private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

        public static async Task<(bool updated, string message)> CheckAndApplyAsync(string gameDir)
        {
            try
            {
                string json = await Http.GetStringAsync(DefaultManifestUrl);
                var man = JsonSerializer.Deserialize<OtaManifest>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (man == null || string.IsNullOrWhiteSpace(man.Version))
                    return (false, "Пустой манифест на GitHub.");

                string localVer = ReadInstalledVersion();
                if (!IsNewer(man.Version, localVer))
                    return (false, $"У тебя актуальная версия (v{localVer}).");

                if (string.IsNullOrWhiteSpace(man.PluginUrl))
                    return (false, $"Найдена v{man.Version}, но нет ссылки на файл.");

                byte[] bytes = await Http.GetByteArrayAsync(man.PluginUrl);
                if (bytes.Length < 1024)
                    return (false, "Скачан повреждённый файл.");

                string modFilesDll = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ModFiles", "BepInEx", "plugins", "MonBazouCoop.dll");
                Directory.CreateDirectory(Path.GetDirectoryName(modFilesDll)!);
                File.WriteAllBytes(modFilesDll, bytes);

                if (Directory.Exists(gameDir))
                {
                    string gameDll = Path.Combine(gameDir, "BepInEx", "plugins", "MonBazouCoop.dll");
                    Directory.CreateDirectory(Path.GetDirectoryName(gameDll)!);
                    File.WriteAllBytes(gameDll, bytes);
                }

                SaveInstalledVersion(man.Version);
                return (true, $"Обновлено с GitHub до v{man.Version}!");
            }
            catch (HttpRequestException ex)
            {
                return (false, $"Репозиторий ещё не опубликован ({ex.StatusCode?.ToString() ?? "нет сети"}).");
            }
            catch (Exception ex)
            {
                return (false, "Ошибка обновления: " + ex.Message);
            }
        }

        public static string ReadInstalledVersion()
        {
            string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "version.txt");
            try
            {
                if (File.Exists(p))
                {
                    string v = File.ReadAllText(p).Trim();
                    if (!string.IsNullOrEmpty(v)) return v;
                }
            }
            catch { }
            return CurrentVersion;
        }

        private static void SaveInstalledVersion(string ver)
        {
            string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "version.txt");
            try { File.WriteAllText(p, ver.Trim()); } catch { }
        }

        private static bool IsNewer(string remote, string local)
        {
            if (Version.TryParse(remote.TrimStart('v', 'V'), out var r) &&
                Version.TryParse(local.TrimStart('v', 'V'), out var l))
                return r > l;
            return !string.Equals(remote, local, StringComparison.OrdinalIgnoreCase);
        }
    }
}
