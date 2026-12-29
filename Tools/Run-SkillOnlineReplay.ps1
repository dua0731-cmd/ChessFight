# R1227: Pawn Rush skills as the host sees them and then as a client does, over a simulated line (delay, jitter, loss), in the
# project copy's Unity: the moments, the sounds and the keys by the piece compared, both sides filmed. No Steam, no second PC.
# Lays Tools/SkillOnlineReplay/PawnRushOnlineReplay.cs.txt over the copy only and runs Run-SkillRealFilm.ps1.
# Results: <Out>/<shot> and <Out>/<shot>_client (pictures), "ONLINE <shot> ... SAME / DIFFERENT" in <Out>/skillrealfilm_unity.log.
param(
    [string]$Shots = 'StompHit,JumpStomp,Strongman,DiagHit,WallBuild,BackKick4,CrossRope,HolyWater4,RingShove,Insolent,RopePassant,StepsDiag',
    [string]$Over = '',
    [string]$Out = 'Logs/SkillOnlineReplay',
    [int]$Limit = 900,
    [int]$Workers = 0,
    [switch]$NoPicture
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (![IO.Path]::IsPathRooted($Out)) { $Out = Join-Path $root $Out }
$lay = Join-Path ([IO.Path]::GetTempPath()) ("skill_online_" + [Guid]::NewGuid().ToString('N'))
$fx = Join-Path $lay 'Assets/Scripts/RagdollLab/PawnRushSkills'
$editor = Join-Path $lay 'Assets/Scripts/RagdollLabEditor'
New-Item -ItemType Directory -Force -Path $fx, $editor | Out-Null
try {
    if ($Over) { Copy-Item -Path (Join-Path $Over 'Assets') -Destination $lay -Recurse -Force }
    $utf8 = New-Object System.Text.UTF8Encoding($false)
    Copy-Item (Join-Path $PSScriptRoot 'SkillOnlineReplay/PawnRushOnlineReplay.cs.txt') (Join-Path $fx 'PawnRushOnlineReplay.cs') -Force
    $batch = [IO.File]::ReadAllText((Join-Path $root 'Assets/Scripts/RagdollLabEditor/PawnRushFxSheetBatch.cs'), $utf8)
    $with = $batch.Replace('PawnRushFxSheet.Begin(folder', 'PawnRushOnlineReplay.Begin(folder')
    if ($with -eq $batch) { throw 'PawnRushFxSheetBatch.cs no longer calls PawnRushFxSheet.Begin(folder: the replay cannot take its place.' }
    [IO.File]::WriteAllText((Join-Path $editor 'PawnRushFxSheetBatch.cs'), $with, $utf8)
    & (Join-Path $PSScriptRoot 'Run-SkillRealFilm.ps1') -Shots $Shots -Over $lay -Out $Out -Limit $Limit -Workers $Workers -NoPicture:$NoPicture
    $log = Join-Path $Out 'skillrealfilm_unity.log'
    if (Test-Path $log) { Select-String -Path $log -Pattern 'ONLINE |online replay:' -Encoding UTF8 | ForEach-Object { $_.Line } }
}
finally { Remove-Item -LiteralPath $lay -Recurse -Force -ErrorAction SilentlyContinue }
