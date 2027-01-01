#!/usr/bin/env bash
# Linux/cloud equivalent of Tools/Test-NetworkCore.ps1 and Tools/Test-NetworkCompile.ps1,
# for AI sessions and machines without Unity.
#
#   Tools/run-tests-linux.sh             Core tests + simulated Steam session tests
#   Tools/run-tests-linux.sh --compile   ...and compile every runtime assembly against
#                                        Unity reference DLLs and the pinned Steamworks.NET source
#
# The compile step uses Roslyn (the compiler Unity uses, from the .NET 8 SDK) but
# Unity 2021.3 reference DLLs (NuGet "UnityEngine.Modules"), so Unity 6 API renames
# are mapped back in a temporary copy (see unity6_to_2021). It is a strong check,
# not Unity itself. Input/ (needs the Input System package) and editor code
# (needs UnityEditor.dll) are skipped. Tests still use Mono's mcs.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
OUT="${CHESSFIGHT_TEST_OUT:-$ROOT/Temp/LinuxTests}"
STEAMWORKS_COMMIT=c21a8f0e31c56ae8707130967faf491f7dd7c0d8
UNITY_REFS_VERSION=2021.3.33
mkdir -p "$OUT"
cd "$ROOT"

ensure_mono() {
  if command -v mcs >/dev/null && command -v mono >/dev/null &&
     ls /usr/lib/mono/4.5/System.Web.Extensions.dll >/dev/null 2>&1; then return; fi
  echo "Installing Mono (mcs, runtime, System.Web.Extensions)..."
  local sudo=""; [ "$(id -u)" -ne 0 ] && sudo="sudo"
  $sudo apt-get install -y -q mono-mcs mono-runtime libmono-system-web-extensions4.0-cil >/dev/null 2>&1 ||
    { $sudo apt-get update -q >/dev/null && $sudo apt-get install -y -q mono-mcs mono-runtime libmono-system-web-extensions4.0-cil >/dev/null; }
}

