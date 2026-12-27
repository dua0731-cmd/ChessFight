#!/usr/bin/env bash
# copies what is newer in out/ into the game copy and brings it in
D=$LOOK3_PROJECT/Assets/Resources/PawnRushGrandStairHall/Look3; O=$LOOK3_WORK/out; o=""
for f in $O/*; do n=$(basename $f); if [ ! -f $D/$n ] || ! cmp -s $f $D/$n; then cp $f $D/$n.new && mv -f $D/$n.new $D/$n; [ $n != Hall3.cfhall ] && o="$o;import Assets/Resources/PawnRushGrandStairHall/Look3/$n"; echo "new: $n"; fi; done
bash $LOOK3_BENCH/bench.sh do "${o#;};call ChessFight.PawnRush.Editor.HallPictureMaterials.Remake;import Assets/Resources/PawnRushGrandStairHall/Look3/Hall3.cfhall;call ChessFight.PawnRush.Editor.BenchHall.Again;wait 5" 3000 | tail -30
