#Requires -Version 5.1
<#
.SYNOPSIS
    MindAttic.Launcher's run menu: 1) Redeploy  2) Run Debug  3) Run Release  (the MindAttic standard, MAT-T279).

.DESCRIPTION
    A thin wrapper over the shared deploy-lib.ps1 (Invoke-AppRun), the pilot for MAT-T256 (M.LNCH-T145). run.bat
    beside it (written by deploy-lib.ps1's Write-RunBat) opens the same menu on a double-click.
      1) Redeploy     builds Debug and Release to R:\MindAttic\Apps\MindAttic.Launcher\{Debug,Release}
                      Debug   framework-dependent (fast rebuilds, the dev/test copy)
                      Release self-contained single-file win-x64 (no .NET runtime needed)
      2) Run Debug    R:\...\Debug\MindAttic.Launcher.exe in this console; extra arguments pass through
      3) Run Release  R:\...\Release\MindAttic.Launcher.exe, started the way a double-click would start it

    The Launcher's own differences, in the override block below:
      - PostBuild writes repo.path beside each exe (the deployed exe has no repo above it to walk up to, so
        ExePath reads it to find this script, the workspace root and git), then runs the exe with
        --write-settings-manifest so MindAttic Vault shows this build's settings (LAMP step 7, M.LNCH-T102).
      - VirtualDesktopAccessor.dll and its LICENSE are csproj Content items, so dotnet publish puts them beside
        the exe in both configs; nothing extra to copy.

    A Redeploy stops only what runs from the R:\ folder it replaces. Copies running from the old
    C:\Apps\MindAttic.Launcher (the dashboard's per-tab `host ...` processes, the desktop shortcut) are left alone.

    Callers from before the shared menu (removed with C:\Apps\MindAttic.Launcher, M.LNCH-T146):
      -WaitPid <pid>   the in-app Redeploy (MainMenuCommand): wait for that menu to exit, Redeploy, then run the
                       fresh Release exe in this console with the pass-through arguments (e.g. --account x).
      no switches, output redirected (ExePath.EnsureFresh before opening a tab) or started by the old
                       C:\Apps\MindAttic.Launcher\run.bat: does nothing and exits 0, so neither blocks on the menu.

.EXAMPLE
    .\run.ps1                    the menu
    .\run.ps1 -Redeploy          build and deploy both configs
    .\run.ps1 -RunDebug --tab Foo
    .\run.ps1 -RunRelease -DryRun
#>
param(
    [switch]$Redeploy,
    [switch]$RunDebug,
    [switch]$RunRelease,
    [switch]$DryRun,
    [int]$WaitPid = 0,
    [Parameter(ValueFromRemainingArguments = $true)][string[]]$AppArgs = @()
)
$ErrorActionPreference = 'Stop'

$repoRoot = $PSScriptRoot
$Override = @{
    Exe       = 'MindAttic.Launcher.exe'
    Plan      = @{ Kind = 'dotnet'; Projects = @("$repoRoot\MindAttic.Launcher\MindAttic.Launcher.csproj") }
    PostBuild = {
        param($Config, $Out)
        Set-Content -LiteralPath (Join-Path $Out 'repo.path') -Value $repoRoot -Encoding UTF8
        $exe = Join-Path $Out 'MindAttic.Launcher.exe'
        $manifest = Start-Process -FilePath $exe -ArgumentList '--write-settings-manifest' -WorkingDirectory $Out -Wait -PassThru -WindowStyle Hidden
        if ($manifest.ExitCode -ne 0) { Write-Host "  (--write-settings-manifest exited $($manifest.ExitCode); the Launcher writes it on its next start)" -ForegroundColor DarkYellow }
    }.GetNewClosure()
}

$legacyCaller = -not ($Redeploy -or $RunDebug -or $RunRelease -or $WaitPid -gt 0) -and
    ([Console]::IsOutputRedirected -or [Console]::IsInputRedirected -or $env:APP_EXE -like 'C:\Apps\MindAttic.Launcher\*')
if ($legacyCaller) {
    Write-Host 'run.ps1: nothing to do without -Redeploy/-RunDebug/-RunRelease (deploys go to R:\MindAttic\Apps\MindAttic.Launcher; run.bat in the repo opens the menu).'
    exit 0
}

function Find-DeployLib {
    if ($env:MINDATTIC_DEPLOY_LIB -and (Test-Path -LiteralPath $env:MINDATTIC_DEPLOY_LIB)) { return $env:MINDATTIC_DEPLOY_LIB }
    $roots = @()
    $d = $PSScriptRoot
    while ($d) { $roots += $d; $d = Split-Path -Parent $d }
    $roots += 'D:\Projects\MindAttic'
    foreach ($r in $roots) {
        foreach ($rel in 'MindAttic.Agency\shared\deploy-lib.ps1', 'mindattic-agent-standard\shared\deploy-lib.ps1') {
            $p = Join-Path $r $rel
            if (Test-Path -LiteralPath $p) { return $p }
        }
    }
    throw 'deploy-lib.ps1 not found: clone MindAttic.Agency beside this repo, or set MINDATTIC_DEPLOY_LIB to its path.'
}

. (Find-DeployLib)

if ($WaitPid -gt 0) {
    # Cap the wait: the swap only stops what runs from R:\, so a lingering menu elsewhere doesn't block it.
    try { Wait-Process -Id $WaitPid -Timeout 30 -ErrorAction SilentlyContinue } catch { }
    try {
        Invoke-AppRun -Repo $PSScriptRoot -Redeploy -DryRun:$DryRun -Override $Override
    } catch {
        Write-Host "Redeploy FAILED: $($_.Exception.Message)" -ForegroundColor Red
        Write-Host '  Not launching a stale build. Fix the build above, then relaunch.' -ForegroundColor Yellow
        Write-Host '  Press any key to close this tab...' -ForegroundColor DarkGray
        [void][System.Console]::ReadKey($true)
        exit 1
    }
    $exe = Find-AppExe -Folder (Get-DeployTarget -RepoName 'MindAttic.Launcher' -Config Release) -Name $Override.Exe
    $AppArgs = @($AppArgs | Where-Object { $_ })
    if ($DryRun) { Write-Host "  would run `"$exe`" $($AppArgs -join ' ')" -ForegroundColor Yellow; exit 0 }
    & $exe @AppArgs
    exit $LASTEXITCODE
}

Invoke-AppRun -Repo $PSScriptRoot -Redeploy:$Redeploy -RunDebug:$RunDebug -RunRelease:$RunRelease -DryRun:$DryRun `
    -AppArgs $AppArgs -Override $Override
