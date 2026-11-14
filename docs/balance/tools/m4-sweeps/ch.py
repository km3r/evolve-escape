import csv,sys,statistics as st
from collections import defaultdict
from an import q
for f in sys.argv[1:]:
    rows=list(csv.DictReader(open(f)))
    for P in sorted({r['players'] for r in rows}):
        rs=[r for r in rows if r['players']==P]
        runs=defaultdict(list)
        for r in rs:
            if r['player']=='1': runs[r['seed']].append(r)
        n=len(runs)
        win=sum(1 for v in runs.values() if v[-1]['run_outcome']=='Won' and v[-1]['result']=='Cleared')
        ended=st.mean(sum(1 for r in v if r['result'] in('Cleared','Failed')) for v in runs.values())
        w1=[r for r in rs if r['wave']=='1']
        w1died=sum(1 for v in runs.values() if v[0]['result']=='Lost')
        w1t=[float(v[0]['wave_s']) for v in runs.values() if v[0]['result']=='Lost']
        earn=[int(r['earned']) for r in w1]; hp=[float(r['hp_lost'])*100 for r in w1]; lvl=[int(r['level']) for r in w1]
        reach4=sum(1 for v in runs.values() if len(v)>=4)
        print(f"{f[:-4]:45s} {P}P n={n} pass={win/n:4.0%} slotsEnded={ended:4.2f} reachWarden={reach4/n:4.0%} W1 wipe={w1died/n:4.0%}{(' @'+format(q(w1t,.5),'.0f')+'s') if w1t else ''} W1 earned med={q(earn,.5):3.0f} p25={q(earn,.25):3.0f} lvl>=1={sum(1 for l in lvl if l>=1)/len(lvl):4.0%} W1 HPlost med={q(hp,.5):3.0f}%")
