#!/bin/bash
# Bot win rates on every ladder step for 1 to 4 players and three player levels, in one process.
#   ladder.sh <runner.exe> <content dir> <out dir> <suffix for profile names, or ''> [jobs] [seeds] [first seed] [more sweep options]
# Writes <out>/<step>-<players>p-<profile>-<policy>.jsonl (one line per run) and cells.log. Cells already there are skipped,
# so a stopped sweep goes on where it was. Read them with table.py.
# ONLY=regex limits the cells. SHOP=<policy> chooses the shopper (default sensible; the bots before 2027 used greedy-dps).
# More sweep options: --stop-at 45 ends a cell once it is clearly above or below 45% (its win rate then leans away from 45).
set -u
shop=${SHOP:-sensible} only=${ONLY:-.}
runner=$1 content=$2 out=$3 suffix=$4 jobs=${5:-12} seeds=${6:-150} first=${7:-70001}
shift $(( $# < 7 ? $# : 7 ))
cells() { # step players profile[,profile] policy
  for s in easy normal hard a1 a2 a3 a4 a5; do
    for p in 1 2 3 4; do for who in novice human-normal skilled; do echo "$s $p $who$suffix $shop name=$s-${p}p-$who-$shop"; done; done
    echo "$s 2 novice$suffix,skilled$suffix $shop name=$s-2p-mixed-$shop" # a new and a good player together
  done
  for p in 1 3; do for s in a3 a5; do echo "$s $p skilled$suffix fusion-seeking name=$s-${p}p-skilled-fusion-seeking"; done; done
}
cells | "$runner" sweep --content "$content" --cells - --out "$out" --jobs "$jobs" --seeds "$seeds" --first-seed "$first" --only "$only" "$@"
