#!/bin/bash
# The tiger's clean model (R1121, 2026-12-26) from the start: bash run.sh <work folder> ; about 15 minutes, 2 GB of memory, no Unity.
# Reads:  ../rm_anim_tiger_before_1226.blend, ../rm_bake_tiger_clips_before_1226.blend, ../textures/before_1226_*, the Tripo original (hi0.py)
# Writes: <work>/out/  Tiger_anim.fbx (= RM_A_Tiger.fbx), Tiger_rig.fbx, rm_anim_tiger.blend, rm_bake_tiger_clips.blend, lod/RM_A_Tiger_LOD1.fbx, tex/RM_A_Tiger_Albedo.png + _Normal.png
W=${1:?work folder}; H=$(cd "$(dirname "$0")" && pwd -W); D=$(dirname "$H"); mkdir -p "$W/work" "$W/out/tex"; W=$(cd "$W" && pwd -W)
BL="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; PY="/c/Program Files/Blender Foundation/Blender 5.2/5.2/python/bin/python.exe"
step(){ local n=$1; shift; "$@" > "$W/log_$n.txt" 2>&1; if grep -qE "Traceback|Error:" "$W/log_$n.txt"; then echo "FAILED $n"; tail -5 "$W/log_$n.txt"; exit 1; fi; echo "$n done $(date +%T)"; }
b(){ local f=$1; shift; "$BL" -b --factory-startup --python "$H/$f.py" -- "$@"; }
step hi0 b hi0 "$W"                    # the Tripo original, scaled and turned as the rig has it
step dump b dump "$W"                  # it and the old low mesh, as arrays
step sculpt b sculpt "$W"              # the clean shape: smoothed distance fields, new toes, ruff, bib, eyes
step retopo b retopo "$W" 17300        # an even triangle skin on it
step assemble b assemble "$W"          # the mouth cut, the old teeth and tongue, the weights
step uv b uv "$W"; step pos b pos "$W"; step uvcopy b uvcopy "$W"; step lips b lips "$W"
step fields b fields "$W"; step fields2 "$PY" -B "$H/fields2.py" -- "$W"; step fields3 "$PY" -B "$H/fields3.py" -- "$W"     # the old colours read and evened
step mirror b mirror "$W"; step texels b texels "$W" 2048
step paint b paint "$W" "$W/out/tex" --normal                                                                                 # strokes.py holds the markings
step swap b swap "$W" "$D" "$W/out"    # the new skin into the baked clips' file
step fin b fin "$W" "$D" "$W/out"      # the rig file and the far half
cp "$W/work/clips_new.blend" "$W/out/rm_bake_tiger_clips.blend"; echo ALLDONE
