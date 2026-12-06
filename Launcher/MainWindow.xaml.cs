using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace MonBazouCoopLauncher
{
    public class CoopConfigDto
    {
        public string PlayerName { get; set; } = "Игрок";
        public int Transport { get; set; } = 0;
        public int Mode { get; set; } = 0;
        public string HostIp { get; set; } = "127.0.0.1";
        public ulong HostSteamId { get; set; } = 0;
        public int Port { get; set; } = 27015;
        public bool SharedCash { get; set; } = true;
        public bool SyncTime { get; set; } = true;
        public bool AutoConnect { get; set; } = true;
        public bool AutoJoinWorld { get; set; } = true;
    }

    public partial class MainWindow : Window
    {
        private readonly string _mySteamId64;

        public MainWindow()
        {
            InitializeComponent();
            _mySteamId64 = DetectSteamId64();
            VersionText.Text = $"  v{OtaManager.ReadInstalledVersion()}";

            AutoDetectGameDir();
            LoadSavedConfig();
            RefreshStatus();
            UpdateTransportUi();
        }

        private void Header_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left) DragMove();
        }

        private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
        private void Close_Click(object sender, RoutedEventArgs e) => Close();

        private void Transport_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            UpdateTransportUi();
        }

        private void UpdateTransportUi()
        {
            bool isUdp = UdpRadio.IsChecked == true;
            bool isClient = ClientRadio.IsChecked == true;

            TargetBox.IsEnabled = isClient;
            PortLabel.Visibility = isUdp ? Visibility.Visible : Visibility.Collapsed;
            PortBox.Visibility = isUdp ? Visibility.Visible : Visibility.Collapsed;
            SpacewarChk.IsEnabled = !isUdp;
            OverlayChk.IsEnabled = !isUdp;

            if (isUdp)
            {
                TargetLabel.Text = "IP хоста (Radmin):";
                MyCodeBox.Text = GetLocalIpv4();
            }
            else
            {
                TargetLabel.Text = "Код лобби друга:";
                MyCodeBox.Text = _mySteamId64;
            }

            LaunchBtn.Content = isClient
                ? "ПОДКЛЮЧИТЬСЯ К ДРУГУ И ЗАПУСТИТЬ MON BAZOU"
                : "СОЗДАТЬ ЛОББИ И ЗАПУСТИТЬ MON BAZOU";
        }

        private void CopyCode_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(MyCodeBox.Text))
            {
                System.Windows.Clipboard.SetText(MyCodeBox.Text);
                CopyCodeBtn.Content = "Готово!";
            }
        }

        private void Browse_Click(object sender, RoutedEventArgs e)
        {
            using var fbd = new System.Windows.Forms.FolderBrowserDialog();
            if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                GameDirBox.Text = fbd.SelectedPath;
                LoadSavedConfig();
                RefreshStatus();
            }
        }

        private void Install_Click(object sender, RoutedEventArgs e)
        {
            InstallModToGameDir(showDialog: true);
        }

        private async void CheckOta_Click(object sender, RoutedEventArgs e)
        {
            UpdateBtn.IsEnabled = false;
            OtaStatusText.Text = "Проверяю GitHub...";
            var (updated, msg) = await OtaManager.CheckAndApplyAsync(GameDirBox.Text.Trim());
            OtaStatusText.Text = msg;
            if (updated)
            {
                VersionText.Text = $"  v{OtaManager.ReadInstalledVersion()}";
                RefreshStatus();
            }
            UpdateBtn.IsEnabled = true;
        }

        private void AutoDetectGameDir()
        {
            string[] candidates =
            {
                @"D:\steam2\steamapps\common\MonBazou",
                @"D:\MonBazou.1.0.6\MonBazou",
                @"C:\Program Files (x86)\Steam\steamapps\common\MonBazou"
            };
            foreach (var c in candidates)
            {
                if (File.Exists(Path.Combine(c, "Mon Bazou.exe")))
                {
                    GameDirBox.Text = c;
                    return;
                }
            }
        }

        private void RefreshStatus()
        {
            string dir = GameDirBox.Text.Trim();
            bool hasExe = File.Exists(Path.Combine(dir, "Mon Bazou.exe"));
            bool hasBep = File.Exists(Path.Combine(dir, "winhttp.dll")) && Directory.Exists(Path.Combine(dir, "BepInEx", "core"));
            bool hasMod = File.Exists(Path.Combine(dir, "BepInEx", "plugins", "MonBazouCoop.dll"));

            if (!hasExe)
            {
                StatusText.Text = "● Не найден Mon Bazou.exe";
                StatusText.Foreground = System.Windows.Media.Brushes.IndianRed;
            }
            else if (hasBep && hasMod)
            {
                StatusText.Text = "● Готово: BepInEx 5 и MonBazouCoop установлены";
                StatusText.Foreground = System.Windows.Media.Brushes.LightGreen;
            }
            else
            {
                StatusText.Text = "● Мод ещё не установлен в эту папку";
                StatusText.Foreground = System.Windows.Media.Brushes.Gold;
            }
        }

        private void InstallModToGameDir(bool showDialog)
        {
            string targetDir = GameDirBox.Text.Trim();
            if (!File.Exists(Path.Combine(targetDir, "Mon Bazou.exe")))
            {
                if (showDialog) System.Windows.MessageBox.Show("Сначала выбери папку с Mon Bazou.exe!", "Ошибка");
                return;
            }
            try
            {
                string srcMod = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ModFiles");
                if (Directory.Exists(srcMod)) CopyDir(srcMod, targetDir);
                RefreshStatus();
                if (showDialog) System.Windows.MessageBox.Show("BepInEx и MonBazouCoop установлены!", "Готово");
            }
            catch (Exception ex)
            {
                if (showDialog) System.Windows.MessageBox.Show("Ошибка установки: " + ex.Message, "Ошибка");
            }
        }

        private static void CopyDir(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(src)) CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }

        private void LoadSavedConfig()
        {
            string dir = GameDirBox.Text.Trim();
            string appidPath = Path.Combine(dir, "steam_appid.txt");
            if (File.Exists(appidPath))
                SpacewarChk.IsChecked = File.ReadAllText(appidPath).Trim() == "480";

            string cfgPath = Path.Combine(dir, "BepInEx", "config", "MonBazouCoop_config.json");
            if (!File.Exists(cfgPath)) return;
            try
            {
                var cfg = JsonSerializer.Deserialize<CoopConfigDto>(File.ReadAllText(cfgPath));
                if (cfg == null) return;
                NameBox.Text = cfg.PlayerName;
                SteamRadio.IsChecked = cfg.Transport == 0;
                UdpRadio.IsChecked = cfg.Transport == 1;
                HostRadio.IsChecked = cfg.Mode == 0;
                ClientRadio.IsChecked = cfg.Mode == 1;
                TargetBox.Text = cfg.Transport == 0
                    ? (cfg.HostSteamId > 0 ? cfg.HostSteamId.ToString() : "")
                    : cfg.HostIp;
                PortBox.Text = cfg.Port.ToString();
                SharedCashChk.IsChecked = cfg.SharedCash;
                SyncTimeChk.IsChecked = cfg.SyncTime;
                AutoJoinChk.IsChecked = cfg.AutoJoinWorld;
            }
            catch { }
        }

        private void Launch_Click(object sender, RoutedEventArgs e)
        {
            string dir = GameDirBox.Text.Trim();
            string exe = Path.Combine(dir, "Mon Bazou.exe");
            if (!File.Exists(exe))
            {
                System.Windows.MessageBox.Show("Не найден Mon Bazou.exe!", "Ошибка");
                return;
            }
            if (!File.Exists(Path.Combine(dir, "BepInEx", "plugins", "MonBazouCoop.dll")))
                InstallModToGameDir(showDialog: false);

            bool isSteam = SteamRadio.IsChecked == true;
            string appId = SpacewarChk.IsChecked == true ? "480" : "1520370";
            if (isSteam)
                File.WriteAllText(Path.Combine(dir, "steam_appid.txt"), appId);

            ulong.TryParse(TargetBox.Text.Trim(), out ulong hostSteamId);
            int port = int.TryParse(PortBox.Text, out int p) && p > 0 && p <= 65535 ? p : 27015;

            var cfg = new CoopConfigDto
            {
                PlayerName = string.IsNullOrWhiteSpace(NameBox.Text) ? "Игрок" : NameBox.Text.Trim(),
                Transport = isSteam ? 0 : 1,
                Mode = HostRadio.IsChecked == true ? 0 : 1,
                HostIp = !isSteam && !string.IsNullOrWhiteSpace(TargetBox.Text) ? TargetBox.Text.Trim() : "127.0.0.1",
                HostSteamId = isSteam ? hostSteamId : 0,
                Port = port,
                SharedCash = SharedCashChk.IsChecked == true,
                SyncTime = SyncTimeChk.IsChecked == true,
                AutoConnect = true,
                AutoJoinWorld = AutoJoinChk.IsChecked == true
            };

            string cfgDir = Path.Combine(dir, "BepInEx", "config");
            Directory.CreateDirectory(cfgDir);
            File.WriteAllText(Path.Combine(cfgDir, "MonBazouCoop_config.json"),
                JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true }));

            if (isSteam && OverlayChk.IsChecked == true && SpacewarChk.IsChecked != true)
            {
                Process.Start(new ProcessStartInfo("steam://rungameid/1520370") { UseShellExecute = true });
            }
            else
            {
                var psi = new ProcessStartInfo(exe) { WorkingDirectory = dir, UseShellExecute = false };
                psi.Environment["SteamAppId"] = appId;
                psi.Environment["SteamGameId"] = appId;
                Process.Start(psi);
            }
        }

        private static string DetectSteamId64()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\ActiveProcess");
                if (key != null && key.GetValue("ActiveUser") is int uid && uid > 0)
                    return (76561197960265728UL + (ulong)(uint)uid).ToString();
            }
            catch { }
            return "Открой Steam (или возьми в F9)";
        }

        private static string GetLocalIpv4()
        {
            try
            {
                var ips = NetworkInterface.GetAllNetworkInterfaces()
                    .Where(ni => ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    .SelectMany(ni => ni.GetIPProperties().UnicastAddresses)
                    .Where(ua => ua.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(ua => ua.Address.ToString()).Distinct().Take(2);
                return string.Join(" | ", ips);
            }
            catch { return "127.0.0.1"; }
        }
    }
}
