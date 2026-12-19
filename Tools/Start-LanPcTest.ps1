param(
    [int]$Port = 7777,
    [string]$RoomName = 'PC LAN Test',
    [string]$HostChar = 'NV01',
    [string]$ClientChar = 'NV02',
    [int]$MaxPlayers = 7,
    [int]$BroadcastPort = 47777,
    [switch]$Rebuild,
    [switch]$NoBuild,
    [switch]$AutoReady,
    [switch]$AutoStart,
    [switch]$EnableDiscovery,
    [switch]$SmokeTest,
    [string]$UnityEditor = 'D:\Unity\Editor\6000.7.1f1\Editor\Unity.exe'
)

$ErrorActionPreference = 'Stop'

$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$gameDir = Join-Path $projectRoot 'Game'
$outDir = Join-Path $projectRoot 'Builds\Windows\LanPcTest'
$exePath = Join-Path $outDir 'ArenaPcTest.exe'
$stampPath = Join-Path $outDir '.build_stamp.json'
$pidFile = Join-Path $outDir 'pids.json'
$stopScript = Join-Path $PSScriptRoot 'Stop-LanPcTest.ps1'

function Get-SourceFingerprint {
    param([string]$Root)
    $files = @()
    $files += Get-ChildItem -Path (Join-Path $Root 'Assets\_Game') -Recurse -File | Where-Object { $_.Extension -in '.cs', '.asmdef', '.unity', '.asset', '.mat' }
    $files += Get-Item -LiteralPath (Join-Path $Root 'ProjectSettings\ProjectSettings.asset')
    $files += Get-Item -LiteralPath (Join-Path $Root 'Packages\manifest.json')
    $lines = $files | Sort-Object FullName | ForEach-Object { "$($_.FullName)|$($_.Length)|$($_.LastWriteTimeUtc.Ticks)" }
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $bytes = [System.Text.Encoding]::UTF8.GetBytes(($lines -join "`n"))
        return ([System.BitConverter]::ToString($sha.ComputeHash($bytes))).Replace('-', '').ToLowerInvariant()
    }
    finally {
        $sha.Dispose()
    }
}

function Set-SideBySideWindows {
    param([int]$HostPid, [int]$ClientPid)
    try {
        Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class WinMoveHelper {
    [DllImport("user32.dll")]
    public static extern bool MoveWindow(IntPtr hWnd, int X, int Y, int nWidth, int nHeight, bool bRepaint);
}
"@ -ErrorAction SilentlyContinue
        Start-Sleep -Milliseconds 1200
        $h = Get-Process -Id $HostPid -ErrorAction SilentlyContinue
        $c = Get-Process -Id $ClientPid -ErrorAction SilentlyContinue
        if ($h -and $h.MainWindowHandle -ne [IntPtr]::Zero) {
            [void][WinMoveHelper]::MoveWindow($h.MainWindowHandle, 20, 40, 900, 540, $true)
        }
        if ($c -and $c.MainWindowHandle -ne [IntPtr]::Zero) {
            [void][WinMoveHelper]::MoveWindow($c.MainWindowHandle, 940, 40, 900, 540, $true)
        }
    }
    catch {
    }
}

