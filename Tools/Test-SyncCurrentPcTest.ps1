param(
    [string]$EvidencePath = (Join-Path $PSScriptRoot '..\Builds\Tests\SyncCurrentPcTest_FixtureEvidence.txt')
)

$ErrorActionPreference = 'Stop'

$scriptPath = Join-Path $PSScriptRoot 'Sync-CurrentPcTest.ps1'
if (-not (Test-Path -LiteralPath $scriptPath -PathType Leaf)) {
    throw "Sync-CurrentPcTest.ps1 not found: $scriptPath"
}

$tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath()).TrimEnd('\', '/')
$fixtureRoot = Join-Path $tempRoot ("SyncPcTestFixture_" + [System.Guid]::NewGuid().ToString('N').Substring(0, 10))
$lines = New-Object System.Collections.Generic.List[string]
$passed = 0
$failed = 0

function Record-Case([string]$name, [bool]$ok, [string]$detail) {
    if ($ok) {
        $script:passed++
        $lines.Add("[PASS] $name :: $detail")
    }
    else {
        $script:failed++
        $lines.Add("[FAIL] $name :: $detail")
    }
}

try {
    New-Item -ItemType Directory -Path $fixtureRoot -Force | Out-Null
    $buildV1 = Join-Path $fixtureRoot 'Sources\BuildV1'
    $buildV2 = Join-Path $fixtureRoot 'Sources\BuildV2'
    New-Item -ItemType Directory -Path (Join-Path $buildV1 'ArenaPcTest_Data') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $buildV2 'ArenaPcTest_Data') -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $buildV1 'ArenaPcTest.exe') -Value 'V1_EXE' -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $buildV1 'ArenaPcTest_Data\ver.txt') -Value 'V1' -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $buildV2 'ArenaPcTest.exe') -Value 'V2_EXE' -Encoding ASCII
    Set-Content -LiteralPath (Join-Path $buildV2 'ArenaPcTest_Data\ver.txt') -Value 'V2' -Encoding ASCII

    # Case 1: -SimulateSwapFailureForTest outside fixture refused BEFORE any write.
    # Run against an isolated copy of Sync-CurrentPcTest.ps1 inside a fake temp repo so even a guard regression cannot touch the real repo.
    $fakeRepo = Join-Path $fixtureRoot 'FakeRepo'
    $fakeTools = Join-Path $fakeRepo 'Tools'
    New-Item -ItemType Directory -Path $fakeTools -Force | Out-Null
    $fakeScript = Join-Path $fakeTools 'Sync-CurrentPcTest.ps1'
    Copy-Item -LiteralPath $scriptPath -Destination $fakeScript -Force
    $c1Ok = $false; $c1Msg = ''
    try { & $fakeScript -SourceDir $buildV1 -SimulateSwapFailureForTest | Out-Null }
    catch { $c1Msg = $_.Exception.Message; $c1Ok = ($c1Msg -match 'outside an isolated -TestFixtureRoot') }
    $noUnintendedWrite = -not (Test-Path -LiteralPath (Join-Path $fakeRepo 'Builds'))
    Record-Case 'Case01_SimulateSwapOutsideFixtureRefused' ($c1Ok -and $noUnintendedWrite) "noUnintendedWrite=$noUnintendedWrite; msg=$c1Msg"

    # Case 2: Missing sentinel refused.
    $c2Ok = $false; $c2Msg = ''
    try { & $scriptPath -SourceDir $buildV1 -TestFixtureRoot $fixtureRoot | Out-Null }
    catch { $c2Msg = $_.Exception.Message; $c2Ok = ($c2Msg -match 'sentinel') }
    Record-Case 'Case02_MissingSentinelRefused' $c2Ok $c2Msg

    # Create required fixture sentinel.
    Set-Content -LiteralPath (Join-Path $fixtureRoot '.sync_current_pc_test_fixture_sentinel') -Value 'fixture' -Encoding ASCII

    # Case 3: Fresh sync V1 -> CurrentTest + valid marker + source intact + lock released.
    $c3Out = & $scriptPath -SourceDir $buildV1 -CommitHash 'testv1' -TestFixtureRoot $fixtureRoot
    $dstParent = Join-Path $fixtureRoot 'Builds\Windows'
    $dst = Join-Path $dstParent 'CurrentTest'
    $ver1 = (Get-Content -LiteralPath (Join-Path $dst 'ArenaPcTest_Data\ver.txt') -Raw).Trim()
    $meta1 = Get-Content -LiteralPath (Join-Path $dst '.current_test_meta.json') -Raw | ConvertFrom-Json
    $v1Intact = Test-Path -LiteralPath (Join-Path $buildV1 'ArenaPcTest.exe')
    $lockGone = -not (Test-Path -LiteralPath "$dst.sync.lock")
    Record-Case 'Case03_FreshSyncV1' (($ver1 -eq 'V1') -and ($meta1.managedBy -eq 'Sync-CurrentPcTest.ps1') -and $v1Intact -and $lockGone) "$c3Out; lockGone=$lockGone"

    # Case 4: Update V1 -> V2 + pre-existing foreign .backup untouched.
    $foreignBackup = "$dst.backup"
    New-Item -ItemType Directory -Path $foreignBackup -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $foreignBackup 'keep.txt') -Value 'KEEP' -Encoding ASCII
    $c4Out = & $scriptPath -SourceDir $buildV2 -CommitHash 'testv2' -TestFixtureRoot $fixtureRoot
    $ver2 = (Get-Content -LiteralPath (Join-Path $dst 'ArenaPcTest_Data\ver.txt') -Raw).Trim()
    $foreignKeepPath = Join-Path $foreignBackup 'keep.txt'
    $foreignKept = (Test-Path -LiteralPath $foreignKeepPath) -and ((Get-Content -LiteralPath $foreignKeepPath -Raw).Trim() -eq 'KEEP')
    $leftoverRunBackupC4 = @(Get-ChildItem -LiteralPath $dstParent -Force | Where-Object { $_.Name -like 'CurrentTest.backup.*' })
    $v2Intact = Test-Path -LiteralPath (Join-Path $buildV2 'ArenaPcTest.exe')
    Record-Case 'Case04_UpdateV2_PreservesForeignBackup' (($ver2 -eq 'V2') -and $foreignKept -and ($leftoverRunBackupC4.Count -eq 0) -and $v2Intact) "$c4Out; foreignBackupKept=$foreignKept; leftoverRunBackup=$($leftoverRunBackupC4.Count)"

    # Case 5: Mid-copy failure (locked file in source) cleans up ONLY that run's partial staging;
    # target (V2), source (V1), and foreign backup remain intact; lock is released.
    $lockedSrcFile = Join-Path $buildV1 'ArenaPcTest_Data\locked.dat'
    Set-Content -LiteralPath $lockedSrcFile -Value 'LOCKED_PAYLOAD' -Encoding ASCII
    $lockHandle = [System.IO.File]::Open($lockedSrcFile, [System.IO.FileMode]::Open, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
    $c5Ok = $false; $c5Msg = ''
    try {
        try { & $scriptPath -SourceDir $buildV1 -CommitHash 'midcopyfail' -TestFixtureRoot $fixtureRoot | Out-Null }
        catch { $c5Msg = $_.Exception.Message; $c5Ok = ($c5Msg -match 'target untouched') }
    }
    finally {
        $lockHandle.Dispose()
        Remove-Item -LiteralPath $lockedSrcFile -Force -ErrorAction SilentlyContinue
    }
    $leftoverStaging = @(Get-ChildItem -LiteralPath $dstParent -Force | Where-Object { $_.Name -like 'CurrentTest.staging.*' })
    $verAfterMid = (Get-Content -LiteralPath (Join-Path $dst 'ArenaPcTest_Data\ver.txt') -Raw).Trim()
    $foreignAfterMid = Test-Path -LiteralPath (Join-Path $foreignBackup 'keep.txt')
    $v1AfterMid = Test-Path -LiteralPath (Join-Path $buildV1 'ArenaPcTest.exe')
    $lockGoneAfterMid = -not (Test-Path -LiteralPath "$dst.sync.lock")
    Record-Case 'Case05_MidCopyFailure_CleansStaging_PreservesAll' ($c5Ok -and ($leftoverStaging.Count -eq 0) -and ($verAfterMid -eq 'V2') -and $foreignAfterMid -and $v1AfterMid -and $lockGoneAfterMid) "leftoverStaging=$($leftoverStaging.Count); target=$verAfterMid; v1Intact=$v1AfterMid; foreignKept=$foreignAfterMid; lockGone=$lockGoneAfterMid"

    # Case 6: Simulated swap failure -> clean rollback to V2 + source V1 intact + lock released.
    $c6Ok = $false; $c6Msg = ''
    try { & $scriptPath -SourceDir $buildV1 -CommitHash 'failv1' -TestFixtureRoot $fixtureRoot -SimulateSwapFailureForTest | Out-Null }
    catch { $c6Msg = $_.Exception.Message; $c6Ok = ($c6Msg -match 'rolled back cleanly') }
    $verAfterRb = (Get-Content -LiteralPath (Join-Path $dst 'ArenaPcTest_Data\ver.txt') -Raw).Trim()
    $v1AfterRb = Test-Path -LiteralPath (Join-Path $buildV1 'ArenaPcTest.exe')
    $lockGoneAfterRb = -not (Test-Path -LiteralPath "$dst.sync.lock")
    $leftoverRunBackupRb = @(Get-ChildItem -LiteralPath $dstParent -Force | Where-Object { $_.Name -like 'CurrentTest.backup.*' })
    $foreignAfterRb = (Test-Path -LiteralPath $foreignKeepPath) -and ((Get-Content -LiteralPath $foreignKeepPath -Raw).Trim() -eq 'KEEP')
    Record-Case 'Case06_SwapFailure_RollbackCleanly' ($c6Ok -and ($verAfterRb -eq 'V2') -and $v1AfterRb -and $lockGoneAfterRb -and ($leftoverRunBackupRb.Count -eq 0) -and $foreignAfterRb) "target=$verAfterRb; v1Intact=$v1AfterRb; lockGone=$lockGoneAfterRb; leftoverRunBackup=$($leftoverRunBackupRb.Count); foreignKept=$foreignAfterRb"

    # Case 7: Concurrency lock blocks second sync + source/target intact.
    $lockPath = "$dst.sync.lock"
    $fs = [System.IO.File]::Open($lockPath, [System.IO.FileMode]::OpenOrCreate, [System.IO.FileAccess]::ReadWrite, [System.IO.FileShare]::None)
    $c7Ok = $false; $c7Msg = ''
    try {
        try { & $scriptPath -SourceDir $buildV1 -TestFixtureRoot $fixtureRoot | Out-Null }
        catch { $c7Msg = $_.Exception.Message; $c7Ok = ($c7Msg -match 'sync lock') }
    }
    finally {
        $fs.Dispose()
        Remove-Item -LiteralPath $lockPath -Force -ErrorAction SilentlyContinue
    }
    $verAfterLock = (Get-Content -LiteralPath (Join-Path $dst 'ArenaPcTest_Data\ver.txt') -Raw).Trim()
    Record-Case 'Case07_ConcurrencyLock' ($c7Ok -and ($verAfterLock -eq 'V2') -and (Test-Path -LiteralPath (Join-Path $buildV1 'ArenaPcTest.exe'))) $c7Msg

    # Case 8: Source == Target refused + intact.
    $c8Ok = $false; $c8Msg = ''
    try { & $scriptPath -SourceDir $dst -TestFixtureRoot $fixtureRoot | Out-Null }
    catch { $c8Msg = $_.Exception.Message; $c8Ok = ($c8Msg -match 'equal or nested') }
    Record-Case 'Case08_SourceEqualsTargetRefused' ($c8Ok -and (Test-Path -LiteralPath (Join-Path $dst 'ArenaPcTest.exe'))) $c8Msg

    # Case 9: Reparse point (junction) as SourceDir refused + real source intact.
    $junc = Join-Path $fixtureRoot 'Sources\BuildV1_Junction'
    cmd /c "mklink /J `"$junc`" `"$buildV1`"" | Out-Null
    $c9Ok = $false; $c9Msg = ''
    try { & $scriptPath -SourceDir $junc -TestFixtureRoot $fixtureRoot | Out-Null }
    catch { $c9Msg = $_.Exception.Message; $c9Ok = ($c9Msg -match 'reparse point') }
    cmd /c "rmdir `"$junc`"" | Out-Null
    Record-Case 'Case09_ReparsePointRefused' ($c9Ok -and (Test-Path -LiteralPath (Join-Path $buildV1 'ArenaPcTest.exe'))) $c9Msg

    # Case 10: Existing target WITHOUT valid marker (even WITH ArenaPcTest.exe) refused + intact.
    Remove-Item -LiteralPath (Join-Path $dst '.current_test_meta.json') -Force
    $c10Ok = $false; $c10Msg = ''
    try { & $scriptPath -SourceDir $buildV1 -TestFixtureRoot $fixtureRoot | Out-Null }
    catch { $c10Msg = $_.Exception.Message; $c10Ok = ($c10Msg -match 'lacking a valid \.current_test_meta\.json marker') }
    $verStillV2 = (Get-Content -LiteralPath (Join-Path $dst 'ArenaPcTest_Data\ver.txt') -Raw).Trim()
    Record-Case 'Case10_MissingMarkerWithExeRefused' ($c10Ok -and ($verStillV2 -eq 'V2') -and (Test-Path -LiteralPath (Join-Path $buildV1 'ArenaPcTest.exe'))) $c10Msg

    $lines.Insert(0, "Tools/Test-SyncCurrentPcTest.ps1 Offline Fixture Verification | Passed=$passed Failed=$failed | Utc=$((Get-Date).ToUniversalTime().ToString('o'))")
    $evDir = Split-Path -Parent $EvidencePath
    if (-not [string]::IsNullOrEmpty($evDir)) {
        New-Item -ItemType Directory -Path $evDir -Force | Out-Null
    }
    Set-Content -LiteralPath $EvidencePath -Value $lines -Encoding UTF8
    $lines | ForEach-Object { Write-Output $_ }
    if ($failed -gt 0) { exit 1 }
}
finally {
    if (Test-Path -LiteralPath $fixtureRoot) {
        try {
            Remove-Item -LiteralPath $fixtureRoot -Recurse -Force -ErrorAction Stop
        }
        catch {
            throw "Fixture cleanup failed for '$fixtureRoot': $($_.Exception.Message)"
        }
        if (Test-Path -LiteralPath $fixtureRoot) {
            throw "Fixture cleanup failed: '$fixtureRoot' still exists."
        }
    }
}
