#!/bin/bash
# look.sh <fbx> <basecolor> <outdir> <tag> [pose]
S=/c/Users/kerri/AppData/Local/Temp/claude/s/121131448890/scratchpad/horse; B="/c/Program Files/Blender Foundation/Blender 5.2/blender.exe"; w(){ cygpath -w "$1"; }
mkdir -p "$3"
"$B" -b -P "$(w $S/inspect.py)" -- "$(w $1)" "$(w $2)" "$(w $3)" "$4" $5 2>&1 | grep -E "SCORE|MESH|rror|Traceback" | cut -c1-300
cd "$3" && python - "$4" <<'PY'
import sys,glob
from PIL import Image
tag=sys.argv[1]
def sheet(fs,name):
    if not fs: return
    ims=[Image.open(f).resize((400,300)) for f in fs]
    rows=(len(ims)+3)//4; sh=Image.new('RGB',(1600,300*rows),'white')
    for i,im in enumerate(ims): sh.paste(im,((i%4)*400,(i//4)*300))
    sh.save(name)
sheet(sorted(glob.glob(tag+'_head_*.png'))+sorted(glob.glob(tag+'_neck_*.png'))+sorted(glob.glob(tag+'_full*.png')), tag+'_sheet.png')
sheet(sorted(glob.glob(tag+'_pose_*.png')), tag+'_poses.png')
PY