function Start-Pair {
    param(
        [string]$HostStateFile = '',
        [string]$ClientStateFile = '',
        [switch]$UseAutoReady,
        [switch]$UseAutoStart
    )

    & $stopScript | Out-Null
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null
    if ($HostStateFile -and (Test-Path -LiteralPath $HostStateFile)) { Remove-Item -LiteralPath $HostStateFile -Force }
    if ($ClientStateFile -and (Test-Path -LiteralPath $ClientStateFile)) { Remove-Item -LiteralPath $ClientStateFile -Force }

    function Format-ArgString {
        param([string[]]$Items)
        return ($Items | ForEach-Object {
            if ($_ -match '\s') { '"' + $_ + '"' } else { $_ }
        }) -join ' '
    }

    $commonArgs = @('-screen-fullscreen', '0', '-screen-width', '900', '-screen-height', '540', '-lanPort', "$Port", '-lanBroadcastPort', "$BroadcastPort")
    if (-not $EnableDiscovery) { $commonArgs += '-lanNoDiscovery' }

    $hostArgs = @('-lanMode', 'host', '-lanName', 'HostPC', '-lanRoom', $RoomName, '-lanMaxPlayers', "$MaxPlayers", '-lanChar', $HostChar) + $commonArgs
    if ($UseAutoStart) { $hostArgs += '-lanAutoStart' }
    if ($HostStateFile) { $hostArgs += @('-lanStateFile', $HostStateFile) }

    $clientArgs = @('-lanMode', 'client', '-lanName', 'ClientPC', '-lanIp', '127.0.0.1', '-lanChar', $ClientChar) + $commonArgs
    if ($UseAutoReady) { $clientArgs += '-lanAutoReady' }
    if ($ClientStateFile) { $clientArgs += @('-lanStateFile', $ClientStateFile) }

    $sw = [System.Diagnostics.Stopwatch]::StartNew()
    $hostProc = $null
    $clientProc = $null
    try {
        $hostProc = Start-Process -FilePath $exePath -ArgumentList (Format-ArgString $hostArgs) -PassThru -WorkingDirectory $outDir
        $hostStartTicks = $hostProc.StartTime.ToUniversalTime().Ticks

        # Save Host PID immediately so Stop-LanPcTest can clean up even if Client launch fails.
        ([pscustomobject]@{
            exePath = $exePath
            hostPid = $hostProc.Id
            hostStartTicks = $hostStartTicks
            clientPid = 0
            clientStartTicks = 0L
            port = $Port
            startedUtc = (Get-Date).ToUniversalTime().ToString('o')
        }) | ConvertTo-Json | Set-Content -LiteralPath $pidFile -Encoding UTF8

        Start-Sleep -Milliseconds 1500
        $clientProc = Start-Process -FilePath $exePath -ArgumentList (Format-ArgString $clientArgs) -PassThru -WorkingDirectory $outDir
        $clientStartTicks = $clientProc.StartTime.ToUniversalTime().Ticks

        ([pscustomobject]@{
            exePath = $exePath
            hostPid = $hostProc.Id
            hostStartTicks = $hostStartTicks
            clientPid = $clientProc.Id
            clientStartTicks = $clientStartTicks
            port = $Port
            startedUtc = (Get-Date).ToUniversalTime().ToString('o')
        }) | ConvertTo-Json | Set-Content -LiteralPath $pidFile -Encoding UTF8
    }
    catch {
        & $stopScript | Out-Null
        throw
    }

    Set-SideBySideWindows -HostPid $hostProc.Id -ClientPid $clientProc.Id

    return [pscustomobject]@{
        Host = $hostProc
        Client = $clientProc
        Stopwatch = $sw
    }
}

$currentFingerprint = Get-SourceFingerprint -Root $gameDir
$needsBuild = $Rebuild.IsPresent -or (-not (Test-Path -LiteralPath $exePath))
if (-not $needsBuild -and -not $NoBuild.IsPresent) {
    if (Test-Path -LiteralPath $stampPath) {
        $stamp = Get-Content -LiteralPath $stampPath -Raw | ConvertFrom-Json
        if ($stamp.sourceFingerprint -ne $currentFingerprint) {
            Write-Output '[Start-LanPcTest] Detected source changes — rebuilding Windows Mono client.'
            $needsBuild = $true
        }
    }
    else {
        $needsBuild = $true
    }
}

