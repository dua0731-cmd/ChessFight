param(
    [ValidateSet('photos', 'mood', 'concept', 'exact', 'assets')]
    [Parameter(Mandatory = $true)][string]$Step,
    [string]$Copy = 'C:\유니티\ChessFight_TestCopy',
    [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor',
    [string]$Codex = 'codex'
)
# R1091: the royal portrait gallery's (왕실 초상화 회랑) art steps on this PC, in JY's order (Docs/절차적맵/CLAUDE_인수인계.md
# 2-4): grey-box photos -> mood concept -> concept over the grey box -> exact concepts per zone (+ side-by-side compare)
# -> asset sheets and canvases. Each step runs the PROMPT.md already in its folder under Docs/PawnRush/ConceptArt with
# Codex CLI (`codex exec`, image tool, workspace-write) and keeps its log next to it. Run one step, look at the pictures,
# pick, then run the next: a step stops if the picture it builds on is missing. Nothing here commits or pushes.
#   ./Tools/Run-PortraitGalleryArt.ps1 -Step photos     # Run-PortraitGallery.ps1 on the copy, then pg_01..16 -> gb*.png
#   ./Tools/Run-PortraitGalleryArt.ps1 -Step mood       # PG_M1_mood.png
#   ./Tools/Run-PortraitGalleryArt.ps1 -Step concept    # PG_C1..C3 (needs PG_M1 and the photos)
#   ./Tools/Run-PortraitGalleryArt.ps1 -Step exact      # PGX_02..16 in Exact/Z1..Z3 + compare/cmp_*.png (needs PG_C1..C3)
#   ./Tools/Run-PortraitGalleryArt.ps1 -Step assets     # Z1_A*, S*, Z2_B*, Z3_C*, canvases PG_P* (needs PG_C*, PGX_*)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$art = Join-Path $root 'Docs/PawnRush/ConceptArt'
$concept = Join-Path $art 'PortraitGalleryConcept'
$exact = Join-Path $art 'PortraitGalleryExact'
$assets = Join-Path $art 'PortraitGalleryAssets'

# The grey-box photos (R1068 cameras in PortraitGalleryValidation.cs) and where each goes.
$shots = [ordered]@{
    '01' = 'overview'; '02' = 'workshop_frames'; '03' = 'frame_hole'; '04' = 'portrait_door_servant'
    '05' = 'servants_stair_eyes'; '06' = 'keepers_from_the_gallery'; '07' = 'scaffold_seesaw'; '08' = 'seesaw_from_below'
    '09' = 'store_racks'; '10' = 'frame_beam'; '11' = 'beam_from_below'; '12' = 'louvers'; '13' = 'louvers_from_above'
    '14' = 'portrait_rooms'; '15' = 'rooms_from_above'; '16' = 'exit'
}
function ZoneOf([string]$n) { $i = [int]$n; if ($i -le 6) { 'Z1' } elseif ($i -le 11) { 'Z2' } else { 'Z3' } }

function Need([string]$path) {
    if (!(Test-Path -LiteralPath $path)) { throw "Missing $path - run the step before this one (or pick a picture and save it under this name)." }
}
function Put([string]$from, [string]$to) { Need $from; Copy-Item -LiteralPath $from -Destination $to -Force }

function RunCodex([string]$dir, [string]$prompt, [string]$log) {
    Need (Join-Path $dir $prompt)
    Write-Host "Codex in $dir ($prompt) ..."
    Push-Location $dir
    try {
        Get-Content -LiteralPath $prompt -Raw -Encoding UTF8 |
            & $Codex exec -s workspace-write -c 'approval_policy="never"' - 2>&1 |
            Out-File -LiteralPath $log -Encoding UTF8
    } finally { Pop-Location }
    Write-Host "  log: $(Join-Path $dir $log)"
}

# Left the grey box, right the concept, one picture (System.Drawing; the knight stables' compare/ layout).
function SideBySide([string]$left, [string]$right, [string]$out) {
    Add-Type -AssemblyName System.Drawing
    $a = [System.Drawing.Image]::FromFile($left); $b = [System.Drawing.Image]::FromFile($right)
    try {
        $h = 768; $wa = [int]($a.Width * $h / $a.Height); $wb = [int]($b.Width * $h / $b.Height)
        $bmp = New-Object System.Drawing.Bitmap ($wa + $wb + 16), $h
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.Clear([System.Drawing.Color]::White)
        $g.InterpolationMode = 'HighQualityBicubic'
        $g.DrawImage($a, 0, 0, $wa, $h); $g.DrawImage($b, $wa + 16, 0, $wb, $h)
        $g.Dispose(); $bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    } finally { $a.Dispose(); $b.Dispose() }
}

switch ($Step) {
    'photos' {
        & (Join-Path $PSScriptRoot 'Run-PortraitGallery.ps1') -Copy $Copy -UnityEditor $UnityEditor
        $from = Join-Path $Copy 'Logs/PortraitGalleryValidation'
        foreach ($n in $shots.Keys) {
            $src = Join-Path $from "pg_${n}_$($shots[$n]).png"
            $name = "gb${n}_$($shots[$n]).png"
            if ($n -eq '01' -or $n -eq '07' -or $n -eq '14') { Put $src (Join-Path $concept $name) }
            if ($n -ne '01') { Put $src (Join-Path (Join-Path $exact (ZoneOf $n)) $name) }
        }
        Write-Host 'Photos copied. Next: -Step mood'
    }
    'mood' {
        RunCodex $concept 'PROMPT_mood.md' 'codex_log_mood.txt'
        Write-Host 'Look at PG_M1_mood.png; keep the one you like under that name. Next: -Step concept'
    }
    'concept' {
        Need (Join-Path $concept 'PG_M1_mood.png')
        foreach ($g in 'gb01_overview.png', 'gb07_scaffold_seesaw.png', 'gb14_portrait_rooms.png') { Need (Join-Path $concept $g) }
        RunCodex $concept 'PROMPT.md' 'codex_log.txt'
        Write-Host 'Look at PG_C1..C3 and keep the picks under those names. Next: -Step exact'
    }
    'exact' {
        $pick = @{ 'Z1' = 'PG_C1_overview.png'; 'Z2' = 'PG_C2_scaffold_crossing.png'; 'Z3' = 'PG_C3_portrait_rooms.png' }
        foreach ($z in 'Z1', 'Z2', 'Z3') {
            $dir = Join-Path $exact $z
            Put (Join-Path $concept 'ref1_grandstair.png') (Join-Path $dir 'ref1_grandstair.png')
            Put (Join-Path $concept 'PG_C1_overview.png') (Join-Path $dir 'ref2_PG_C1.png')
            Put (Join-Path $concept $pick[$z]) (Join-Path $dir ("ref3_" + $pick[$z].Substring(0, 5) + '.png'))
            RunCodex $dir 'PROMPT.md' 'codex_log.txt'
            $cmp = Join-Path $dir 'compare'
            New-Item -ItemType Directory -Path $cmp -Force | Out-Null
            foreach ($n in $shots.Keys) {
                if ($n -eq '01' -or (ZoneOf $n) -ne $z) { continue }
                $gb = Join-Path $dir "gb${n}_$($shots[$n]).png"; $px = Join-Path $dir "PGX_${n}_$($shots[$n]).png"
                if ((Test-Path -LiteralPath $gb) -and (Test-Path -LiteralPath $px)) { SideBySide $gb $px (Join-Path $cmp "cmp_${n}_$($shots[$n]).png") }
                else { Write-Warning "No compare for $n ($px missing?)" }
            }
        }
        Write-Host 'Fill the compare tables in PortraitGalleryExact/Z*/NOTES.md. Next: -Step assets'
    }
    'assets' {
        $style = @{ 'Z1_workshop_door_stair' = 'PG_C1_overview.png'; 'Z2_scaffold_store_beam' = 'PG_C2_scaffold_crossing.png'; 'Z3_upper_louvers_rooms' = 'PG_C3_portrait_rooms.png' }
        $place = @{ 'Z1_workshop_door_stair' = 'Z1/PGX_02_workshop_frames.png'; 'Z2_scaffold_store_beam' = 'Z2/PGX_07_scaffold_seesaw.png'; 'Z3_upper_louvers_rooms' = 'Z3/PGX_14_portrait_rooms.png' }
        foreach ($z in $style.Keys) {
            $dir = Join-Path $assets $z
            Put (Join-Path $concept $style[$z]) (Join-Path $dir 'ref1_style.png')
            $p = Join-Path $exact $place[$z]
            if (Test-Path -LiteralPath $p) { Put $p (Join-Path $dir 'ref2_exact.png') } else { Write-Warning "$p missing: the sheet runs with the style picture only" }
            RunCodex $dir 'PROMPT.md' 'codex_log.txt'
        }
        $dir = Join-Path $assets 'Canvases'
        Put (Join-Path $concept 'PG_C1_overview.png') (Join-Path $dir 'ref1_style.png')
        RunCodex $dir 'PROMPT.md' 'codex_log.txt'
        Write-Host 'Asset pictures and canvases done. 3D (local kit, --res 1024) waits for the user.'
    }
}
