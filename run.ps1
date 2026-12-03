#Requires -Version 5.1
<#
.SYNOPSIS
    MindAttic.Launcher's run menu: 1) Redeploy  2) Run Debug  3) Run Release  (the MindAttic standard, MAT-T279).

.DESCRIPTION
    A thin wrapper over the shared deploy-lib.ps1 (Invoke-AppRun), the pilot for MAT-T256 (M.LNCH-T145). run.bat
    beside it (written by deploy-lib.ps1's Write-RunBat) opens the same menu on a double-click.
      1) Redeploy     builds Release (self-contained single-file win-x64) flat into <Release folder>\MindAttic.Launcher
                      (R:\Apps\MindAttic.Launcher, MAT-T550); Debug isn't deployed
      2) Run Debug    the repo's Debug build in this console; extra arguments pass through
      3) Run Release  the deployed MindAttic.Launcher.exe, started the way a double-click would start it

    The Launcher's own differences, in the override block below:
      - PostBuild writes repo.path beside each exe (the deployed exe has no repo above it to walk up to, so
        ExePath reads it to find this script, the workspace root and git), then runs the exe with
        --write-settings-manifest so MindAttic Vault shows this build's settings (LAMP step 7, M.LNCH-T102).

    A Redeploy stops only what runs from the folder it replaces, not its Run\ copies. Copies running from an old
    layout (R:\MindAttic\Apps\MindAttic.Launcher, C:\Apps\MindAttic.Launcher) are left alone.

    Callers from before the shared menu (removed with C:\Apps\MindAttic.Launcher, M.LNCH-T146):
      -WaitPid <pid>   the in-app Redeploy (MainMenuCommand): wait for that menu to exit, Redeploy, then run the
                       fresh build in this console with the pass-through arguments (e.g. --account x). It runs from
                       a per-build copy under R:\Apps\MindAttic.Launcher\Run\<build>, not straight from the deploy, so
                       this restarted menu (and the tabs it opens) survive the next Redeploy's stop-and-swap of
                       the deploy folder — the same idea as the Orchestrator's LauncherRunCopy (M.ORCH-T2285, M.LNCH-T149).
      no switches, output redirected (ExePath.EnsureFresh before opening a tab) or started by the old
                       C:\Apps\MindAttic.Launcher\run.bat: does nothing and exits 0, so neither blocks on the menu.

.EXAMPLE
    .\run.ps1                    the menu
    .\run.ps1 -Redeploy          build and deploy Release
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
    Write-Host 'run.ps1: nothing to do without -Redeploy/-RunDebug/-RunRelease (deploys go to R:\Apps\MindAttic.Launcher; run.bat in the repo opens the menu).'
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

function Get-DeployFingerprint {
    # A short hash of every file under $Dir (relative path, length, write time) - mirrors
    # MindAttic.Orchestrator's LauncherRunCopy.Fingerprint so the two agree on a build's name.
    # Run\ is excluded: in the flat layout (MAT-T550) the run copies live inside the deploy folder.
    param([Parameter(Mandatory)][string]$Dir)
    $root = (Resolve-Path -LiteralPath $Dir).ProviderPath.TrimEnd('\')
    $runPrefix = Join-Path $root 'Run\'
    $files = @([System.IO.Directory]::GetFiles($root, '*', [System.IO.SearchOption]::AllDirectories) |
        Where-Object { -not $_.StartsWith($runPrefix, [StringComparison]::OrdinalIgnoreCase) })
    [System.Array]::Sort($files, [System.StringComparer]::OrdinalIgnoreCase)
    $sb = [System.Text.StringBuilder]::new()
    foreach ($file in $files) {
        $info = Get-Item -LiteralPath $file
        $rel = $file.Substring($root.Length + 1).ToLowerInvariant()
        [void]$sb.Append($rel).Append('|').Append($info.Length).Append('|').Append($info.LastWriteTimeUtc.Ticks).Append("`n")
    }
    $sha256 = [System.Security.Cryptography.SHA256]::Create()
    try { $hash = $sha256.ComputeHash([System.Text.Encoding]::UTF8.GetBytes($sb.ToString())) }
    finally { $sha256.Dispose() }
    return (-join ($hash | ForEach-Object { $_.ToString('x2') })).Substring(0, 12)
}

function Resolve-LauncherRunCopy {
    # The exe to actually run for a deployed $Exe: a snapshot of its deploy folder under
    # <deploy folder>\Run\<build> (deploy-lib keeps Run\ across a Redeploy), named by Get-DeployFingerprint, so a Redeploy's stop-and-swap of the deploy
    # folder never touches the running copy. Reuses an existing snapshot of the same build; makes a
    # fresh one otherwise. Falls back to $Exe itself on any failure (never blocks the restart on this).
    param([Parameter(Mandatory)][string]$Exe)
    try {
        if (-not (Test-Path -LiteralPath $Exe -PathType Leaf)) { return $Exe }
        $deployDir = Split-Path -Parent $Exe
        $runRoot = Join-Path $deployDir 'Run'
        $exeName = Split-Path -Leaf $Exe
        $writeTime = (Get-Item -LiteralPath $Exe).LastWriteTimeUtc
        $fingerprint = Get-DeployFingerprint -Dir $deployDir
        $name = '{0:yyyyMMdd-HHmmss}-{1}' -f $writeTime, $fingerprint
        $targetDir = Join-Path $runRoot $name
        $targetExe = Join-Path $targetDir $exeName
        if (Test-Path -LiteralPath $targetExe -PathType Leaf) {
            [System.IO.Directory]::SetLastWriteTimeUtc($targetDir, [DateTime]::UtcNow)
            return $targetExe
        }
        New-Item -ItemType Directory -Force -Path $runRoot | Out-Null
        $staging = Join-Path $runRoot ".$name.$([Guid]::NewGuid().ToString('N'))"
        New-Item -ItemType Directory -Force -Path $staging | Out-Null
        Get-ChildItem -LiteralPath $deployDir -Force | Where-Object { $_.Name -ne 'Run' } |
            Copy-Item -Destination $staging -Recurse -Force
        if ((Get-DeployFingerprint -Dir $deployDir) -ne $fingerprint) {
            # The deploy folder changed mid-copy (a Redeploy racing us): don't run a mixed build.
            Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
            return $Exe
        }
        if (-not (Test-Path -LiteralPath $targetDir)) {
            try { Move-Item -LiteralPath $staging -Destination $targetDir -ErrorAction Stop }
            catch { if (-not (Test-Path -LiteralPath $targetExe -PathType Leaf)) { throw } }
        }
        Remove-Item -LiteralPath $staging -Recurse -Force -ErrorAction SilentlyContinue
        if (Test-Path -LiteralPath $targetExe -PathType Leaf) {
            [System.IO.Directory]::SetLastWriteTimeUtc($targetDir, [DateTime]::UtcNow)
            return $targetExe
        }
        return $Exe
    } catch {
        Write-Host "  (couldn't make a Launcher run copy; running $Exe in place: $($_.Exception.Message))" -ForegroundColor DarkYellow
        return $Exe
    }
}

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
    $runExe = Resolve-LauncherRunCopy -Exe $exe
    & $runExe @AppArgs
    exit $LASTEXITCODE
}

Invoke-AppRun -Repo $PSScriptRoot -Redeploy:$Redeploy -RunDebug:$RunDebug -RunRelease:$RunRelease -DryRun:$DryRun `
    -AppArgs $AppArgs -Override $Override
