#!/bin/bash
# Bot win rates on every ladder step, for comparing two builds of the bots on the same seeds.
#   ladder.sh <runner.exe> <content dir> <out dir> <suffix for profile names, or ''> [jobs] [seeds] [first seed]
# Writes <out>/<step>-<players>p-<profile>-<policy>.jsonl (one line per run). Cells already there are skipped.
# ONLY=regex limits the cells. SHOP=<policy> chooses the shopper (default sensible; the bots before 2027 used greedy-dps).
set -u
shop=${SHOP:-sensible}
runner=$1 content=$2 out=$3 suffix=$4 jobs=${5:-10} seeds=${6:-150} first=${7:-70001}
mkdir -p "$out"
cell() { # step players profile policy
  local name="$1-$2p-$3-$4" file="$out/$1-$2p-$3-$4.jsonl"
  if [ -n "${ONLY:-}" ] && ! [[ $name =~ $ONLY ]]; then return; fi
  [ -s "$file" ] && return
  "$runner" run --content "$content" --difficulty "difficulty/$1" --players "$2" --seeds "$seeds" --first-seed "$first" \
    --profile "$3$suffix" --policy "$4" --jobs "$jobs" --jsonl "$file.part" > /dev/null 2> "$file.err" && mv "$file.part" "$file" && rm -f "$file.err"
}
for p in 1 2 3 4; do
  cell easy $p novice "$shop"
  cell normal $p human-normal "$shop"
  for s in hard a1 a2 a3 a4 a5; do cell $s $p skilled "$shop"; done
done
for p in 1 3; do for s in a3 a5; do cell $s $p skilled fusion-seeking; done; done
for s in hard a3; do cell $s 1 human-normal "$shop"; done
echo done
