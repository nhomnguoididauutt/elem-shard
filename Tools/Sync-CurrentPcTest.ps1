param(
    [Parameter(Mandatory = $true)]
    [string]$SourceDir,

    [string]$TargetDir = (Join-Path $PSScriptRoot '..\Builds\Windows\CurrentTest'),

    [string]$CommitHash = '',

    [switch]$AllowCustomTargetForTest,

    [switch]$SimulateSwapFailureForTest
)

$ErrorActionPreference = 'Stop'

function Resolve-NormalizedPath([string]$p) {
    return [System.IO.Path]::GetFullPath($p).TrimEnd('\', '/')
}

$repoRoot = Resolve-NormalizedPath (Join-Path $PSScriptRoot '..')
$buildsWindowsRoot = Resolve-NormalizedPath (Join-Path $repoRoot 'Builds\Windows')
$srcFull = Resolve-NormalizedPath $SourceDir
$dstFull = Resolve-NormalizedPath $TargetDir

# 1. Validate source directory is a real ArenaPcTest build.
if (-not (Test-Path -LiteralPath $srcFull -PathType Container)) {
    throw "SourceDir does not exist: $srcFull"
}
$srcExe = Join-Path $srcFull 'ArenaPcTest.exe'
$srcData = Join-Path $srcFull 'ArenaPcTest_Data'
if (-not (Test-Path -LiteralPath $srcExe -PathType Leaf) -or -not (Test-Path -LiteralPath $srcData -PathType Container)) {
    throw "SourceDir is not a valid ArenaPcTest build (missing ArenaPcTest.exe or ArenaPcTest_Data): $srcFull"
}
if ($srcFull.Equals($dstFull, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "SourceDir and TargetDir must be different: $srcFull"
}

# 2. Validate target path is inside Builds\Windows (unless test fixture switch is set).
if (-not $AllowCustomTargetForTest) {
    if (-not $dstFull.StartsWith($buildsWindowsRoot + '\', [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to sync outside Builds\Windows: $dstFull"
    }
}

# 3. Refuse to overwrite unknown/foreign data in TargetDir.
if (Test-Path -LiteralPath $dstFull -PathType Container) {
    $existingItems = @(Get-ChildItem -LiteralPath $dstFull -Force)
    if ($existingItems.Count -gt 0) {
        $hasMeta = Test-Path -LiteralPath (Join-Path $dstFull '.current_test_meta.json') -PathType Leaf
        $hasExe = Test-Path -LiteralPath (Join-Path $dstFull 'ArenaPcTest.exe') -PathType Leaf
        if (-not $hasMeta -and -not $hasExe) {
            throw "Refusing to overwrite TargetDir containing unrecognized files (no .current_test_meta.json or ArenaPcTest.exe): $dstFull"
        }
    }
}

# 4. Refuse if any ArenaPcTest process is running from TargetDir, or if process status cannot be verified.
try {
    $running = @(Get-CimInstance Win32_Process -Filter "Name='ArenaPcTest.exe'" -ErrorAction Stop)
}
catch {
    throw "Cannot verify running ArenaPcTest.exe processes safely; aborting sync. Error: $($_.Exception.Message)"
}

foreach ($proc in $running) {
    if ([string]::IsNullOrWhiteSpace($proc.ExecutablePath)) {
        throw "Found ArenaPcTest.exe (PID=$($proc.ProcessId)) with unreadable ExecutablePath; aborting sync to avoid corrupting a running instance."
    }
    $procDir = Resolve-NormalizedPath (Split-Path -Parent $proc.ExecutablePath)
    if ($procDir.Equals($dstFull, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "ArenaPcTest.exe (PID=$($proc.ProcessId)) is currently running from $dstFull. Close it before syncing."
    }
}

# 5. Stage complete copy + metadata, backup existing target, swap atomically, rollback on failure.
$stagingDir = "$dstFull.staging"
$backupDir = "$dstFull.backup"
if (Test-Path -LiteralPath $stagingDir) { Remove-Item -LiteralPath $stagingDir -Recurse -Force }
if (Test-Path -LiteralPath $backupDir) { Remove-Item -LiteralPath $backupDir -Recurse -Force }

$dstParent = Split-Path -Parent $dstFull
if (-not (Test-Path -LiteralPath $dstParent)) {
    New-Item -ItemType Directory -Path $dstParent -Force | Out-Null
}

Copy-Item -LiteralPath $srcFull -Destination $stagingDir -Recurse -Force

$metaObj = [ordered]@{
    sourceName = Split-Path -Leaf $srcFull
    sourcePath = $srcFull
    commit     = $CommitHash
    syncedUtc  = (Get-Date).ToUniversalTime().ToString('o')
    exeName    = 'ArenaPcTest.exe'
}
$metaJson = $metaObj | ConvertTo-Json -Depth 3
Set-Content -LiteralPath (Join-Path $stagingDir '.current_test_meta.json') -Value $metaJson -Encoding UTF8

$movedOldToBackup = $false
try {
    if (Test-Path -LiteralPath $dstFull) {
        Move-Item -LiteralPath $dstFull -Destination $backupDir -Force
        $movedOldToBackup = $true
    }

    if ($SimulateSwapFailureForTest) {
        throw "Simulated swap failure for rollback verification."
    }

    Move-Item -LiteralPath $stagingDir -Destination $dstFull -Force

    if ($movedOldToBackup -and (Test-Path -LiteralPath $backupDir)) {
        Remove-Item -LiteralPath $backupDir -Recurse -Force
    }
}
catch {
    if (Test-Path -LiteralPath $stagingDir) {
        Remove-Item -LiteralPath $stagingDir -Recurse -Force -ErrorAction SilentlyContinue
    }
    if ($movedOldToBackup -and (Test-Path -LiteralPath $backupDir) -and -not (Test-Path -LiteralPath $dstFull)) {
        Move-Item -LiteralPath $backupDir -Destination $dstFull -Force
    }
    throw "Sync failed and rolled back cleanly: $($_.Exception.Message)"
}

Write-Output "Synced '$srcFull' -> '$dstFull' (commit=$CommitHash)"
