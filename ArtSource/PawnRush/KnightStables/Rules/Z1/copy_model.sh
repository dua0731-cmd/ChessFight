#!/usr/bin/env bash
# Copy the chosen local-3D result of a zone-1 asset into Models/Z1/<name>/ (FBX, GLB, textures, preview, report).
#   copy_model.sh <name> <pixal|trellis>      e.g. copy_model.sh Z1_A03_stall_half_door trellis
set -e
name=$1; kind=$2
here=$(cd "$(dirname "$0")" && pwd)
repo=$(cd "$here/../../../../.." && pwd)
src="$repo/3d_out/stables/$name/${name}_$kind"
dst="$here/../../Models/Z1/$name"
[ -f "$src/${name}_$kind.fbx" ] || { echo "no $src/${name}_$kind.fbx"; exit 1; }
rm -rf "$dst"; mkdir -p "$dst/textures"
cp "$src/${name}_$kind.fbx" "$dst/$name.fbx"
cp "$src/${name}_$kind.glb" "$dst/$name.glb"
cp "$src/textures/"* "$dst/textures/"
cp "$src/${name}_${kind}_preview.jpg" "$dst/${name}_preview.jpg"
cp "$src/${name}_${kind}_report.json" "$dst/${name}_report.json"
echo "$kind" > "$dst/CHOSEN.txt"
ls "$dst" "$dst/textures"
