# usage: variant.py <name> '<json: {"easy": {...}, "hard": {...}}>'   -> scratch/variants/<name> (content copy, difficulties patched)
import json, sys, shutil, os
import tempfile
HERE=os.path.dirname(os.path.abspath(__file__)); SRC=os.path.normpath(os.path.join(HERE,'..','..','..','..','game','content'))
S=os.environ.get('VARIANTS_ROOT', os.path.join(tempfile.gettempdir(),'evolve-variants'))
name, patch = sys.argv[1], json.loads(sys.argv[2])
dst=os.path.join(S,name)
if os.path.exists(dst): shutil.rmtree(dst)
shutil.copytree(SRC,dst, ignore=shutil.ignore_patterns('*.import'))
p=os.path.join(dst,'base','registries','difficulties.json'); d=json.load(open(p))
for e in d['difficulties']:
    k=e['id'].split('/')[1]
    for f,v in patch.get(k,{}).items():
        e[f]=v
        if f=='budgetMultiplier': e['xpPerKillMultiplier']=e['currencyPerKillMultiplier']=round(1/v,2)
json.dump(d,open(p,'w'),indent=2)
for f in patch.get('files',{}):  # {"relpath": {"dotted.path": value}}
    fp=os.path.join(dst,'base',f); j=json.load(open(fp))
    for path,v in patch['files'][f].items():
        t=j; parts=path.split('.')
        for x in parts[:-1]: t=t[int(x)] if x.isdigit() else t[x]
        t[int(parts[-1]) if parts[-1].isdigit() else parts[-1]]=v
    json.dump(j,open(fp,'w'),indent=2)
print(dst)