if ($needsBuild) {
    if ($NoBuild.IsPresent -and -not (Test-Path -LiteralPath $exePath)) {
        throw "Chưa có $exePath. Hãy bỏ -NoBuild để build Windows test player trước."
    }

    $lockFile = Join-Path $gameDir 'Temp\UnityLockfile'
    if (Test-Path -LiteralPath $lockFile) {
        throw "Thư mục dự án đang được Unity Editor/build khác sử dụng ($lockFile). Hãy đóng hoặc chờ build xong trước khi chạy lại."
    }

    $env:TEMP = 'D:\Unity\Temp'
    $env:TMP = 'D:\Unity\Temp'
    $env:GRADLE_USER_HOME = 'D:\UnityCache\Gradle'
    $env:UPM_CACHE_ROOT = 'D:\UnityCache\Packages'
    New-Item -ItemType Directory -Path 'D:\Unity\Temp', (Join-Path $projectRoot 'Builds\Reports') -Force | Out-Null

    $buildLog = Join-Path $projectRoot 'Builds\Reports\windows_pc_test_build.log'
    Write-Output "[Start-LanPcTest] Building Windows Mono test player -> $exePath"
    $buildSw = [System.Diagnostics.Stopwatch]::StartNew()
    $unityArgs = ('-batchmode -nographics -quit -projectPath "{0}" -buildTarget StandaloneWindows64 -executeMethod Arena.Editor.WindowsTestPlayerBuilder.BuildPcTestPlayer -logFile "{1}"' -f $gameDir, $buildLog)
    $p = Start-Process -FilePath $UnityEditor -ArgumentList $unityArgs -WindowStyle Hidden -PassThru
    $p.WaitForExit()
    $buildSw.Stop()

    if ($p.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $exePath)) {
        throw "Windows PC test build failed (ExitCode=$($p.ExitCode)). Xem log: $buildLog"
    }

    $stampObj = [pscustomobject]@{
        builtUtc = (Get-Date).ToUniversalTime().ToString('o')
        exePath = $exePath
        durationSec = [math]::Round($buildSw.Elapsed.TotalSeconds, 2)
        sourceFingerprint = $currentFingerprint
    }
    $stampObj | ConvertTo-Json | Set-Content -LiteralPath $stampPath -Encoding UTF8
    Write-Output "[Start-LanPcTest] Built ArenaPcTest.exe in $([math]::Round($buildSw.Elapsed.TotalSeconds, 2))s."
}

if ($SmokeTest.IsPresent) {
    $hostState = Join-Path $outDir 'smoke_host.json'
    $clientState = Join-Path $outDir 'smoke_client.json'

    for ($cycle = 1; $cycle -le 2; $cycle++) {
        $pair = Start-Pair -HostStateFile $hostState -ClientStateFile $clientState -UseAutoReady -UseAutoStart
        $deadline = [DateTime]::UtcNow.AddSeconds(25)
        $ok = $false
        $hJson = $null
        $cJson = $null

        while ([DateTime]::UtcNow -lt $deadline) {
            if ((Test-Path -LiteralPath $hostState) -and (Test-Path -LiteralPath $clientState)) {
                try {
                    $hJson = Get-Content -LiteralPath $hostState -Raw | ConvertFrom-Json
                    $cJson = Get-Content -LiteralPath $clientState -Raw | ConvertFrom-Json
                    if ($cJson.connected -eq $true -and
                        $hJson.slotCount -eq 2 -and
                        $cJson.slotCount -eq 2 -and
                        $hJson.maxPlayers -eq $MaxPlayers -and
                        $hJson.roomState -in @('Playing', 'FinalDuel') -and
                        $cJson.roomState -in @('Playing', 'FinalDuel') -and
                        $hJson.playerId -ne $cJson.playerId) {
                        $ok = $true
                        break
                    }
                }
                catch {
                }
            }

            Start-Sleep -Milliseconds 250
        }

        $pair.Stopwatch.Stop()
        $elapsedSec = [math]::Round($pair.Stopwatch.Elapsed.TotalSeconds, 2)
        & $stopScript | Out-Null

        if (-not $ok) {
            throw "SMOKE CYCLE $cycle FAILED after ${elapsedSec}s. Host=$hJson | Client=$cJson"
        }

        Write-Output "[SMOKE CYCLE $cycle PASSED] state=$($hJson.roomState) | launchToPlaying=${elapsedSec}s | slots=$($hJson.slotCount)/$($hJson.maxPlayers) | hostChar=$($hJson.characterId) | clientChar=$($cJson.characterId) | hostFps=$($hJson.fps) | clientFps=$($cJson.fps) | clientPing=$($cJson.pingMs)ms"
        Start-Sleep -Milliseconds 600
    }

    Remove-Item -LiteralPath $hostState, $clientState -Force -ErrorAction SilentlyContinue
    exit 0
}

$launch = Start-Pair -UseAutoReady:$AutoReady -UseAutoStart:$AutoStart
Write-Output "[Start-LanPcTest] Launched Host (PID $($launch.Host.Id)) & Client (PID $($launch.Client.Id)) on 127.0.0.1:$Port | Stop via .\Tools\Stop-LanPcTest.ps1"
