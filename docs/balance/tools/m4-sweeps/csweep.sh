#!/bin/bash
# usage: csweep.sh <content> <outdir> <seeds> <players csv> <difficulty> <profile> <chars...>
R=$(cd "$(dirname "$0")/../../../.." && pwd)/game/tools/Evolve.Runner/bin/Release/net10.0/evolve-runner.exe
C=$1; O=$2; N=$3; P=$4; D=$5; PR=$6; shift 6; mkdir -p $O
for ch in "$@"; do
  $R economy --content $C --run run/biome-1 --seeds $N --players $P --profile $PR --character character/$ch --difficulty difficulty/$D --csv $O/$D-$PR-$ch.csv > $O/$D-$PR-$ch.md 2>&1 &
done; wait
