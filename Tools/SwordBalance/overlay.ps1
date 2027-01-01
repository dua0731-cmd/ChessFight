param([string]$Copy)
# What Run-SwordBalance.ps1 lays over the test copy, and only there, before the bench player is built: the counter, the one
# empty scene's builder, one shader variant a pass (nothing is drawn), the numbers a file may swap, bots that use a skill as
# soon as it is ready (x.eager = 1), no effects, no sounds, and only the resources Sword Fight loads. The next check of any
# kind brings the copy back (robocopy /MIR).
$ErrorActionPreference = 'Stop'
$A="$Copy\Assets"
Copy-Item "$PSScriptRoot\SwordShare.cs" "$A\Scripts\RagdollLab\SwordShare.cs" -Force
New-Item -ItemType Directory -Force "$A\Scripts\RagdollLabEditor" | Out-Null
Copy-Item "$PSScriptRoot\SwordBenchRoot.cs" "$A\Scripts\RagdollLab\SwordBenchRoot.cs" -Force
Copy-Item "$PSScriptRoot\SwordBenchStrip.cs" "$A\Scripts\RagdollLabEditor\SwordBenchStrip.cs" -Force
Copy-Item "$PSScriptRoot\SwordBenchBuild.cs" "$A\Scripts\RagdollLabEditor\SwordBenchBuild.cs" -Force
function Edit-One($f,$a,$b){ $t=[IO.File]::ReadAllText($f); $n=([regex]::Matches($t,[regex]::Escape($a))).Count; if($n -ne 1){ throw "$f : $n x $a" }; [IO.File]::WriteAllText($f,$t.Replace($a,$b)) }
# the third skills' cooldowns from the file too (the bench only)
Edit-One "$A\Scripts\Core\SwordThird.cs" 'public static float Cooldown(PieceKind kind)' 'public static System.Func<PieceKind, float> Over; public static float Cooldown(PieceKind kind) { float o = Over != null ? Over(kind) : 0f; return o > 0f ? o : CooldownAs(kind); } static float CooldownAs(PieceKind kind)'
Edit-One "$A\Scripts\RagdollLab\SwordShare.cs" 'Cool.Clear();' 'Cool.Clear(); SwordThird.Over = k => Cool.TryGetValue(k, out float c) ? c : 0f;'
$q="$A\Scripts\RagdollLab\SwordFightSkills\SwordFightSkills.QueenTrio.cs"
Edit-One $q 'SwordThird.Push(SwordThird.MaxPush, order++)' 'SwordThird.Push(SwordShare.Num("crown", SwordThird.MaxPush), order++)'
Edit-One $q 'SwordThird.Push(SwordThird.MaxPush, i)' 'SwordThird.Push(SwordShare.Num("dark", SwordThird.MaxPush), i)'
$r="$A\Scripts\BotPlay\SwordBotRunner.cs"
Edit-One $r 'for (int i = 0; i < 300 && FindFirst' 'var bench = FindFirstObjectByType<SwordBenchRoot>(); for (int i = 0; bench == null && i < 300 && FindFirst'
Edit-One $r 'if (prefab == null) { Fail(' 'if (bench != null) prefab = bench.prefab; if (prefab == null) { Fail('
$m="$A\Scripts\RagdollLab\SwordFightMatch.cs"
Edit-One $m 'if (GetComponent<SwordFightSkillFx>() == null)' 'if (false)'
Edit-One $m 'if (GetComponent<SwordFightSkillSfx>() == null)' 'if (false)'
# how readily the bots press their skills: x.eager = 1 presses as soon as one is ready and has someone to hit (a person who uses them all), 0 as the game's bots do
$b="$A\Scripts\RagdollLab\SwordReworkBot.cs"
Edit-One $b 'thirdIn = Range(1f, 2f);' 'thirdIn = SwordShare.Num("eager", 0f) > 0f ? Range(.3f, .7f) : Range(1f, 2f);'
Edit-One $b 'skillIn = Range(1.5f, 3f);' 'skillIn = SwordShare.Num("eager", 0f) > 0f ? Range(.3f, .7f) : Range(1.5f, 3f);'
Edit-One $b 'Chance(ThirdChance)' 'Chance(SwordShare.Num("eager", 0f) > 0f ? .9f : ThirdChance)'
Edit-One $b 'Chance(SkillChance)' 'Chance(SwordShare.Num("eager", 0f) > 0f ? .9f : SkillChance)'
Edit-One $b 'CatchChance : EdgeChance)' 'CatchChance : SwordShare.Num("eager", 0f) > 0f ? .9f : EdgeChance)'
Edit-One $b 'Chance(GuardChance)' 'Chance(SwordShare.Num("eager", 0f) > 0f ? .6f : GuardChance)'
# only the resources Sword Fight loads go into the bench build
$off="$A\_Off"; New-Item -ItemType Directory -Force $off | Out-Null
Get-ChildItem "$A\Resources" -Directory | Where-Object { $_.Name -notmatch '^(SwordFight|PawnRushSkill|Vfx|SharedSkills|BotPlay|SkillGradeFx|Fonts|PieceModels|Localization|Shaders|Hit)' -and !(Test-Path "$off\$($_.Name)") } | ForEach-Object {
  Move-Item -LiteralPath $_.FullName "$off\$($_.Name)"; if(Test-Path "$($_.FullName).meta"){ Move-Item -LiteralPath "$($_.FullName).meta" "$off\$($_.Name).meta" } }
foreach($d in 'Art\PawnRushMap\Endgame\Resources','Art\PawnRushMap\Resources'){ if(Test-Path "$A\$d"){ $n=$d.Replace('\','_'); Move-Item -LiteralPath "$A\$d" "$off\$n"; Move-Item -LiteralPath "$A\$d.meta" "$off\$n.meta" } }
