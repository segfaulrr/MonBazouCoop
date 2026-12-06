using System;
using System.IO;
using BepInEx;
using Newtonsoft.Json;

namespace MonBazouCoop
{
    public enum CoopMode
    {
        Host = 0,
        Client = 1
    }

    public enum TransportType
    {
        SteamP2P = 0,
        Udp = 1
    }

    public class CoopConfig
    {
        public string PlayerName = "Игрок";
        public TransportType Transport = TransportType.SteamP2P;
        public CoopMode Mode = CoopMode.Host;
        public string HostIp = "127.0.0.1";
        public ulong HostSteamId = 0;
        public int Port = 27015;
        public bool SharedCash = true;
        public bool SyncTime = true;
        public bool AutoConnect = true;
        public bool AutoJoinWorld = true;
    }

    public static class CoopConfigStorage
    {
        public static string ConfigPath => Path.Combine(Paths.ConfigPath, "MonBazouCoop_config.json");

        public static CoopConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    var cfg = JsonConvert.DeserializeObject<CoopConfig>(File.ReadAllText(ConfigPath));
                    if (cfg != null)
                    {
                        if (string.IsNullOrWhiteSpace(cfg.PlayerName)) cfg.PlayerName = "Игрок";
                        if (cfg.Port <= 0 || cfg.Port > 65535) cfg.Port = 27015;
                        return cfg;
                    }
                }
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning("Не удалось прочитать конфиг коопа: " + ex.Message);
            }
            var fresh = new CoopConfig();
            Save(fresh);
            return fresh;
        }

        public static void Save(CoopConfig cfg)
        {
            try
            {
                Directory.CreateDirectory(Paths.ConfigPath);
                File.WriteAllText(ConfigPath, JsonConvert.SerializeObject(cfg, Formatting.Indented));
            }
            catch { }
        }
    }
}
