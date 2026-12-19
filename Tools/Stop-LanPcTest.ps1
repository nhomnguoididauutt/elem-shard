param(
    [switch]$OnlyOwned
)

$ErrorActionPreference = 'Stop'

$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$outDir = Join-Path $projectRoot 'Builds\Windows\LanPcTest'
$expectedExe = (Join-Path $outDir 'ArenaPcTest.exe').ToLowerInvariant()
$pidFile = Join-Path $outDir 'pids.json'

function Stop-VerifiedProcess {
    param(
        [int]$ProcessId,
        [string]$ExpectedPathLower,
        [long]$ExpectedStartTicks = 0
    )

    if ($ProcessId -le 0) {
        return $false
    }

    $proc = Get-Process -Id $ProcessId -ErrorAction SilentlyContinue
    if (-not $proc) {
        return $false
    }

    $actualPath = ''
    try {
        if ($proc.Path) {
            $actualPath = $proc.Path.ToLowerInvariant()
        }
    }
    catch {
        return $false
    }

    if ($actualPath -ne $ExpectedPathLower) {
        Write-Host "[Stop-LanPcTest] Skip PID $ProcessId (executable path mismatch; likely recycled PID)."
        return $false
    }

    if ($ExpectedStartTicks -gt 0) {
        try {
            $actualTicks = $proc.StartTime.ToUniversalTime().Ticks
            if ([Math]::Abs($actualTicks - $ExpectedStartTicks) -gt 20000000L) {
                Write-Host "[Stop-LanPcTest] Skip PID $ProcessId (start time mismatch; likely recycled PID)."
                return $false
            }
        }
        catch {
            return $false
        }
    }

    Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
    return $true
}

$stopped = 0
if (Test-Path -LiteralPath $pidFile) {
    try {
        $data = Get-Content -LiteralPath $pidFile -Raw | ConvertFrom-Json
        $exeToCheck = if ($data.exePath) { ([string]$data.exePath).ToLowerInvariant() } else { $expectedExe }

        if ($data.hostPid) {
            if (Stop-VerifiedProcess -ProcessId ([int]$data.hostPid) -ExpectedPathLower $exeToCheck -ExpectedStartTicks ([long]($data.hostStartTicks))) {
                $stopped += 1
            }
        }

        if ($data.clientPid) {
            if (Stop-VerifiedProcess -ProcessId ([int]$data.clientPid) -ExpectedPathLower $exeToCheck -ExpectedStartTicks ([long]($data.clientStartTicks))) {
                $stopped += 1
            }
        }
    }
    catch {
        Write-Output "[Stop-LanPcTest] Warning reading pids.json: $($_.Exception.Message)"
    }

    Remove-Item -LiteralPath $pidFile -Force -ErrorAction SilentlyContinue
}

Write-Output "[Stop-LanPcTest] Stopped $stopped tracked launcher process(es)."
