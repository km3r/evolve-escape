# Research per run from economy CSVs; time model; Monte Carlo runs-to-unlock. Seed 20261114. Stdlib only.
import csv, sys, random, statistics as st, glob, os, json
from collections import defaultdict
R=dict(base=4,cl=5,fa=2,boss=8,ob={'cleared':10,'survived':4,'lost':0},floor=10,fmin=1)
if os.environ.get('R'): R.update(json.loads(os.environ['R']))
MULT={'easy':0.75,'normal':1.0,'hard':1.4}
PREP,PLAIN,CHOICE,BEAT,MENU=30,30,38,3,int(os.environ.get('MENU','60'))   # seconds (assumptions; difficulty.md timing budget)
def research(ended_rows, outcome, mult):
    cl=sum(1 for r in ended_rows if r['result']=='Cleared'); fa=sum(1 for r in ended_rows if r['result']=='Failed')
    bk=sum(1 for r in ended_rows if r['result']=='Cleared' and r['wave_id'] in ('wave/warden-unit','wave/lockdown-ai'))
    raw=R['base']+R['cl']*cl+R['fa']*fa+R['boss']*bk+R['ob'][outcome]
    e=int((raw*int(round(mult*1000))+500)//1000)
    if outcome=='lost' and cl+fa>=R['fmin'] and e<R['floor']: e=R['floor']
    return e
def runs_of(f):
    d=os.path.basename(f).split('-')[0]; m=MULT[d]
    runs=defaultdict(list)
    for r in csv.DictReader(open(f)):
        if r['player']=='1' and r['players']=='1': runs[r['seed']].append(r)
    out=[]
    for rs in runs.values():
        last=rs[-1]
        outcome='lost' if last['run_outcome']=='Lost' else ('cleared' if last['result']=='Cleared' else 'survived')
        ended=[r for r in rs if r['result'] in ('Cleared','Failed')]
        fight=sum(float(r['wave_s']) for r in rs)
        nb=len(ended) if outcome=='lost' else len(ended)-1
        brk=sum(CHOICE if i in (2,5) else PLAIN for i in range(1,nb+1))
        t=PREP+fight+BEAT*len(rs)+brk+MENU
        out.append((research(ended,outcome,m), t/60))
    return out
def mc(sampler, policy, trials=4000, rng=None):
    costs=[25,25,25,30,35,45]; res={'first':[], 'triage':[], 'all':[], 'all_min':[], 'triage_min':[]}
    for _ in range(trials):
        bank=0; left=sorted(costs); triage=False; n=0; mins=0; first=None; tr=None
        while (left or not triage) and n<200:
            n+=1; e,t=sampler(n,rng); bank+=e; mins+=t
            while True:
                if policy=='triage-first' and not triage:
                    if bank>=80: bank-=80; triage=True; tr=tr or (n,mins); first=first or n; continue
                    break
                opts=left+([] if triage else [80]); 
                if not opts: break
                c=min(opts)
                if bank<c: break
                bank-=c; first=first or n
                if c==80 and not triage: triage=True; tr=(n,mins)
                else: left.remove(c)
        res['first'].append(first); res['triage'].append(tr[0]); res['triage_min'].append(tr[1]); res['all'].append(n); res['all_min'].append(mins)
    q=lambda xs,p: sorted(xs)[int(p*(len(xs)-1))]
    return {k:(q(v,.5),q(v,.1),q(v,.9)) for k,v in res.items()}
if __name__=='__main__':
    rng=random.Random(20261114)
    files=sys.argv[1:]
    data={os.path.basename(f)[:-4].replace('-baseline',''):runs_of(f) for f in files}
    print("| Mode · bot | Research/run mean (p10–p90) | Run min mean | Research/min | Per run on mode below |")
    for k,v in data.items():
        rs=[e for e,_ in v]; ts=[t for _,t in v]
        print(f"| {k} | {st.mean(rs):.1f} ({sorted(rs)[len(rs)//10]}–{sorted(rs)[9*len(rs)//10]}) | {st.mean(ts):.1f} | {sum(rs)/sum(ts):.2f} |")
    print()
    def boot(k): return lambda n,r: r.choice(data[k])
    def spec(n,r): return (r.uniform(20,30) if n<=5 else r.uniform(45,65), 6 if n<=5 else 12.5)
    samplers={k:boot(k) for k in data}; samplers['spec-assumption']=spec
    if all(x in data for x in ('normal-novice','normal-human-normal','normal-skilled')):
        samplers['learner-normal (novice r1-3, hn r4-8, skilled r9+)']=lambda n,r: r.choice(data['normal-novice' if n<=3 else 'normal-human-normal' if n<=8 else 'normal-skilled'])
    if all(x in data for x in ('easy-novice','easy-human-normal')):
        samplers['learner-easy (novice r1-5, hn r6+)']=lambda n,r: r.choice(data['easy-novice' if n<=5 else 'easy-human-normal'])
    print("| Player | Policy | First unlock (run) | Triage (run; min) | All 265 (run; min) |")
    for name,s in samplers.items():
        for pol in ('cheapest-first','triage-first'):
            m=mc(s,pol,rng=rng)
            print(f"| {name} | {pol} | {m['first'][0]} ({m['first'][1]}–{m['first'][2]}) | {m['triage'][0]} ({m['triage'][1]}–{m['triage'][2]}); {m['triage_min'][0]:.0f} | {m['all'][0]} ({m['all'][1]}–{m['all'][2]}); {m['all_min'][0]:.0f} |")
