param([string[]]$Steps, [string]$Repo = '', [string]$Copy = '', [string]$Done = 'chain', [string]$RunsDir = '')
# Runs the royal vault's Unity checks one after the other (Tools/Run-RoyalVault.ps1) and keeps each step's results.
# A step is "dest|What|Beat|Runs|Seed|Pieces[|nocap]"; its results folder is copied to <RunsDir>\<dest> (only files this run
# wrote), the step's console output to <RunsDir>\<dest>.txt, a start/end log to <RunsDir>\<Done>_log.txt.
# Repo and Copy default to the ChessFight folders (built from char codes so this file needs no non-ASCII text); RunsDir to
# %TEMP%\RoyalVaultRuns, outside the repository.
$ErrorActionPreference = 'Continue'
$u = [string]([char]0xC720) + [char]0xB2C8 + [char]0xD2F0
if (-not $Repo) { $Repo = "C:\$u\ChessFight" }
if (-not $Copy) { $Copy = "C:\$u\ChessFight_TestCopy" }
if (-not $RunsDir) { $RunsDir = Join-Path $env:TEMP 'RoyalVaultRuns' }
$here = $RunsDir
New-Item -ItemType Directory -Force $here | Out-Null
Set-Location -LiteralPath $Repo
foreach ($step in $Steps) {
    $f = $step.Split('|')
    $dest = Join-Path $here $f[0]
    $what = $f[1]
    $out = Join-Path $here ($f[0] + '.txt')
    $lock = Join-Path $Copy 'Temp\UnityLockfile'
    for ($i = 0; $i -lt 24 -and (Test-Path -LiteralPath $lock); $i++) {
        try { [System.IO.File]::Open($lock, 'Open', 'ReadWrite', 'None').Dispose(); break } catch { Start-Sleep -Seconds 5 }
    }
    # The previous step's Unity can still be exiting after its lock file is free (robocopy then fails with 16): wait for it.
    for ($i = 0; $i -lt 40; $i++) {
        $busy = @(Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue | Where-Object { $_.CommandLine -like '*ChessFight_TestCopy*' })
        if ($busy.Count -eq 0) { break }
        Start-Sleep -Seconds 3
    }
    Start-Sleep -Seconds 5
    $started = Get-Date
    ("start " + $started.ToString('HH:mm:ss') + " " + $step) | Out-File -Append -Encoding utf8 (Join-Path $here ($Done + '_log.txt'))
    for ($try = 0; $try -lt 2; $try++) {
        if ($what -eq 'ValidateEdit') { & ./Tools/Run-RoyalVault.ps1 -What ValidateEdit *> $out; $src = Join-Path $Copy 'Logs\RoyalVaultValidation' }
        elseif ($what -eq 'Validate') { & ./Tools/Run-RoyalVault.ps1 -What Validate *> $out; $src = Join-Path $Copy 'Logs\RoyalVaultValidation' }
        else {
            # A hashtable splat: an array would hand '-NoCapture' to the first free positional parameter (-Copy).
            $extra = @{}
            if ($f.Length -gt 6 -and $f[6] -eq 'nocap') { $extra['NoCapture'] = $true }
            & ./Tools/Run-RoyalVault.ps1 -What Bots -Beat $f[2] -Runs ([int]$f[3]) -Seed ([int]$f[4]) -Pieces $f[5] @extra *> $out
            $src = Join-Path $Copy 'Logs\RoyalVaultBots'
        }
        if (-not (Select-String -LiteralPath $out -Pattern 'robocopy failed' -Quiet)) { break }
        ("retry " + (Get-Date).ToString('HH:mm:ss') + " " + $step + " (robocopy failed)") | Out-File -Append -Encoding utf8 (Join-Path $here ($Done + '_log.txt'))
        Start-Sleep -Seconds 20
    }
    ("exit " + $LASTEXITCODE) | Out-File -Append -Encoding utf8 $out
    New-Item -ItemType Directory -Force $dest | Out-Null
    Get-ChildItem -LiteralPath $src -File -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -ge $started } | Copy-Item -Destination $dest
    Copy-Item -LiteralPath (Join-Path $Copy 'Logs\royalvault_unity.log') -Destination $dest -ErrorAction SilentlyContinue
    ("end   " + (Get-Date).ToString('HH:mm:ss') + " " + $step) | Out-File -Append -Encoding utf8 (Join-Path $here ($Done + '_log.txt'))
}
"chain done" | Out-File -Encoding utf8 (Join-Path $here ($Done + '_done.txt'))
