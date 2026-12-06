$ErrorActionPreference = 'Stop'

$hostDir = 'D:\steam2\steamapps\common\MonBazou'
$clientDir = 'D:\MonBazou.1.0.6\MonBazou'

$hostExe = Join-Path $hostDir 'Mon Bazou.exe'
$clientExe = Join-Path $clientDir 'Mon Bazou.exe'

if (-not (Test-Path $hostExe)) { Write-Error "Не найден хост: $hostExe" }
if (-not (Test-Path $clientExe)) { Write-Error "Не найден клиент: $clientExe" }

function Write-CoopCfg($gameDir, $name, $mode) {
    $cfgDir = Join-Path $gameDir 'BepInEx\config'
    New-Item -ItemType Directory -Force -Path $cfgDir | Out-Null
    $cfgPath = Join-Path $cfgDir 'MonBazouCoop_config.json'
    $obj = [ordered]@{
        PlayerName    = $name
        Transport     = 1
        Mode          = $mode
        HostIp        = '127.0.0.1'
        HostSteamId   = 0
        Port          = 27015
        SharedCash    = $true
        SyncTime      = $true
        AutoConnect   = $true
        AutoJoinWorld = $true
    }
    $obj | ConvertTo-Json | Set-Content -Path $cfgPath -Encoding UTF8
}

Add-Type @"
using System;
using System.Runtime.InteropServices;

public static class WinHelper {
    public const int GWL_STYLE = -16;
    public const int WS_THICKFRAME = 0x00040000;
    public const int WS_MINIMIZEBOX = 0x00020000;
    public const int WS_MAXIMIZEBOX = 0x00010000;
    public const int WS_CAPTION = 0x00C00000;

    [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);
}
"@

function Position-GameWindow($proc, $x, $y, $w, $h) {
    for ($i = 0; $i -lt 40; $i++) {
        $proc.Refresh()
        if ($proc.HasExited) { return }
        if ($proc.MainWindowHandle -ne [IntPtr]::Zero) {
            $hwnd = $proc.MainWindowHandle
            $style = [WinHelper]::GetWindowLong($hwnd, [WinHelper]::GWL_STYLE)
            $style = $style -bor [WinHelper]::WS_CAPTION -bor [WinHelper]::WS_THICKFRAME -bor [WinHelper]::WS_MINIMIZEBOX -bor [WinHelper]::WS_MAXIMIZEBOX
            [void][WinHelper]::SetWindowLong($hwnd, [WinHelper]::GWL_STYLE, $style)
            [void][WinHelper]::MoveWindow($hwnd, $x, $y, $w, $h, $true)
            return
        }
        Start-Sleep -Milliseconds 250
    }
}

Write-Host '[1/4] Настройка конфигов UDP (127.0.0.1:27015)...' -ForegroundColor Cyan
Write-CoopCfg -gameDir $hostDir -name 'segfaulr (Host)' -mode 0
Write-CoopCfg -gameDir $clientDir -name 'Friend (Client)' -mode 1

Write-Host '[2/4] Запуск ХОСТА (левое окно 955x580)...' -ForegroundColor Green
$pHost = Start-Process -FilePath $hostExe -WorkingDirectory $hostDir -ArgumentList '-screen-fullscreen 0 -screen-width 950 -screen-height 540' -PassThru
Position-GameWindow -proc $pHost -x 0 -y 120 -w 955 -h 580

Write-Host '[3/4] Ждём 5 секунд перед запуском клиента...' -ForegroundColor Yellow
Start-Sleep -Seconds 5

Write-Host '[4/4] Запуск КЛИЕНТА (правое окно 955x580)...' -ForegroundColor Green
$pClient = Start-Process -FilePath $clientExe -WorkingDirectory $clientDir -ArgumentList '-screen-fullscreen 0 -screen-width 950 -screen-height 540' -PassThru
Position-GameWindow -proc $pClient -x 960 -y 120 -w 955 -h 580

Write-Host 'Готово! Оба окна запущены и сами зайдут в мир по UDP 127.0.0.1.' -ForegroundColor Cyan
