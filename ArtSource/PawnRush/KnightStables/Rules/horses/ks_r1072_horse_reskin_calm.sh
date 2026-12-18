#!/bin/bash
# calm.sh <outdir> [tris] [voxel] [thick] [smooth]
S=/c/Users/kerri/AppData/Local/Temp/claude/s/121131448890/scratchpad/horse; B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; R=/c/Users/kerri/Documents/GitHub/ChessFight/Assets/Resources/KnightStables/Models; D=/c/Users/kerri/Documents/GitHub/ChessFight/3d_out/stables; w(){ cygpath -w "$1"; }
O=$S/$1; mkdir -p $O; cd $S
"$B" -b -P "$(w $S/rebuild2.py)" -- "$(w $R/Z1/Z1_A04_calm_horse/Z1_A04_calm_horse_rigged.fbx)" "$(w $D/Z1_A04_calm_horse/raw/Z1_A04_calm_horse_trellis.glb)" "$(w $R/Z1/Z1_A04_calm_horse/Z1_A04_calm_horse_trellis_MetallicSmoothness.png)" "$(w $O/Z1_A04_calm_horse_rigged.fbx)" "$(w $O/Z1_A04_calm_horse_rigged)" ${2:-12000} ${3:-0.008} ${4:-0.012} ${5:-3} 2>&1 | grep -E "NEW TRIS|WROTE|rror|Traceback|line [0-9]" | head
$S/look.sh $O/Z1_A04_calm_horse_rigged.fbx $O/Z1_A04_calm_horse_rigged_BaseColor.png $O calm pose | grep SCORE
cd $O && python -c "
from PIL import Image
s=Image.new('RGB',(1600,1200))
for i,f in enumerate(['calm_neck_0.png','calm_head_120.png','calm_head_60.png','calm_neck_270.png']):
    s.paste(Image.open(f),((i%2)*800,(i//2)*600))
s.save('zoom.png')"
