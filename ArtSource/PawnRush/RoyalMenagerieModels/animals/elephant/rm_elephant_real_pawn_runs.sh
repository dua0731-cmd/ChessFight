#!/bin/bash
# Play checks of the elephants' catch with the real pawn (RagdollPawn) in front of the south-east elephant, one Unity Play
# run per mode given as name:mode[:first]  (R1121, 12-22)
#   mode  centre - stands in the ring's middle | edge - steps aside in the lock (0.5 s) | run - runs across from the track on
#   first the rest beat it starts with: graze (default) | stroll | look | stand
# Runs Tools/Run-RoyalMenagerie.ps1 -Play from the repository (the shared Unity copy, see that script); for each run copies
# play.txt to $OUT/play_<name>.txt and its rm_play_ele_* pictures to $OUT/shots_<name>/, and writes $OUT/modes.status.
# The switches (RM_ELE_REALPAWN, RM_ELE_REALMODE, RM_ELE_FIRST) are the check's only: the game never reads them.
# Other env is passed on, e.g. the physics at 120 Hz:  RM_CRAB_HZ=120 bash rm_elephant_real_pawn_runs.sh k120:run
# Example:  bash ArtSource/PawnRush/RoyalMenagerieModels/animals/elephant/rm_elephant_real_pawn_runs.sh c:centre e:edge r:run
cd "$(dirname "$0")/../../../../.." || exit 1
OUT="${OUT:-${TMPDIR:-/tmp}/rm_elephant_runs}"
L="${COPY_LOGS:-/c/유니티/ChessFight_TestCopy/Logs/RoyalMenagerieValidation}"
mkdir -p "$OUT"
for spec in "$@"; do
  IFS=: read name mode first <<< "$spec"
  first=${first:-graze}
  for attempt in 1 2 3; do
    touch "$OUT/$name.start"; sleep 1
    RM_ELE_FIRST=$first RM_ELE_REALPAWN=1 RM_ELE_REALMODE=$mode powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Run-RoyalMenagerie.ps1 -Play -WaitMinutes 120 > "$OUT/run_$name.log" 2>&1
    # another worker's run may overwrite play.txt: keep it only if it is newer than this run's start and has this mode's lines
    if [ "$L/play.txt" -nt "$OUT/$name.start" ] && grep -q "the real pawn ($mode) as the coil closed" "$L/play.txt"; then
      cp "$L/play.txt" "$OUT/play_$name.txt"; mkdir -p "$OUT/shots_$name"
      find "$L" -maxdepth 1 -name "rm_play_ele_*" -newer "$OUT/$name.start" -exec cp {} "$OUT/shots_$name/" \;
      echo "$name ok $(date +%H:%M:%S)" >> "$OUT/modes.status"; break
    fi
    echo "$name attempt $attempt did not run $(date +%H:%M:%S)" >> "$OUT/modes.status"; sleep 20
  done
done
echo "all done $(date +%H:%M:%S)" >> "$OUT/modes.status"
# what to read in play_<name>.txt:
#   grep -n "real pawn (.*) as the coil closed\|elephant trunk:\|^FAIL\|P38b\|P38 " play_<name>.txt
#   grep -o "the sharpest change of speed [^\[]*\|short of the coil by up to [0-9.]* m\|[0-9.]* in the blends" play_<name>.txt
