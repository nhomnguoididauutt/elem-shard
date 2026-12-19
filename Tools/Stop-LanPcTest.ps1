$ErrorActionPreference = 'Stop'

$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$outDir = Join-Path $projectRoot 'Builds\Windows\LanPcTest'
$pidFile = Join-Path $outDir 'pids.json'

$stopped = 0
if (Test-Path -LiteralPath $pidFile) {
    try {
        $data = Get-Content -LiteralPath $pidFile -Raw | ConvertFrom-Json
        foreach ($procId in @($data.hostPid, $data.clientPid)) {
            if ($procId -and ($proc = Get-Process -Id ([int]$procId) -ErrorAction SilentlyContinue)) {
                Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
                $stopped += 1
            }
        }
    }
    catch {
    }

    Remove-Item -LiteralPath $pidFile -Force -ErrorAction SilentlyContinue
}

Get-Process -Name 'ArenaPcTest' -ErrorAction SilentlyContinue | ForEach-Object {
    Stop-Process -Id $_.Id -Force -ErrorAction SilentlyContinue
    $stopped += 1
}

Write-Output "[Stop-LanPcTest] Stopped $stopped ArenaPcTest process(es)."
