"""Writes docs/balance/piece-measures.json, the numbers the content review page shows (tools/content-review).
   python piece_measures.py <interest dir> <characters dir> <content fingerprint> <version> [<out>]
<interest dir>   piece values of `evolve-runner interest` for hard and a5 (values-<step>-<early|late>*.json) and interest-<step>.json
<characters dir> a sweep with one cell per step, player level and character (<step>-<profile>-<character>.jsonl)
A piece's value is the average of its early and late value: % tougher enemies an ordinary build handles with one more of it.
A character's value is the share of runs won alone: an average player on Hard, a good one on Ascension 1 and 5."""
import glob, json, math, os, sys
SCALE = 0.67  # LastStand.RealScale
interest, characters, fingerprint, version = sys.argv[1:5]
out = sys.argv[5] if len(sys.argv) > 5 else os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "piece-measures.json")
def load(path):
    with open(path, encoding="utf-8") as f: return json.load(f)
pct = lambda v: 100 * (math.exp(v * SCALE) - 1)
pieces = {}
for key, step, where in (("hard", "hard", "Hard"), ("a3", "a5", "A5")):
    got = {}
    for stage in ("early", "late"):
        files = glob.glob(os.path.join(interest, f"values-{step}-{stage}*.json"))
        if len(files) != 1: sys.exit(f"expected one values file for {step} {stage}, found {files}")
        for p in load(files[0])["Pieces"]:
            if p["Builds"] >= 8: got.setdefault(p["Id"], {})[stage] = (p["Value"], p["Error"])
    for i, by in got.items():
        m = pieces.setdefault(i, {"value": {}, "note": []})
        m["value"][key] = round(pct(sum(v for v, _ in by.values()) / len(by)))
        m["note"].append(where + " " + ", ".join(f"{s} {pct(v):+.0f} ± {196 * e * SCALE:.0f}" for s, (v, e) in by.items()))
    for t in load(os.path.join(interest, f"interest-{step}.json"))["Twins"]:
        for a, b in ((t["A"], t["B"]), (t["B"], t["A"])):
            d = pieces.setdefault(a, {"value": {}, "note": []}).setdefault("duplicates", [])
            if b not in d: d.append(b)
for m in pieces.values(): m["note"] = "% tougher enemies handled with one more: " + "; ".join(m["note"]) + "."
for key, step, who in (("hard", "hard", "human-normal"), ("a1", "a1", "skilled"), ("a3", "a5", "skilled")):
    for f in glob.glob(os.path.join(characters, f"{step}-{who}-*.jsonl")):
        runs = [json.loads(l) for l in open(f, encoding="utf-8") if l.startswith("{")]
        m = pieces.setdefault("character/" + os.path.basename(f)[len(f"{step}-{who}-"):-6], {"value": {}, "note": f"% of {len(runs)} bot runs won alone: average player on Hard, good player on A1 and A5."})
        m["value"][key] = round(100 * sum(r["outcome"] == "success" for r in runs) / len(runs))
doc = {"version": version, "content": fingerprint, "report": "docs/balance/2027-01-01-interest-measures.md", "pieces": dict(sorted(pieces.items()))}
with open(out, "w", encoding="utf-8", newline="\n") as f: f.write(json.dumps(doc, ensure_ascii=False, indent=1) + "\n")
print(len(pieces), "pieces")
