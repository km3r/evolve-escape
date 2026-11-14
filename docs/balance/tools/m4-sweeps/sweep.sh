#!/bin/bash
# usage: sweep.sh <content dir> <outdir> <seeds> <combos...>  combo = difficulty:profile[:character]
R=$(cd "$(dirname "$0")/../../../.." && pwd)/game/tools/Evolve.Runner/bin/Release/net10.0/evolve-runner.exe
C=$1; O=$2; N=$3; shift 3
mkdir -p $O
for combo in "$@"; do
  IFS=: read d p ch <<< "$combo"; ch=${ch:-baseline}
  $R economy --content $C --run run/biome-1 --seeds $N --players 1 --profile $p --character character/$ch --difficulty difficulty/$d --csv $O/$d-$p-$ch.csv > $O/$d-$p-$ch.md 2>&1 &
done
wait
