param(
    [string]$Project = (Join-Path $PSScriptRoot '..\Game'),
    [string]$Editor = 'D:\Unity\Editor\6000.7.1f1\Editor\Unity.exe'
)

$ErrorActionPreference = 'Stop'
$Project = (Resolve-Path -LiteralPath $Project).Path
$version = Get-Content -LiteralPath "$Project\ProjectSettings\ProjectVersion.txt" -First 1
if ($version -ne 'm_EditorVersion: 6000.7.1f1') { throw "Unexpected project version: $version" }
if (Test-Path -LiteralPath "$Project\Temp\UnityLockfile") { throw "Close the open project before testing: $Project" }

$output = Join-Path $PSScriptRoot '..\Builds\Tests'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$run = Join-Path (Resolve-Path -LiteralPath $output).Path (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
$arguments = '-batchmode -nographics -projectPath "{0}" -runTests -testPlatform EditMode -assemblyNames Game.Tests.EditMode -testResults "{1}.xml" -logFile "{1}.log"' -f $Project, $run
$process = Start-Process -FilePath $Editor -ArgumentList $arguments -WindowStyle Hidden -PassThru
$process.WaitForExit()
if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath "$run.xml")) {
    throw "Unity exit code $($process.ExitCode). See $run.log"
}

[xml]$report = Get-Content -LiteralPath "$run.xml" -Raw
$result = $report.'test-run'
$result | Select-Object result, total, passed, failed, skipped
if ($result.result -ne 'Passed' -or [int]$result.total -eq 0 -or $result.total -ne $result.passed) {
    throw "Incomplete or failed EditMode run. See $run.xml"
}
$fixtures = $report.SelectNodes("//test-suite[@type='TestFixture']") | ForEach-Object { $_.GetAttribute('name') }
foreach ($suite in 'CoreIdentifiersTests','GameClockTests','GameRandomTests','GameConfigAndContextTests','InMemoryGameLoggerTests','AndroidProjectTests') {
    if ($suite -notin $fixtures) { throw "Missing fixture $suite in $run.xml" }
}
Write-Output "Report: $run.xml"
