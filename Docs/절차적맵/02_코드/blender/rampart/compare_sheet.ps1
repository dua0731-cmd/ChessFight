# Side-by-side sheets: grey box (left) and exact concept (right), one row a view.
#   pwsh -File is not used: dot-source inside PowerShell:  . C:\cf-art\blender\rampart\compare_sheet.ps1 -Concept C:\cf-art\gen\rampart\c1 -Out C:\cf-art\gen\rampart\c1
param(
    [string]$Base = 'C:\cf-art\gen\rampart\b2',
    [string]$Concept = 'C:\cf-art\gen\rampart\c1',
    [string]$Out = 'C:\cf-art\gen\rampart\c1',
    [int]$CellWidth = 1000
)
$views = @(
    @('v1_overview', '전체'),
    @('v2_glacis', '① 공성 사다리 (성 밖 풀밭에서)'),
    @('v3_outer_walk', '② 바깥 성벽 위 (함정문과 공성탑 쪽)'),
    @('v5_drill_square', '④ 큰 탑 지붕의 훈련장'),
    @('v7_inner_walk', '⑥ 왕의 깃발 (안 성벽 위에서)'),
    @('v8_keep_bridge', '본성 다리 (문루 지붕에서)')
)
$sets = @(@(0, 1, 2), @(3, 4, 5))
$k = 1
foreach ($set in $sets) {
    $imgs = @(); $labels = @()
    foreach ($i in $set) {
        $v = $views[$i]
        $c = Join-Path $Concept ($v[0] + '.png')
        if (-not (Test-Path $c)) { continue }
        $imgs += (Join-Path $Base ($v[0] + '.png')); $labels += ('회색 상자: ' + $v[1])
        $imgs += $c; $labels += ('정밀 컨셉 초안: ' + $v[1])
    }
    if ($imgs.Count -gt 0) {
        & 'C:\cf-art\tools\sheet.ps1' -Out (Join-Path $Out ("compare_$k.jpg")) -Images $imgs -Labels $labels -Cols 2 -CellWidth $CellWidth -Quality 88
    }
    $k++
}
