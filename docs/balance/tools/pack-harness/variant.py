import json, shutil, sys, os
src = os.path.join(os.path.dirname(os.path.abspath(__file__)), os.environ.get('SRC','content'), 'game', 'content')
name = sys.argv[1]
dst = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'variants', name)
if os.path.exists(dst): shutil.rmtree(dst)
shutil.copytree(src, dst)
for edit in sys.argv[2:]:
    f, rest = edit.split(':', 1)
    path, val = rest.split('=', 1)
    p = os.path.join(dst, 'base', f)
    d = json.load(open(p, encoding='utf-8'))
    parts = path.split('.')
    t = d
    for k in parts[:-1]:
        t = t[int(k)] if k.lstrip('-').isdigit() else t[k]
    last = parts[-1]
    v = json.loads(val)
    if last == '+': t.append(v)
    elif last.lstrip('-').isdigit(): t[int(last)] = v
    elif v is None: t.pop(last, None)
    else: t[last] = v
    json.dump(d, open(p, 'w', encoding='utf-8'), indent=1)
print(dst)
