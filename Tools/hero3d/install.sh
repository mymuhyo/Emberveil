#!/bin/bash
# install.sh <folder with models> <name>...: glow, skeleton or grip, then into the Unity project. Names in weapons.json are weapons.
H=$(cd "$(dirname "$0")" && pwd); D=$(realpath $1); A=$H/../../Assets/_Game/Art/Heroes; shift; U="uv run --no-project --with numpy --with pillow python"
for n in "$@"; do (
  $U $H/glow.py $D/$n
  if grep -q "^ \"$n\":" $H/weapons.json; then $U $H/weapon.py $D/$n.npz $n $D/$n.bytes; else $U $H/rig.py $D/$n.npz $H/$n.json $D/$n.bytes | grep -E "unassigned|height" | tr '\n' ' '; echo $n; fi
  cp $D/$n.bytes $D/${n}_color.png $D/${n}_mask.png $D/${n}_normal.png $A/ ) & done; wait
