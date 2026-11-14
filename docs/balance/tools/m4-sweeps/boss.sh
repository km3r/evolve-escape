#!/bin/bash
# usage: boss.sh <content> <outdir> <seeds> <combos...> ; runs warden + lockdown-ai scenarios
R=$(cd "$(dirname "$0")/../../../.." && pwd)/game/tools/Evolve.Runner/bin/Release/net10.0/evolve-runner.exe
C=$1; O=$2; N=$3; shift 3; mkdir -p $O
for combo in "$@"; do
  IFS=: read d p ch <<< "$combo"; ch=${ch:-baseline}
  $R economy --content $C --run run/biome-1 --seeds $N --players 1 --profile $p --character character/$ch --difficulty difficulty/$d --console "run goto 3" --console "wave win" --console "give currency 150" --console "give xp 200" --csv $O/W-$d-$p-$ch.csv > /dev/null 2>&1 &
  $R economy --content $C --run run/biome-1 --seeds $N --players 1 --profile $p --character character/$ch --difficulty difficulty/$d --console "run goto 6" --console "wave win" --console "give currency 400" --console "give xp 660" --csv $O/A-$d-$p-$ch.csv > /dev/null 2>&1 &
done
wait
