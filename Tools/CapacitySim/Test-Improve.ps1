# The study's own check of improve.patch, kept so that its numbers can be made again: the session tests of the commit it was made on
# (Build-CapacitySim.ps1 -Improved takes it out of git) against that session with the patch - with every switch off, with the changes
# the study advised, and with the one it has put off as well (PartyWhole); then the scenes of FlowScenes.cs. Copies under
# Temp/CapacitySim: no file of the game is touched. The fixes as they are in the game now (R1197) are tested by
# Tools/Test-NetworkCore.ps1 (Tests/Network/MatchFixTests.cs), not here.
#   -Switches 'Name=value Name=value'   these switches instead of the three sets
param([string]$Switches = '', [string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor')
$ErrorActionPreference = 'Stop'
$repo = (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) -replace '\\', '/'
$mono = "$UnityEditor/Data/MonoBleedingEdge/bin/mono.exe"; $csc = "$UnityEditor/Data/MonoBleedingEdge/lib/mono/4.5/csc.exe"
& "$PSScriptRoot/Build-CapacitySim.ps1" -Improved -UnityEditor $UnityEditor | Out-Null   # leaves the patched copy in Temp/CapacitySim/session
$studied = "$repo/Temp/CapacitySim/studied"; $session = "$repo/Temp/CapacitySim/session"; $out = "$repo/Temp/CapacitySim/tests"; New-Item -ItemType Directory -Force -Path $out | Out-Null

# The tests' own Steam, with what only the switches ask of it and with the answer "too many joins" (15).
$fake = [IO.File]::ReadAllText("$studied/Tests/Network/FakeSteam.cs").Replace("`r`n", "`n")
function Add-Part([string]$from, [string]$to)
{
    if ($script:fake.Split([string[]]@($from), 'None').Length -ne 2) { throw "Tests/Network/FakeSteam.cs of the studied commit: '$($from.Substring(0, [math]::Min(70, $from.Length)))' is not there once" }
    $script:fake = $script:fake.Replace($from, $to)
}
Add-Part 'k_EResultOK, k_EResultFail }' 'k_EResultOK, k_EResultFail, k_EResultAccessDenied = 15 }'
Add-Part 'enum ELobbyComparison { k_ELobbyComparisonEqual }' 'enum ELobbyComparison { k_ELobbyComparisonEqual, k_ELobbyComparisonEqualToOrGreaterThan }'
Add-Part 'enum ELobbyDistanceFilter { k_ELobbyDistanceFilterDefault }' 'enum ELobbyDistanceFilter { k_ELobbyDistanceFilterDefault, k_ELobbyDistanceFilterFar, k_ELobbyDistanceFilterWorldwide }'
Add-Part 'public static HashSet<ulong> Denied=new HashSet<ulong>();' 'public static HashSet<ulong> Denied=new HashSet<ulong>();public static readonly HashSet<ulong> Limited=new HashSet<ulong>();public static readonly Dictionary<ulong,int> JoinCount=new Dictionary<ulong,int>();public static Action<ulong,Dictionary<string,string>> Listing;'
Add-Part 'public static void Reset() {' 'public static void Reset() {Limited.Clear();JoinCount.Clear();Listing=null;'
Add-Part 'var answer=l==null?' "FakeSteam.JoinCount[FakeSteam.User]=(FakeSteam.JoinCount.TryGetValue(FakeSteam.User,out int joins)?joins:0)+1;`n            var answer=FakeSteam.Limited.Contains(FakeSteam.User)?(EChatRoomEnterResponse)15:l==null?"
Add-Part "public static SteamAPICall_t RequestLobbyList()`n        {`n" "public static void AddRequestLobbyListNumericalFilter(string key,int value,ELobbyComparison c){}`n        public static void AddRequestLobbyListNearValueFilter(string key,int value){}`n        public static int PeopleInAnswer(CSteamID id)=>GetNumLobbyMembers(id);`n        public static int GetLobbyMemberLimit(CSteamID id){var l=FakeSteam.Get(id);return l==null?0:l.Limit;}`n        public static SteamAPICall_t RequestLobbyList()`n        {`n            FakeSteam.Listing?.Invoke(FakeSteam.User,FakeSteam.Filters);`n"
Add-Part 'public static void SetLobbyMemberData(CSteamID id,string key,string value)=>FakeSteam.Get(id).MemberData[(FakeSteam.User,key)]=value;' 'public static void SetLobbyMemberData(CSteamID id,string key,string value){var l=FakeSteam.Get(id);if(l!=null)l.MemberData[(FakeSteam.User,key)]=value;}'
[IO.File]::WriteAllText("$out/FakeSteam.cs", $fake, (New-Object Text.UTF8Encoding($false)))

$sources = @()
foreach ($d in "$studied/Assets/Scripts/Core", "$studied/Assets/Prototype/PawnRush/Scripts/Core") { $sources += Get-ChildItem -LiteralPath $d -Recurse -Filter '*.cs' | ForEach-Object FullName }
foreach ($n in 'SteamSession', 'SteamSession.Yard', 'SteamSession.Again', 'SteamSession.Leave', 'SteamSession.Rematch') { $sources += "$session/$n.cs" }
foreach ($n in 'SteamVoice', 'SteamRoute', 'ReceiveErrors') { $sources += "$studied/Assets/Scripts/Network/$n.cs" }
foreach ($n in 'FakeVoice', 'VoiceFlowTests', 'SessionFlowTests') { $sources += "$studied/Tests/Network/$n.cs" }
$sources += "$out/FakeSteam.cs", "$PSScriptRoot/Improve.cs", "$PSScriptRoot/FlowScenes.cs"
$lines = @('-nologo', '-langversion:latest', '-main:ImproveTests', '-nowarn:0649,0169,0414,0219,0067,0168', '-r:System.Web.Extensions.dll', "-out:`"$out/ImproveTests.exe`"") + ($sources | ForEach-Object { "`"$_`"" })
[IO.File]::WriteAllLines("$out/build.rsp", [string[]]$lines, (New-Object Text.UTF8Encoding($false)))
& $mono $csc "@$out/build.rsp"
if ($LASTEXITCODE -ne 0) { throw 'The tests did not compile.' }

$first = 'SoonAgain=1 StayAtStart=1 CloseOrphan=1 PartyBack=1 AnswerWait=13 Backoff=1 CreateRetry=1 Patient=1 Yard=1 SeeFull=2 SeeBack=1 SeeOurs=1 Shards=4 HoldFull=1'
$sets = if ($Switches) { @(, @('given', $Switches)) } else { @(@('switches off', ''), @('before the release', $first), @('and the one put off', "$first PartyWhole=2"), @('scenes', 'scenes')) }
Push-Location $studied   # the tests read the string table from here
try
{
    foreach ($s in $sets)
    {
        $log = "$out/$($s[0] -replace ' ', '_').txt"; $words = @($s[1] -split ' ' | Where-Object { $_ })
        & $mono "$out/ImproveTests.exe" @words | Set-Content -Encoding utf8 $log
        $bad = $LASTEXITCODE -ne 0; $passed = @(Select-String -LiteralPath $log -Pattern '^PASS ').Count
        Write-Output ("{0,-26} {1} passed{2}" -f $s[0], $passed, $(if ($bad) { ', then FAILED: ' + $log } else { '' }))
        if ($bad) { Get-Content $log -Tail 12; throw 'Session tests failed.' }
    }
}
finally { Pop-Location }