run_tests() {
  mcs -nologo -langversion:experimental -out:"$OUT/NetworkCoreTests.exe" \
      Assets/Scripts/Core/*.cs Assets/Prototype/PawnRush/Scripts/Core/*.cs Tests/Network/NetworkCoreTests.cs
  mono "$OUT/NetworkCoreTests.exe"
  # 2026-12-29: SwordVariant.Trio (the user's Sword Fight skill rework) - its own program, as in Test-NetworkCore.ps1.
  mcs -nologo -langversion:experimental -out:"$OUT/SwordTrioTests.exe" \
      Assets/Scripts/Core/*.cs Assets/Prototype/PawnRush/Scripts/Core/*.cs Tests/Network/SwordTrioTests.cs
  mono "$OUT/SwordTrioTests.exe"
  mcs -nologo -langversion:experimental -nowarn:414 -r:System.Web.Extensions.dll -out:"$OUT/SessionFlowTests.exe" \
      Assets/Scripts/Core/*.cs Assets/Prototype/PawnRush/Scripts/Core/*.cs Assets/Scripts/Network/SteamSession.cs Assets/Scripts/Network/SteamSession.Yard.cs Assets/Scripts/Network/SteamSession.Again.cs Assets/Scripts/Network/SteamSession.Leave.cs Assets/Scripts/Network/SteamSession.Rematch.cs Assets/Scripts/Network/SteamSession.Answers.cs Assets/Scripts/Network/SteamSession.Rooms.cs Assets/Scripts/Network/SteamSession.Distance.cs Assets/Scripts/Network/SteamRegion.cs Assets/Scripts/Network/SteamVoice.cs Assets/Scripts/Network/SteamRoute.cs Assets/Scripts/Network/ReceiveErrors.cs Tests/Network/FakeVoice.cs Tests/Network/VoiceFlowTests.cs Tests/Network/FakeSteam.cs Tests/Network/SessionFlowTests.cs Tests/Network/MatchFixTests.cs Tests/Network/RoomListTests.cs Tests/Network/MatchReachTests.cs
  # R1197: twice at the same time - as they are, and with the matching's fixes switched off (its lines go to a file).
  # Both are waited for, whichever fails: one left running would write into the next run's file.
  mono "$OUT/SessionFlowTests.exe" -oldMatching > "$OUT/SessionFlowTests_oldMatching.txt" & local old=$! failed=0
  mono "$OUT/SessionFlowTests.exe" || failed=1
  wait "$old" || { tail -n 12 "$OUT/SessionFlowTests_oldMatching.txt"; echo "FAIL: session tests with -oldMatching"; failed=1; }
  [ "$failed" -eq 0 ] || return 1
  echo "With -oldMatching: $(grep -c '^PASS ' "$OUT/SessionFlowTests_oldMatching.txt") passed"
}

fetch_references() {
  if [ ! -d "$OUT/steamworks/.git" ]; then
    git clone -q --filter=blob:none https://github.com/rlabrecque/Steamworks.NET.git "$OUT/steamworks"
  fi
  git -C "$OUT/steamworks" checkout -q "$STEAMWORKS_COMMIT"
  if [ ! -f "$OUT/unity/lib/net45/UnityEngine.dll" ]; then
    mkdir -p "$OUT/unity"
    curl -sSL -o "$OUT/unity/refs.nupkg" \
      "https://api.nuget.org/v3-flatcontainer/unityengine.modules/$UNITY_REFS_VERSION/unityengine.modules.$UNITY_REFS_VERSION.nupkg"
    (cd "$OUT/unity" && unzip -qo refs.nupkg)
  fi
}

# The reference DLLs are Unity 2021.3, so Unity 6 renames are mapped back in a
# temporary copy. The real sources are never touched.
unity6_to_2021() {
  local dir="$1"
  grep -rlE 'linearVelocity|linearDamping|angularDamping|PhysicsMaterial' "$dir" | xargs -r sed -i \
    -e 's/\.linearVelocity/.velocity/g' -e 's/\.linearDamping/.drag/g' -e 's/\.angularDamping/.angularDrag/g' \
    -e 's/PhysicsMaterialCombine/PhysicMaterialCombine/g' -e 's/PhysicsMaterial/PhysicMaterial/g'
  # Physics.simulationMode is Unity 2022.1+; the 2021.3 equivalent is autoSimulation.
  grep -rl 'Physics.simulationMode' "$dir" | xargs -r sed -i \
    -e 's/Physics\.simulationMode = SimulationMode\.Script/Physics.autoSimulation = false/' \
    -e 's/Physics\.simulationMode = SimulationMode\.FixedUpdate/Physics.autoSimulation = true/'
  # Rigidbody.automaticCenterOfMass/automaticInertiaTensor are Unity 2022.2+ (the sword's body).
  grep -rlE 'automatic(CenterOfMass|InertiaTensor)' "$dir" | xargs -r sed -i -E \
    -e 's/[A-Za-z_.]+\.automatic(CenterOfMass|InertiaTensor) *= *(true|false);//g' \
    -e 's/!?[A-Za-z_.]+\.automatic(CenterOfMass|InertiaTensor)/true/g'
  # The chat's Unity 2022+ text field options (selectAllOnFocus/MouseUp, IgnoreEvent,
  # parseEscapeSequences) do not exist in 2021.3: dropped from the copy.
  grep -rlE 'selectAllOn(Focus|MouseUp)|IgnoreEvent|parseEscapeSequences' "$dir" | xargs -r sed -i -E \
    -e '/\.selectAllOn(Focus|MouseUp) *=/d' -e '/focusController\?\.IgnoreEvent\(/d' -e 's/, *parseEscapeSequences *= *(true|false)//'
  # Resolution.refreshRateRatio and RenderSettings.customReflectionTexture are Unity 2022.2+;
  # the 2021.3 equivalents are refreshRate and customReflection (a Cubemap, which is what is set).
  grep -rlE 'refreshRateRatio|customReflectionTexture' "$dir" | xargs -r sed -i \
    -e 's/\.refreshRateRatio\.value/.refreshRate/g' -e 's/customReflectionTexture/customReflection/g'
  # SystemInfo.supportsIndirectArgumentsBuffer (the ice pond's avalanche) is newer than 2021.3: compute support stands in for it.
  grep -rl 'supportsIndirectArgumentsBuffer' "$dir" | xargs -r sed -i \
    -e 's/SystemInfo\.supportsIndirectArgumentsBuffer/SystemInfo.supportsComputeShaders/g'
  # Painter2D (MeshGenerationContext.painter2D) is Unity 2022.1+. The menu art draws with it, so
  # the copy gets a signature-only stand-in: the calls are type-checked, nothing is drawn.
  if grep -rlq 'painter2D' "$dir"; then
    grep -rl 'painter2D' "$dir" | xargs -r sed -i -e 's/\.painter2D\b/.Painter2DStandIn()/g'
    cat > "$dir/Scripts/Game/Painter2DStandIn.cs" <<'CS'
namespace UnityEngine.UIElements
{
    public enum LineCap { Butt, Round }
    public enum LineJoin { Miter, Bevel, Round }
    public class Painter2D
    {
        public Color fillColor, strokeColor; public float lineWidth; public LineCap lineCap; public LineJoin lineJoin;
        public FillGradient fillGradient, strokeFillGradient;
        public void BeginPath() { } public void ClosePath() { } public void MoveTo(Vector2 p) { } public void LineTo(Vector2 p) { }
        public void Arc(Vector2 center, float radius, Angle start, Angle end) { } public void ArcTo(Vector2 p1, Vector2 p2, float radius) { }
        public void Fill() { } public void Fill(FillRule rule) { } public void Stroke() { }
    }
    public enum FillRule { NonZero, OddEven }
    // Unity 6 gradient fills (the Pawn Rush result screen, the glass menus). AddressMode is in the 2021.3 references.
    public struct FillGradient
    {
        public static FillGradient MakeLinearGradient(Gradient gradient, Vector2 start, Vector2 end, AddressMode mode) => default;
        public static FillGradient MakeLinearGradient(Color startColor, Color endColor, Vector2 start, Vector2 end, AddressMode mode) => default;
        public static FillGradient MakeRadialGradient(Gradient gradient, Vector2 center, float radius, Vector2 focus, AddressMode mode) => default;
    }
    public static class Painter2DStandInExtensions { public static Painter2D Painter2DStandIn(this MeshGenerationContext c) => null; }
}
CS
  fi
}

ensure_roslyn() {
  CSC=$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll 2>/dev/null | head -1 || true)
  if [ -n "$CSC" ]; then return; fi
  echo "Installing the .NET 8 SDK for the Roslyn compiler Unity uses..."
  local sudo=""; [ "$(id -u)" -ne 0 ] && sudo="sudo"
  $sudo apt-get update -q >/dev/null; $sudo apt-get install -y -q dotnet-sdk-8.0 >/dev/null
  CSC=$(ls /usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll | head -1)
}

compile_all() {
  fetch_references
  ensure_roslyn
  local build="$OUT/build" src="$OUT/src" refs sym m=/usr/lib/mono/4.5
  rm -rf "$build" "$src"; mkdir -p "$build" "$src"
  # Prototype code uses asmrefs, so fold those sources into their original logical assembly folders.
  cp -r Assets/Scripts "$src/Scripts"
  local prototype
  for prototype in Assets/Prototype/PawnRush/Scripts/*; do
    [ -d "$prototype" ] || continue
    cp -r "$prototype"/. "$src/Scripts/$(basename "$prototype")/"
  done
  unity6_to_2021 "$src"
  refs=$(ls "$OUT"/unity/lib/net45/UnityEngine*.dll | sed 's/^/-r:/' | tr '\n' ' ')
  sym="-define:UNITY_EDITOR;UNITY_EDITOR_WIN;UNITY_STANDALONE_WIN;UNITY_STANDALONE;UNITY_2017_1_OR_NEWER;UNITY_2019_3_OR_NEWER"
  local csc="dotnet $CSC -nologo -noconfig -nostdlib+ -target:library -langversion:9 -nowarn:414,649,169,8632,0618 -r:$m/mscorlib.dll -r:$m/System.dll -r:$m/System.Core.dll"
  echo "Compiling Steamworks.NET $STEAMWORKS_COMMIT..."
  $csc -unsafe $sym $refs -out:"$build/Steamworks.NET.dll" $(find "$OUT/steamworks/com.rlabrecque.steamworks.net/Runtime" -name '*.cs') >/dev/null
  $csc -out:"$build/ChessFight.Network.Core.dll" "$src"/Scripts/Core/*.cs
  $csc $sym $refs -r:"$build/Steamworks.NET.dll" -r:"$build/ChessFight.Network.Core.dll" \
       -out:"$build/ChessFight.Network.Steam.dll" "$src"/Scripts/Network/*.cs
  # Game too (SettingsWindow's quit stops play mode in the Editor): player defines.
  $csc "-define:UNITY_STANDALONE_WIN;UNITY_STANDALONE;UNITY_2017_1_OR_NEWER;UNITY_2019_3_OR_NEWER" $refs        -r:"$build/ChessFight.Network.Core.dll" -out:"$build/ChessFight.Game.dll" "$src"/Scripts/Game/*.cs
  $csc $sym $refs -r:"$build/ChessFight.Game.dll" -r:"$build/ChessFight.Network.Core.dll" -out:"$build/ChessFight.Gameplay.dll" $(find "$src/Scripts/Gameplay" -name '*.cs')
  # The VFX workbench and cues (Assets/Scripts/VFX). Player defines; its UNITY_EDITOR folder scan is compiled below.
  $csc "-define:UNITY_STANDALONE_WIN;UNITY_STANDALONE;UNITY_2017_1_OR_NEWER;UNITY_2019_3_OR_NEWER" $refs \
       -r:"$build/ChessFight.Game.dll" -r:"$build/ChessFight.Network.Core.dll" -out:"$build/ChessFight.VFX.dll" "$src"/Scripts/VFX/*.cs
  $csc $sym $refs -r:"$build/Steamworks.NET.dll" -r:"$build/ChessFight.Network.Core.dll" -r:"$build/ChessFight.Network.Steam.dll" \
       -r:"$build/ChessFight.Game.dll" -r:"$build/ChessFight.Gameplay.dll" \
       -out:"$build/ChessFight.Game.Steam.dll" "$src"/Scripts/Bootstrap/*.cs
  # Player defines: its UNITY_EDITOR blocks need UnityEditor.dll, which the reference package lacks.
  $csc "-define:UNITY_STANDALONE_WIN;UNITY_STANDALONE;UNITY_2017_1_OR_NEWER;UNITY_2019_3_OR_NEWER" $refs \
       -r:"$build/ChessFight.Game.dll" -r:"$build/ChessFight.Gameplay.dll" -r:"$build/ChessFight.Network.Core.dll" \
       -r:"$build/ChessFight.VFX.dll" -out:"$build/ChessFight.RagdollLab.dll" $(find "$src/Scripts/RagdollLab" -name '*.cs')
  # Pawn Rush course 01 (Assets/Scripts/PawnRush). Player defines here; its UNITY_EDITOR blocks and
  # its editor assembly (Assets/Scripts/PawnRushEditor) are compiled against UnityEditor.dll below.
  $csc "-define:UNITY_STANDALONE_WIN;UNITY_STANDALONE;UNITY_2017_1_OR_NEWER;UNITY_2019_3_OR_NEWER" $refs \
       -r:"$build/ChessFight.Game.dll" -r:"$build/ChessFight.Gameplay.dll" -r:"$build/ChessFight.Network.Core.dll" \
       -r:"$build/ChessFight.VFX.dll" -out:"$build/ChessFight.PawnRush.dll" $(find "$src/Scripts/PawnRush" -name '*.cs')
  $csc $sym $refs -r:"$build/Steamworks.NET.dll" -r:"$build/ChessFight.Network.Core.dll" -r:"$build/ChessFight.Network.Steam.dll" \
       -r:"$build/ChessFight.RagdollLab.dll" -r:"$build/ChessFight.Game.dll" -r:"$build/ChessFight.Gameplay.dll" -r:"$build/ChessFight.Game.Steam.dll" \
       -r:"$build/ChessFight.PawnRush.dll" -out:"$build/ChessFight.RagdollLab.Net.dll" $(find "$src/Scripts/RagdollLabSteam" -name '*.cs')
  compile_pawnrush_editor
  echo "PASS: Core, Network.Steam, Game, VFX, Gameplay, Bootstrap, RagdollLab, RagdollLabSteam and PawnRush compiled with Roslyn (Input/ and other Editor code skipped)."
}

# The Pawn Rush editor tools (and the course scripts' UNITY_EDITOR blocks) against a UnityEditor.dll
# (NuGet "Unity3D.SDK" 2021.1, the newest there is) next to the 2021.3 module DLLs. Older than the
# engine references, so it proves the calls exist, not that they behave the same in Unity 6.
compile_pawnrush_editor() {
  local build="$OUT/build" src="$OUT/src" refs m=/usr/lib/mono/4.5
  if [ ! -f "$OUT/editor/lib/UnityEditor.dll" ]; then
    mkdir -p "$OUT/editor"
    curl -sSL -o "$OUT/editor/sdk.nupkg" "https://api.nuget.org/v3-flatcontainer/unity3d.sdk/2021.1.14.1/unity3d.sdk.2021.1.14.1.nupkg"
    (cd "$OUT/editor" && unzip -qo sdk.nupkg lib/UnityEditor.dll)
  fi
  refs=$(ls "$OUT"/unity/lib/net45/UnityEngine*.dll | sed 's/^/-r:/' | tr '\n' ' ')
  local csc="dotnet $CSC -nologo -noconfig -nostdlib+ -target:library -langversion:9 -nowarn:414,649,169,8632,0618,1701,1702,1705 -r:$m/mscorlib.dll -r:$m/System.dll -r:$m/System.Core.dll"
  local sym="-define:UNITY_EDITOR;UNITY_EDITOR_WIN;UNITY_STANDALONE_WIN;UNITY_STANDALONE;UNITY_2017_1_OR_NEWER;UNITY_2019_3_OR_NEWER"
  $csc $sym $refs -r:"$OUT/editor/lib/UnityEditor.dll" -r:"$build/ChessFight.Game.dll" -r:"$build/ChessFight.Gameplay.dll" -r:"$build/ChessFight.Network.Core.dll" \
       -r:"$build/ChessFight.VFX.dll" -out:"$build/ChessFight.PawnRush.EditorBuild.dll" $(find "$src/Scripts/PawnRush" -name '*.cs')
  $csc $sym $refs -r:"$OUT/editor/lib/UnityEditor.dll" -r:"$build/ChessFight.Game.dll" -r:"$build/ChessFight.Gameplay.dll" \
       -r:"$build/ChessFight.Network.Core.dll" -r:"$build/ChessFight.PawnRush.EditorBuild.dll" -out:"$build/ChessFight.PawnRush.Editor.dll" $(find "$src/Scripts/PawnRushEditor" -name '*.cs')
  # The VFX workbench's editor-only folder scan (AssetDatabase).
  $csc $sym $refs -r:"$OUT/editor/lib/UnityEditor.dll" -r:"$build/ChessFight.Game.dll" -r:"$build/ChessFight.Network.Core.dll" \
       -out:"$build/ChessFight.VFX.EditorBuild.dll" "$src"/Scripts/VFX/*.cs
  # The VFX builders (Assets/Scripts/VFXEditor), editor only.
  $csc $sym $refs -r:"$OUT/editor/lib/UnityEditor.dll" -r:"$build/ChessFight.VFX.EditorBuild.dll" \
       -out:"$build/ChessFight.VFX.Editor.dll" "$src"/Scripts/VFXEditor/*.cs
}

# Assembly boundaries that keep gameplay work from reaching into the network layer.
check_boundaries() {
  local bad=0 hits
  # code_refs PATTERN PATHS...: matches outside // comments.
  code_refs() { local pattern="$1"; shift
    local match code
    while IFS= read -r match; do
      code="${match#*:}"; code="${code#*:}"; code="${code%%//*}"
      if [[ "$code" =~ $pattern ]]; then printf '%s\n' "$match"; fi
    done < <(grep -rnE "$pattern" "$@" --include='*.cs' --include='*.asmdef' || true)
  }
  # Only Network/ and Bootstrap/ may know about Steam (and RagdollLabSteam/, the lab's own
  # Bootstrap-style bridge, which is why it is its own assembly beside RagdollLab/).
  hits=$(code_refs 'Steamworks|ChessFight\.Network\.Steam|SteamSession|SteamMotion' \
         Assets/Scripts/Core Assets/Scripts/Game Assets/Scripts/Gameplay Assets/Scripts/Input Assets/Scripts/RagdollLab \
         Assets/Scripts/PawnRush Assets/Scripts/VFX \
         Assets/Prototype/PawnRush/Scripts/Core Assets/Prototype/PawnRush/Scripts/Game \
         Assets/Prototype/PawnRush/Scripts/Gameplay Assets/Prototype/PawnRush/Scripts/RagdollLab \
         Assets/Prototype/PawnRush/Scripts/PawnRush)
  if [ -n "$hits" ]; then echo "$hits"; echo "FAIL: Steam referenced outside Network/ and Bootstrap/"; bad=1; fi
  # The network layer and scene flow never depend on a character implementation.
  # (The lab's own folders, RagdollLab/, RagdollLabEditor/ and RagdollLabSteam/, sit in Assets/Scripts
  # since the 10-08 folder cleanup; the rule is about the network and game folders beside them.)
  hits=$(code_refs 'RagdollLab|RagdollPawn|LabGame' Assets/Scripts/Core Assets/Scripts/Network Assets/Scripts/Game \
         Assets/Scripts/Gameplay Assets/Scripts/Bootstrap Assets/Scripts/Input Assets/Scripts/Editor Assets/Scripts/VFX \
         Assets/Prototype/PawnRush/Scripts/Core Assets/Prototype/PawnRush/Scripts/Game \
         Assets/Prototype/PawnRush/Scripts/Gameplay)
  if [ -n "$hits" ]; then echo "$hits"; echo "FAIL: the network and game code depends on the ragdoll lab"; bad=1; fi
  [ $bad -eq 0 ] && echo "PASS: assembly boundaries (Steam only in Network/Bootstrap, the network and game code does not depend on the ragdoll)"
  return $bad
}

# Moving obstacles must be a pure function of ObstacleClock (DECISIONS G2). A kinematic body that
# moves itself on its own running total sits somewhere different on every PC, and online players
# get hit by an obstacle their screen shows elsewhere (the lab's spinning bar did, 2026-09-30).
# Pawn parts (RagdollPawn*.cs) are exempt: the host simulates them and snapshots carry them.
# A mover driven by player state rather than time (a seesaw tipped by weight, a pillar fired when
# someone comes close) cannot be a function of the clock. It says so with a "StateDrivenMover:"
# comment naming why; it is offline only until the host sends its state (listed, not failed). It is
# listed even when it reads ObstacleClock for something else (R287: the Royal Carriage Yard's push
# gate asks ObstacleClock.Authority who judges it, and had dropped off the list).
check_obstacle_clock() {
  local bad=0 f
  for f in $(grep -rlE 'isKinematic *= *true' --include='*.cs' Assets/Scripts/Gameplay Assets/Scripts/RagdollLab Assets/Scripts/PawnRush \
             Assets/Prototype/PawnRush/Scripts/Gameplay Assets/Prototype/PawnRush/Scripts/RagdollLab \
             Assets/Prototype/PawnRush/Scripts/PawnRush 2>/dev/null \
             | grep -vE 'LabAutoTest|Test|Editor/|/RagdollPawn[^/]*\.cs$'); do
    if grep -qE 'MovePosition|MoveRotation' "$f"; then
      if grep -q 'StateDrivenMover:' "$f"; then echo "NOTE: state-driven mover, offline only: $f"
      elif ! grep -qE 'ObstacleClock|: *Obstacle\b' "$f"; then echo "$f"; bad=1; fi; fi
  done
  if [ $bad -eq 0 ]; then echo "PASS: every moving obstacle runs on ObstacleClock"
  else echo "FAIL: the kinematic movers above do not read ObstacleClock (make them Obstacle subclasses)"; fi
  return $bad
}

# R526: an effect shader that runtime code finds by name ("ChessFight/VFX/...") must be in every player build. A build
# takes a shader in only when something in it references it, and Shader.Find cannot see one it left out: the 11-09 build
# drew none of the grand stair hall's falling-piece, chandelier and fan effects. Assets/Resources/VfxShaderKeep.asset
# references the ones nothing else does (VfxShaderKeep.Find); a shader inside a Resources folder needs no entry.
check_build_shaders() {
  local bad=0 name file guid names
  # (set -euo pipefail: a grep that finds nothing must not end the script)
  names=$(grep -roE '"ChessFight/VFX/[^"]+"' --include='*.cs' Assets/Scripts Assets/Prototype 2>/dev/null \
          | grep -v 'Editor/' | sed 's/^[^"]*"//; s/"$//' | grep -vF '...' | sort -u || true)
  while IFS= read -r name; do
    [ -z "$name" ] && continue
    file=$(grep -rlF "Shader \"$name\"" Assets --include='*.shader' 2>/dev/null | head -1 || true)
    if [ -z "$file" ]; then echo "no shader file declares \"$name\""; bad=1; continue; fi
    case "$file" in */Resources/*) continue ;; esac
    guid=$(grep -oE 'guid: [0-9a-f]{32}' "$file.meta" | head -1 | cut -d' ' -f2 || true)
    if ! grep -q "guid: $guid" Assets/Resources/VfxShaderKeep.asset 2>/dev/null; then
      echo "$name ($file) is not in Assets/Resources/VfxShaderKeep.asset"; bad=1
    fi
  done <<< "$names"
  if [ $bad -eq 0 ]; then echo "PASS: every effect shader runtime code finds by name is kept in player builds"
  else echo "FAIL: add the shaders above to Assets/Resources/VfxShaderKeep.asset (or keep them in a Resources folder)"; fi
  return $bad
}

# R683: UI Toolkit draws its blur and grayscale filters with two built-in shaders that a build takes in only through a
# PanelSettings asset, and this game makes its panel settings in code (RuntimePanels): every build threw
# "ArgumentNullException: shader" when the entrance screen's course reveal or sword pick opened (the 11-15 build test).
# Code that sets such a filter needs both in Always Included Shaders: built-in extra 20300 Hidden/UIR/GaussianBlur and
# 20301 Hidden/UIR/ColorEffect (Unity 6000.3).
check_ui_filter_shaders() {
  local bad=0 id
  if grep -rqE 'FilterFunctionType\.' --include='*.cs' Assets/Scripts Assets/Prototype 2>/dev/null; then
    for id in 20300 20301; do
      if ! grep -q "fileID: $id, guid: 0000000000000000f000000000000000" ProjectSettings/GraphicsSettings.asset; then
        echo "built-in shader $id is not in Always Included Shaders (ProjectSettings/GraphicsSettings.asset)"; bad=1
      fi
    done
  fi
  if [ $bad -eq 0 ]; then echo "PASS: the UI Toolkit filter shaders are kept in player builds"
  else echo "FAIL: add Hidden/UIR/GaussianBlur (20300) and Hidden/UIR/ColorEffect (20301) to Always Included Shaders"; fi
  return $bad
}

check_boundaries
check_obstacle_clock
check_build_shaders
check_ui_filter_shaders
if [ "${1:-}" = "--checks-only" ]; then exit 0; fi
ensure_mono
run_tests
if [ "${1:-}" = "--compile" ]; then compile_all; fi
