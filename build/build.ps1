<#
.SYNOPSIS
    Builds, tests and packages ZIPMASTER on Windows.

.DESCRIPTION
    1. Checks for the .NET 8 SDK (offers to install it with winget if missing)
    2. Restores NuGet packages and builds the solution in Release mode
    3. Runs the automated test suite
    4. Publishes a self-contained win-x64 ZIPMASTER.exe (no .NET installation needed by users)
    5. Runs ZIPMASTER's built-in UI self-test (every window, page and dialog in both themes)
    6. Compiles ZIPMASTER_Setup.exe with the portable Inno Setup compiler in tools\InnoSetup

    Everything is written to .\artifacts, including build.log.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File build\build.ps1
#>
param(
    [switch]$SkipTests,
    [switch]$SkipSelfTest,
    [switch]$SkipInstaller
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $PSScriptRoot
Set-Location $Root
$Artifacts = Join-Path $Root 'artifacts'
New-Item -ItemType Directory -Force -Path $Artifacts | Out-Null
$Log = Join-Path $Artifacts 'build.log'
Start-Transcript -Path $Log -Force | Out-Null

function Step([string]$Text) { Write-Host ""; Write-Host "==> $Text" -ForegroundColor Cyan }
function Fail([string]$Text) { Write-Host "BUILD FAILED: $Text" -ForegroundColor Red; Stop-Transcript | Out-Null; exit 1 }
function Run([string]$Exe, [string[]]$Arguments) {
    & $Exe @Arguments
    if ($LASTEXITCODE -ne 0) { Fail "$Exe $($Arguments -join ' ') exited with code $LASTEXITCODE" }
}

$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

# ---------------------------------------------------------------- 1. .NET 8 SDK
Step 'Checking for the .NET 8 SDK'
$hasSdk = $false
try { $hasSdk = [bool]((& dotnet --list-sdks 2>$null) -match '^(8|9|[1-9][0-9])\.') } catch { $hasSdk = $false }
if (-not $hasSdk) {
    Write-Host 'The .NET 8 SDK is required to build ZIPMASTER (end users do NOT need it).' -ForegroundColor Yellow
    $answer = Read-Host 'Install it now with winget (Microsoft.DotNet.SDK.8)? [Y/N]'
    if ($answer -notmatch '^[Yy]') { Fail 'The .NET 8 SDK is not installed. Get it from https://dotnet.microsoft.com/download/dotnet/8.0' }
    Run 'winget' @('install', '--id', 'Microsoft.DotNet.SDK.8', '-e', '--accept-package-agreements', '--accept-source-agreements')
    $env:PATH = [Environment]::GetEnvironmentVariable('PATH', 'Machine') + ';' + [Environment]::GetEnvironmentVariable('PATH', 'User')
}
& dotnet --version

# ---------------------------------------------------------------- 2. Build
Step 'Restoring NuGet packages'
Run 'dotnet' @('restore', 'ZIPMASTER.sln')
Step 'Building (Release)'
Run 'dotnet' @('build', 'ZIPMASTER.sln', '-c', 'Release', '--no-restore', '-warnaserror:false')

# ---------------------------------------------------------------- 3. Tests
if (-not $SkipTests) {
    Step 'Running automated tests'
    $results = Join-Path $Artifacts 'test-results'
    Run 'dotnet' @('test', 'tests\ZipMaster.Core.Tests\ZipMaster.Core.Tests.csproj', '-c', 'Release', '--no-build',
        '--logger', 'trx;LogFileName=test-results.trx', '--logger', 'console;verbosity=normal', '--results-directory', $results)
}

# ---------------------------------------------------------------- 4. Publish
Step 'Publishing self-contained ZIPMASTER.exe (win-x64)'
$Publish = Join-Path $Artifacts 'publish\win-x64'
if (Test-Path $Publish) { Remove-Item $Publish -Recurse -Force }
Run 'dotnet' @('publish', 'src\ZipMaster.App\ZipMaster.App.csproj', '-c', 'Release', '-r', 'win-x64', '-o', $Publish)
$Exe = Join-Path $Publish 'ZIPMASTER.exe'
if (-not (Test-Path $Exe)) { Fail 'ZIPMASTER.exe was not produced.' }
Copy-Item $Exe (Join-Path $Artifacts 'ZIPMASTER.exe') -Force

# ---------------------------------------------------------------- 5. UI self-test
if (-not $SkipSelfTest) {
    Step 'Running the UI self-test (opens and closes every window)'
    $report = Join-Path $Artifacts 'selftest.txt'
    $process = Start-Process -FilePath $Exe -ArgumentList @('--self-test', "`"$report`"") -PassThru -Wait
    if (Test-Path $report) { Get-Content $report | Select-Object -Last 15 }
    if ($process.ExitCode -ne 0) { Fail "UI self-test failed (exit code $($process.ExitCode)). See $report" }
}

# ---------------------------------------------------------------- 6. Installer
if (-not $SkipInstaller) {
    Step 'Building ZIPMASTER_Setup.exe with Inno Setup'
    $iscc = Join-Path $Root 'tools\InnoSetup\ISCC.exe'
    if (-not (Test-Path $iscc)) {
        $iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
    }
    if (-not $iscc) { Fail 'Inno Setup compiler (ISCC.exe) not found.' }
    Run $iscc @('/Q', "/DPublishDir=$Publish", 'installer\ZIPMASTER.iss')
    $setup = Join-Path $Artifacts 'installer\ZIPMASTER_Setup.exe'
    if (-not (Test-Path $setup)) { Fail 'ZIPMASTER_Setup.exe was not produced.' }
    Copy-Item $setup (Join-Path $Artifacts 'ZIPMASTER_Setup.exe') -Force
}

Step 'Done'
Get-ChildItem $Artifacts -File | Where-Object { $_.Extension -eq '.exe' } |
    ForEach-Object { '{0,-24} {1,10:N1} MB' -f $_.Name, ($_.Length / 1MB) } | Write-Host
Write-Host "Build log: $Log" -ForegroundColor Green
Stop-Transcript | Out-Null
exit 0
