"""Parse `evolve-runner run` tables (one file per profile and player count) into revive / wipe statistics (stdlib only).
usage: python revive_table.py <dir with <profile>_<n>.txt>"""
import re, sys, os, collections, statistics as st
d = sys.argv[1]
out = {}
for prof in ("novice", "human-normal", "skilled"):
    for n in (1, 2, 3, 4):
        f = os.path.join(d, f"{prof}_{n}.txt")
        if not os.path.exists(f): continue
        rows = []
        for line in open(f, encoding="utf-8"):
            if not re.match(r"\|\s*\d+\s*\|", line): continue
            c = [x.strip() for x in line.strip().strip("|").split("|")]
            if len(c) < 21: continue
            m = re.match(r"(\d+) / (\d+) / (\d+)", c[9])
            rows.append(dict(outcome=c[1], t=float(c[2]), downs=int(c[6].split()[0]), revives=int(c[8]), spent=int(m[1]), bought=int(m[2]), left=int(m[3]),
                             wipe=c[10] == "wipe", waves=float(c[16]), level=float(c[17])))
        k = len(rows)
        won = sum(r["outcome"] == "success" for r in rows)
        downs = sum(r["downs"] for r in rows); rev = sum(r["revives"] for r in rows)
        wipes = sum(r["wipe"] for r in rows)
        # wave reached by wipes
        wv = [r["waves"] for r in rows if r["wipe"]]
        out[(prof, n)] = dict(k=k, won=won, wipes=wipes, downs=downs / k, revives=rev / k, spent=sum(r["spent"] for r in rows) / k,
                              left=sum(r["left"] for r in rows) / k, bought=sum(r["bought"] for r in rows) / k, revrate=rev / downs if downs else float("nan"),
                              wipe_wave=st.median(wv) if wv else float("nan"), runs_no_down=sum(r["downs"] == 0 for r in rows),
                              empty_pool=sum(r["left"] == 0 for r in rows), t=st.median(r["t"] for r in rows), waves=st.mean(r["waves"] for r in rows),
                              level=st.mean(r["level"] for r in rows))
print("profile       N  seeds  won  wipes  downs/run  revives/run  revived%  spent/run  left@end  pool-empty-runs  medWaveAtWipe  meanWaves  meanLevel")
for (prof, n), o in out.items():
    print(f"{prof:12s} {n}  {o['k']:3d}  {o['won']:3d}  {o['wipes']:3d}   {o['downs']:6.2f}    {o['revives']:6.2f}     {o['revrate']*100:5.0f}%    {o['spent']:5.2f}     {o['left']:5.2f}     {o['empty_pool']:3d}          {o['wipe_wave']:5.1f}      {o['waves']:5.1f}   {o['level']:5.2f}")
