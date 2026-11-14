import csv, sys, statistics as st, glob, os
from collections import defaultdict
# targets (Normal 1P table): wave_id -> (target clear s, p90 max, HP band lo, hi)
T = {'wave/cellblock-survive':(45,None,15,35),'wave/cellblock-purge':(50,70,20,40),'wave/cellblock-hunt':(50,70,20,40),
     'wave/checkpoint-lockdown':(55,75,20,40),'wave/cellblock-survive-c1':(45,None,20,40),'wave/warden-unit':(70,100,30,55),
     'wave/checkpoint-hold':(55,75,25,45),'wave/freight-escape':(42,None,25,45),'wave/checkpoint-lockdown-hardened':(55,75,30,50),
     'wave/lockdown-ai':(125,180,30,55)}
def q(xs,p):
    xs=sorted(xs); 
    if not xs: return float('nan')
    k=(len(xs)-1)*p; f=int(k); c=min(f+1,len(xs)-1); return xs[f]+(xs[c]-xs[f])*(k-f)
def load(f):
    runs=defaultdict(list)
    for r in csv.DictReader(open(f)):
        if r['player']!='1': continue
        runs[r['seed']].append(r)
    return runs
def summ(f, detail=True):
    runs=load(f); n=len(runs)
    won=sum(1 for rs in runs.values() if rs[-1]['run_outcome']=='Won')
    bosskill=sum(1 for rs in runs.values() if rs[-1]['run_outcome']=='Won' and rs[-1]['result']=='Cleared')
    lost=sum(1 for rs in runs.values() if rs[-1]['run_outcome']=='Lost')
    ended=[sum(1 for r in rs if r['result'] in('Cleared','Failed')) for rs in runs.values()]
    reach=[sum(1 for rs in runs.values() if len(rs)>=k) for k in range(1,8)]
    death=defaultdict(int)
    for rs in runs.values():
        if rs[-1]['run_outcome']=='Lost': death[int(rs[-1]['wave'])]+=1
    name=f[:-4]
    print(f"{name}: n={n} pass(boss killed, not lost)={bosskill/n:.0%} won={won/n:.0%} lost={lost/n:.0%} slotsEnded mean={st.mean(ended):.2f} reach%="+'/'.join(f'{100*x//n}' for x in reach)+" deathsBySlot="+str(dict(sorted(death.items()))))
    if not detail: return
    by=defaultdict(list)
    for rs in runs.values():
        for r in rs: by[(int(r['wave']),r['wave_id'])].append(r)
    for (w,wid),rs in sorted(by.items()):
        cl=[float(r['wave_s']) for r in rs if r['result'] in ('Cleared','Failed')]
        hp=[float(r['hp_lost'])*100 for r in rs]
        t=T.get(wid,(0,0,0,0))
        fails=sum(1 for r in rs if r['result']=='Failed'); deaths=sum(1 for r in rs if r['result']=='Lost')
        sw=sum(1 for r in rs if int(r['downs'])>0)
        print(f"  S{w} {wid[5:]:28s} n={len(rs):2d} clear med={q(cl,.5):5.1f} p90={q(cl,.9):5.1f} (tgt {t[0]}) fail={fails} died={deaths} HPlost med={q(hp,.5):4.0f}% (band {t[2]}-{t[3]}) downs>0={sw}")
if __name__=="__main__":
  for f in sys.argv[1:]: summ(f, os.environ.get('D','1')=='1')
