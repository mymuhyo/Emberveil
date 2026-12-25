#!/bin/bash
# draws every line of kit.txt that is still missing, three at a time
while IFS='|' read -r n w; do ls out/$n.* >/dev/null 2>&1 || printf '%s\0%s\0' "$n" "$w"; done < kit.txt | xargs -0 -n2 -P3 ./gen.sh kit
