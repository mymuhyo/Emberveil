#!/bin/bash
# try.sh <folder with models> <name>...: writes each skeleton and draws it over the model, all in <folder>/weights.png
H=$(cd "$(dirname "$0")" && pwd); D=$(realpath $1); shift; U="uv run --no-project --with numpy --with pillow python"
for n in "$@"; do ( cd $D; mkdir -p w_$n; HERO=$D/$n; $U $H/rig.py $D/$n.npz $H/$n.json $D/$n.bytes | sed "s/^/$n: /" | cut -c1-460; cd w_$n; WIDE=${WIDE:-.9} HERO=$D/$n $U $H/show.py $D/$n.bytes.dbg.npz ) & done; wait
$U -c "
import sys; from PIL import Image
r=[Image.open(f'$D/w_{n}/weights.png') for n in sys.argv[1:]]; o=Image.new('RGB',(max(i.width for i in r),sum(i.height for i in r))); y=0
for i in r: o.paste(i,(0,y)); y+=i.height
o.save('$D/weights.png')" "$@"
