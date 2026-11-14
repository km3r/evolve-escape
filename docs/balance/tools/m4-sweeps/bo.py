import csv,sys,os
from an import q
for f in sys.argv[1:]:
    rows=[r for r in csv.DictReader(open(f)) if r['player']=='1' and r['wave_id'] in ('wave/warden-unit','wave/lockdown-ai')]
    if not rows: print(f,'no rows'); continue
    n=len(rows); cl=[r for r in rows if r['result']=='Cleared']; fa=[r for r in rows if r['result']=='Failed']; lo=[r for r in rows if r['result']=='Lost']
    t=[float(r['wave_s']) for r in cl]; hp=[float(r['hp_lost'])*100 for r in rows]; left=[float(r['boss_hp_left'])*100 for r in rows]
    print(f"{f[:-4]:45s} n={n} killed={len(cl)/n:.0%} withdraw={len(fa)/n:.0%} died={len(lo)/n:.0%} kill-time med={q(t,.5):5.1f} p90={q(t,.9):5.1f} HPlost med={q(hp,.5):4.0f}% bossHPleft med={q(left,.5):3.0f}%")
