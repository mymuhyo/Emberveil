#!/bin/bash
# watch_all.sh <pattern> <minutes> <lowest balance>: ends when the pattern shows up, something fails, or the units run low
end=$(( $(date +%s) + $2 * 60 )); cd "$(dirname "$0")"; miss=0
while [ $(date +%s) -lt $end ]; do
  t=$(timeout 40 colab exec -s orrin -f look_all.py --timeout 30 < /dev/null 2>&1); echo "$t" | grep -q "MiB" && miss=0 || miss=$((miss+1)); [ $miss -ge 5 ] && { echo "NO ANSWER from the machine"; break; }
  # A dropped connection prints errors of its own, so only a full answer counts.
  [ $miss = 0 ] && echo "$t" | grep -qE "$1|FAILED|Error" && break
  b=$(timeout 20 colab usage < /dev/null 2>/dev/null | grep -oE 'balance: [0-9.]+' | cut -d' ' -f2); [ -n "$b" ] && awk "BEGIN{exit !($b<$3)}" && { echo "LIMIT NEAR $b"; break; }
  sleep 20
done
echo "$t" | tail -45; colab usage < /dev/null | head -2
