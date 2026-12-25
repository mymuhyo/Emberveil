#!/bin/bash
# watch.sh <pattern> <minutes>: ends when a log line matches, or the job stops, or the balance nears the limit
end=$(( $(date +%s) + $2 * 60 ))
while [ $(date +%s) -lt $end ]; do
  t=$(timeout 25 colab exec -s orrin -f look.py --timeout 20 < /dev/null 2>/dev/null)
  if echo "$t" | grep -qE "$1|SETUP-FAILED|exit [0-9]|DONE"; then break; fi
  b=$(timeout 15 colab usage < /dev/null 2>/dev/null | grep -oE 'balance: [0-9.]+' | cut -d' ' -f2); [ -n "$b" ] && awk "BEGIN{exit !($b<141)}" && { echo "LIMIT NEAR $b"; break; }
  sleep 15
done
echo "$t" | grep -vE "acquire lock|Downloading|Moving|std[=:]c" | tail -40 | cut -c1-300; colab usage < /dev/null | head -2
