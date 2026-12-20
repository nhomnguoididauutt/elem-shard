param(
    [Parameter(Mandatory = $true)]
    [string]$SourceDir,

    [string]$CommitHash = '',

    [string]$TestFixtureRoot = '',

    [switch]$SimulateSwapFailureForTest
)

$ErrorActionPreference = 'Stop'

function Resolve-NormalizedPath([string]$p) {
    if ([string]::IsNullOrWhiteSpace($p)) {
        throw "Path cannot be null or empty."
    }
    return [System.IO.Path]::GetFullPath($p).TrimEnd('\', '/')
}

function Test-PathOverlap([string]$pathA, [string]$pathB) {
    $a = Resolve-NormalizedPath $pathA
    $b = Resolve-NormalizedPath $pathB
    if ($a.Equals($b, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $true
    }
    if ($a.StartsWith($b + '\', [System.StringComparison]::OrdinalIgnoreCase)) {
        return $true
    }
    if ($b.StartsWith($a + '\', [System.StringComparison]::OrdinalIgnoreCase)) {
        return $true
    }
    return $false
}

function Assert-NoReparsePointOnChain([string]$path, [string]$label) {
    $current = [System.IO.Path]::GetFullPath($path)
    while (-not [string]::IsNullOrEmpty($current)) {
        if (Test-Path -LiteralPath $current) {
            $item = Get-Item -LiteralPath $current -Force
            if (($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Refusing to operate on reparse point ($label): $current"
            }
        }
        $parent = [System.IO.Path]::GetDirectoryName($current)
        if ([string]::IsNullOrEmpty($parent) -or $parent.Equals($current, [System.StringComparison]::OrdinalIgnoreCase)) {
            break
        }
        $current = $parent
    }
}

function Assert-NoReparsePointInTree([string]$rootPath, [string]$label) {
    if (-not (Test-Path -LiteralPath $rootPath)) {
        return
    }
    Assert-NoReparsePointOnChain -path $rootPath -label $label
    $items = Get-ChildItem -LiteralPath $rootPath -Recurse -Force -ErrorAction Stop
    foreach ($item in $items) {
        if (($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
            throw "Refusing to operate on directory containing reparse point ($label): $($item.FullName)"
        }
    }
}

function Test-ValidTargetMarker([string]$targetDir) {
    $metaPath = Join-Path $targetDir '.current_test_meta.json'
    if (-not (Test-Path -LiteralPath $metaPath -PathType Leaf)) {
        return $false
    }
    $metaItem = Get-Item -LiteralPath $metaPath -Force
    if (($metaItem.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
        return $false
    }
    try {
        $raw = Get-Content -LiteralPath $metaPath -Raw -Encoding UTF8 -ErrorAction Stop
        $obj = $raw | ConvertFrom-Json -ErrorAction Stop
        if ($null -eq $obj) { return $false }
        if ($obj.managedBy -ne 'Sync-CurrentPcTest.ps1') { return $false }
        if ($obj.exeName -ne 'ArenaPcTest.exe') { return $false }
        if ([string]::IsNullOrWhiteSpace([string]$obj.sourceName)) { return $false }
        return $true
    }
    catch {
        return $false
    }
}

if ($SimulateSwapFailureForTest -and [string]::IsNullOrWhiteSpace($TestFixtureRoot)) {
    throw "Refusing to use -SimulateSwapFailureForTest outside an isolated -TestFixtureRoot."
}

$repoRoot = Resolve-NormalizedPath (Join-Path $PSScriptRoot '..')
$effectiveRoot = $repoRoot

if (-not [string]::IsNullOrWhiteSpace($TestFixtureRoot)) {
    $tempRoot = Resolve-NormalizedPath ([System.IO.Path]::GetTempPath())
    $fixtureFull = Resolve-NormalizedPath $TestFixtureRoot
    Assert-NoReparsePointOnChain -path $tempRoot -label 'TempRoot'
    Assert-NoReparsePointOnChain -path $fixtureFull -label 'TestFixtureRoot'

    if (-not $fixtureFull.StartsWith($tempRoot + '\', [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "TestFixtureRoot must be strictly inside system temp directory ($tempRoot): $fixtureFull"
    }
    if (Test-PathOverlap -pathA $fixtureFull -pathB $repoRoot) {
        throw "TestFixtureRoot must not overlap repository root: $fixtureFull"
    }
    $sentinelPath = Join-Path $fixtureFull '.sync_current_pc_test_fixture_sentinel'
    if (-not (Test-Path -LiteralPath $sentinelPath -PathType Leaf)) {
        throw "TestFixtureRoot is missing required sentinel file (.sync_current_pc_test_fixture_sentinel): $fixtureFull"
    }
    $sentinelItem = Get-Item -LiteralPath $sentinelPath -Force
    if (($sentinelItem.Attributes -band [System.IO.FileAttributes]::ReparsePoint) -ne 0) {
        throw "TestFixtureRoot sentinel must not be a reparse point: $sentinelPath"
    }
    $effectiveRoot = $fixtureFull
}

$buildsWindowsRoot = Resolve-NormalizedPath (Join-Path $effectiveRoot 'Builds\Windows')
$dstFull = Resolve-NormalizedPath (Join-Path $buildsWindowsRoot 'CurrentTest')
$srcFull = Resolve-NormalizedPath $SourceDir

# 1. Validate canonical paths, reparse points, and parent-child relationships BEFORE any write or delete.
Assert-NoReparsePointOnChain -path $srcFull -label 'SourceDir'
Assert-NoReparsePointOnChain -path $buildsWindowsRoot -label 'BuildsWindowsRoot'
Assert-NoReparsePointOnChain -path $dstFull -label 'TargetDir'

if (-not (Test-Path -LiteralPath $srcFull -PathType Container)) {
    throw "SourceDir does not exist: $srcFull"
}
Assert-NoReparsePointInTree -rootPath $srcFull -label 'SourceDir'

$srcExe = Join-Path $srcFull 'ArenaPcTest.exe'
$srcData = Join-Path $srcFull 'ArenaPcTest_Data'
if (-not (Test-Path -LiteralPath $srcExe -PathType Leaf) -or -not (Test-Path -LiteralPath $srcData -PathType Container)) {
    throw "SourceDir is not a valid ArenaPcTest build (missing ArenaPcTest.exe or ArenaPcTest_Data): $srcFull"
}

if (Test-PathOverlap -pathA $srcFull -pathB $dstFull) {
    throw "SourceDir and TargetDir must not be equal or nested: Source='$srcFull', Target='$dstFull'"
}

$runId = [System.Guid]::NewGuid().ToString('N').Substring(0, 12)
$stagingDir = Resolve-NormalizedPath "$dstFull.staging.$runId"
$backupDir = Resolve-NormalizedPath "$dstFull.backup.$runId"
$lockFile = Resolve-NormalizedPath "$dstFull.sync.lock"

foreach ($aux in @(
    @{ Path = $stagingDir; Label = 'StagingDir' },
    @{ Path = $backupDir;  Label = 'BackupDir'  },
    @{ Path = $lockFile;   Label = 'LockFile'   }
)) {
    Assert-NoReparsePointOnChain -path $aux.Path -label $aux.Label
    if (Test-PathOverlap -pathA $srcFull -pathB $aux.Path) {
        throw "SourceDir overlaps $($aux.Label): Source='$srcFull', $($aux.Label)='$($aux.Path)'"
    }
    if (Test-PathOverlap -pathA $dstFull -pathB $aux.Path) {
        throw "TargetDir overlaps $($aux.Label): Target='$dstFull', $($aux.Label)='$($aux.Path)'"
    }
}

# 2. Refuse to touch an existing TargetDir lacking a valid Sync-CurrentPcTest marker (even if ArenaPcTest.exe exists).
if (Test-Path -LiteralPath $dstFull) {
    if (-not (Test-Path -LiteralPath $dstFull -PathType Container)) {
        throw "Refusing to overwrite non-directory at TargetDir: $dstFull"
    }
    Assert-NoReparsePointInTree -rootPath $dstFull -label 'TargetDir'
    $existingItems = @(Get-ChildItem -LiteralPath $dstFull -Force)
    if ($existingItems.Count -gt 0) {
        if (-not (Test-ValidTargetMarker -targetDir $dstFull)) {
            throw "Refusing to overwrite existing TargetDir lacking a valid .current_test_meta.json marker: $dstFull"
        }
    }
}

# 3. Refuse if any ArenaPcTest process is running from TargetDir, or if process status cannot be verified.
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

# 4. Ensure parent directory exists and acquire exclusive concurrency lock.
if (-not (Test-Path -LiteralPath $buildsWindowsRoot)) {
    New-Item -ItemType Directory -Path $buildsWindowsRoot -Force | Out-Null
}
Assert-NoReparsePointOnChain -path $buildsWindowsRoot -label 'BuildsWindowsRoot'

$lockStream = $null
try {
    try {
        $lockStream = [System.IO.File]::Open(
            $lockFile,
            [System.IO.FileMode]::OpenOrCreate,
            [System.IO.FileAccess]::ReadWrite,
            [System.IO.FileShare]::None
        )
    }
    catch {
        throw "Cannot acquire sync lock '$lockFile' (another sync may be running): $($_.Exception.Message)"
    }

    if ((Test-Path -LiteralPath $stagingDir) -or (Test-Path -LiteralPath $backupDir)) {
        throw "Per-run staging or backup path already exists unexpectedly: '$stagingDir' / '$backupDir'"
    }

    # 5. Stage complete copy + valid marker, backup existing target, swap, and report rollback accurately.
    $copyStarted = $false
    $movedOldToBackup = $false
    $swappedNewIn = $false

    try {
        $copyStarted = $true
        Copy-Item -LiteralPath $srcFull -Destination $stagingDir -Recurse -Force

        $metaObj = [ordered]@{
            managedBy  = 'Sync-CurrentPcTest.ps1'
            sourceName = Split-Path -Leaf $srcFull
            sourcePath = $srcFull
            commit     = $CommitHash
            syncedUtc  = (Get-Date).ToUniversalTime().ToString('o')
            exeName    = 'ArenaPcTest.exe'
        }
        $metaJson = $metaObj | ConvertTo-Json -Depth 3
        Set-Content -LiteralPath (Join-Path $stagingDir '.current_test_meta.json') -Value $metaJson -Encoding UTF8

        if (Test-Path -LiteralPath $dstFull) {
            Move-Item -LiteralPath $dstFull -Destination $backupDir -Force
            $movedOldToBackup = $true
        }

        if ($SimulateSwapFailureForTest) {
            throw "Simulated swap failure for rollback verification."
        }

        Move-Item -LiteralPath $stagingDir -Destination $dstFull -Force
        $swappedNewIn = $true

        if ($movedOldToBackup -and (Test-Path -LiteralPath $backupDir)) {
            Remove-Item -LiteralPath $backupDir -Recurse -Force
        }
    }
    catch {
        $origErr = $_.Exception.Message

        if ($swappedNewIn) {
            throw "Sync swapped new build into '$dstFull', but post-swap cleanup failed (backup may remain at '$backupDir'): $origErr"
        }

        if ($copyStarted -and (Test-Path -LiteralPath $stagingDir)) {
            try {
                Remove-Item -LiteralPath $stagingDir -Recurse -Force -ErrorAction Stop
            }
            catch {
                # Best-effort staging cleanup; primary rollback status is reported below.
            }
        }

        if ($movedOldToBackup) {
            try {
                if ((Test-Path -LiteralPath $backupDir) -and -not (Test-Path -LiteralPath $dstFull)) {
                    Move-Item -LiteralPath $backupDir -Destination $dstFull -Force -ErrorAction Stop
                }
                else {
                    throw "Backup missing or target still occupied during rollback."
                }
            }
            catch {
                throw "CRITICAL: Sync failed ($origErr) AND rollback failed ($($_.Exception.Message)). Backup may remain at '$backupDir'."
            }
            throw "Sync failed and rolled back cleanly: $origErr"
        }

        throw "Sync failed before modifying target (target untouched): $origErr"
    }
}
finally {
    if ($null -ne $lockStream) {
        $lockStream.Dispose()
        Remove-Item -LiteralPath $lockFile -Force -ErrorAction SilentlyContinue
    }
}

Write-Output "Synced '$srcFull' -> '$dstFull' (commit=$CommitHash)"
