# Runs Tools\Run-RoyalMenagerie.ps1 -Play once and copies the crocodile results out of the shared Unity copy.
#   -Name  folder name for this run (under -Out)
#   -Real  "" (stand-ins only) | "1" (two real RagdollPawns standing: shallow 1.0 m / deep 1.6 m) | "run" (one real pawn running)
#   -Hz    "" (the scene's 50 Hz) | "120" (the game's physics rate, RM_CRAB_HZ)
#   -Out   where the run folders go (default: %TEMP%\rm_croc)
param([string]$Name, [string]$Real = "", [string]$Hz = "", [string]$Out = "")
$ErrorActionPreference = 'Continue'
if ($Out -eq "") { $Out = Join-Path $env:TEMP "rm_croc" }
$out = Join-Path $Out $Name
New-Item -ItemType Directory -Force $out | Out-Null
if ($Real -ne "") { $env:RM_CROC_REALPAWN = $Real } else { Remove-Item Env:RM_CROC_REALPAWN -ErrorAction SilentlyContinue }
if ($Hz -ne "") { $env:RM_CRAB_HZ = $Hz } else { Remove-Item Env:RM_CRAB_HZ -ErrorAction SilentlyContinue }
$start = Get-Date
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..\..\..\..")).Path
Set-Location $repo
& powershell -NoProfile -ExecutionPolicy Bypass -File "Tools\Run-RoyalMenagerie.ps1" -Play *> "$out\run.log"
$code = $LASTEXITCODE
# the shared copy C:\<Korean "Unity">\ChessFight_TestCopy (built from char codes: Windows PowerShell 5.1 reads a BOM-less script as ANSI)
$copy = "C:\" + [string][char]0xC720 + [char]0xB2C8 + [char]0xD2F0 + "\ChessFight_TestCopy\Logs"
Copy-Item "$copy\RoyalMenagerieValidation\play.txt" $out -ErrorAction SilentlyContinue
Copy-Item "$copy\royalmenagerie_unity.log" $out -ErrorAction SilentlyContinue
Get-ChildItem "$copy\RoyalMenagerieValidation\rm_play_croc*.png" | Where-Object { $_.LastWriteTime -gt $start } | Copy-Item -Destination $out
Get-Content "$out\run.log" | Where-Object { $_ -notmatch "waiting\.\.\.$" } | Out-File "$out\play_from_log.txt" -Encoding utf8
"exit $code, started $start, ended $(Get-Date), copied from $copy" | Out-File "$out\done.txt" -Encoding utf8
