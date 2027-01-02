"""What the review page shows for each piece: picture, job, numbers, likely duplicates, and the scenario that plays it."""
import json
import re
from decimal import Decimal
from pathlib import Path

from content import FOLDERS, GROUPS, HERE, REPO, Content, StyleMap, load

PICTURES = HERE / ".pictures"
MEASURES = REPO / "docs" / "balance" / "piece-measures.json"
ID = re.compile(r"(weapon|item|mutation|character)/[a-z0-9-]+|style/[a-z0-9-]+/[a-z0-9-]+")
MASK = (1 << 64) - 1
ALIKE = 0.6                                     # share of features in common from which a pair is worth a look


# ---------------------------------------------------------------- fingerprints: the same values as the game's

def fnv(data, h=14695981039346656037):
    for b in data:
        h = ((h ^ b) * 1099511628211) & MASK
    return h


class _Number(str):
    """A JSON number exactly as the file writes it."""


def _canonical(v, out, parts):
    if isinstance(v, dict):
        out.append("{")
        for k in sorted(v, key=lambda k: k.encode("utf-16-be")):           # C#'s ordinal order
            if k != "notes":
                out.append(k + ":")
                _canonical(v[k], out, parts)
        out.append("}")
    elif isinstance(v, list):
        out.append("[")
        for x in v:
            _canonical(x, out, parts)
            out.append(",")
        out.append("]")
    elif isinstance(v, _Number):
        out.append(v)
    elif isinstance(v, str):
        out.append(f'"{len(v.encode("utf-8"))}"{v}')
        if v.startswith("weapon/"):
            parts.add(v)
    else:
        out.append({True: "t", False: "f", None: "n"}[v])


def piece_fingerprint(root, piece, pack="base"):
    """Evolve.Core's PieceFingerprint: a piece's JSON without its notes, plus the hidden weapon parts it names."""
    def read(i):
        kind, _, name = i.partition("/")
        p = Path(root) / pack / FOLDERS.get(kind, "-") / f"{name}.json"
        if "/" in name or not p.is_file():
            return None
        return json.loads(p.read_text(encoding="utf-8-sig"), parse_float=_Number, parse_int=_Number)
    d = read(piece)
    if d is None:
        return None
    out, parts = [], set()
    _canonical(d, out, parts)
    for part in sorted(parts - {piece}):
        p = read(part)
        if p and p.get("part") is True:
            _canonical(p, out, set())
    return f"{fnv(''.join(out).encode('utf-8')):016X}"


def content_fingerprint(root):
    """Evolve.Core's ContentLoader.Fingerprint: every JSON file of the packs, with its path."""
    h = fnv(b"")
    for pack in load(Path(root) / "manifest.json")["packs"]:
        files = {p.relative_to(root).as_posix(): p for p in (Path(root) / pack).rglob("*.json")}
        for rel in sorted(files):
            h = fnv(files[rel].read_bytes().replace(b"\r", b""), fnv(rel.encode("utf-8"), h))
    return f"{h:016X}"


# ---------------------------------------------------------------- numbers

PARAMS = {"targets": "Targets at once", "arcs": "Targets at once", "chargedPierce": "Goes through, by hand", "pierce": "Goes through",
          "burstRadius": "Blast radius", "gatherRadius": "Pull radius", "pull": "Pulls by", "knockback": "Pushes by",
          "saws": "Saws", "cloudSeconds": "Cloud lasts, s", "seconds": "Trail lasts, s", "poolSeconds": "Pool lasts, s", "count": "Needles per shot"}
RARITY = {1: "Common", 2: "Uncommon", 3: "Rare"}


def _num(v):
    return f"{Decimal(str(round(v, 3))).normalize():f}"


def _words(tag):
    return tag.split(":")[-1].replace("-", " ")


class Pieces:
    def __init__(self, root=None, pictures=PICTURES, measures=MEASURES, styles=None):
        self.content = Content(*([root] if root else []))
        self.map = StyleMap(self.content, *([styles] if styles else []))
        self.pictures, self.measures_path = Path(pictures), Path(measures)
        self.jobs = load(HERE / "data" / "jobs.json")
        self.pack = self.content.pack
        self.stats = {s["id"]: s for s in load(self.pack / "registries" / "stats.json")["stats"]}
        self.roles = {r["id"]: r["display"] for r in load(self.pack / "registries" / "roles.json")["roles"]}
        self.fingerprint = content_fingerprint(self.content.root)
        self.prints = {p: piece_fingerprint(self.content.root, p) for p in self.content.pieces}
        self.play = self._scenarios()
        self.alike = self._alike()

    # ---- pictures

    def picture_file(self, piece):
        """The file a piece's picture comes from: a render of its model, else its glyph, else None."""
        kind, d = self.content.pieces.get(piece), self.content.files.get(piece)
        if d is None:
            return None
        png = self.pictures / f"{self.model_name(piece)}.png"
        glyph = self.pack / "presentation" / "glyphs" / f"{d.get('glyph') or {'implant': 'implant', 'serum': 'serum', 'item': 'item'}.get(kind, 'gear')}.svg"
        return png if png.is_file() else glyph if glyph.is_file() else None

    def model_name(self, piece):
        d = self.content.files[piece]
        if self.content.pieces[piece] == "implant":                        # one kit piece per strain and slot
            return f"implant-{d['strain'].split(':')[1]}-{d['slot'].split(':')[1]}"
        return piece.replace("/", "-")

    def models(self):
        """{picture name: model resource} for everything that has a model."""
        out = {}
        for piece, kind in self.content.pieces.items():
            name = self.model_name(piece)
            folder = {"weapon": "weapons", "fusion": "weapons", "character": "characters", "implant": "implants"}.get(kind)
            if folder:
                f = self.pack / "presentation" / folder / f"{name.split('-', 1)[1]}.json"
                model = load(f).get("model") if f.is_file() else None
                if model:
                    out[name] = model
        return out

    # ---- where to play it

    def _scenarios(self):
        f = self.pack / "presentation" / "playtest-review.json"
        if not f.is_file():
            return {}
        doc = load(f)
        groups = {g["id"]: g["title"] for g in doc["groups"]}
        out = {}
        for s in doc["scenarios"]:
            for i, st in enumerate(s["stations"]):
                for p in [*st.get("give", []), *st.get("rate", [])]:
                    out.setdefault(p, {"id": s["id"], "title": s["title"], "group": groups[s["group"]], "minutes": s["minutes"], "wave": i + 1})
        return out

    # ---- likely duplicates

    def _features(self, piece):
        """What a piece does, as a set of plain words; two pieces that share most of them do much the same."""
        c, d, kind = self.content, self.content.files[piece], self.content.pieces[piece]
        out = set()
        if kind in ("weapon", "fusion"):
            out |= {_words(t) for t in d["tags"] if t.split(":")[0] in ("mode", "family", "delivery", "element", "effect")}
            reach = d["stats"]["range"]
            out.add("at arm's length" if reach < 4 else "at medium range" if reach < 10 else "at long range")
            out.add((d.get("delivery") or {"use": "delivery/plain shots"})["use"].split("/")[1].replace("-", " ").replace("strike", "hits up close"))
            return out
        if kind == "character":
            out.add(self.roles[d["role"]].lower() + " role")
            out |= {"leans " + _words(s) for s in d.get("strainLean", [])}
            out |= {c.name(w) for w in d["startingWeapons"] + d.get("startingChoices", [])}
        aura = d.get("aura")
        mods = [(m, m["stat"], m.get("filter"), m.get("when")) for m in d.get("modifiers", []) + d.get("countModifiers", [])]
        if aura:
            mods.append((aura, aura["stat"], None, None))
            out.add("for allies near you")
        for m, stat, flt, when in mods:
            if m.get("value", m.get("valuePer", 1)) < 0:
                continue                                                   # a drawback is not its job
            out.add(self.stats[stat]["display"].lower())
            out |= {"for " + _words(t) for t in [*(flt or {}).get("all", []), *(flt or {}).get("any", [])]}
            out |= {re.sub(r"([A-Z])", r" \1", k).lower() for k in (when or {})}
            if "count" in m:
                out.add("per " + _words(m["count"].split("/")[1]))
        if "fill" in d:
            out |= {"gives an element", _words(d["fill"]["element"])}
        for e in d.get("effects", []):
            out.add(_words(e["on"]))
            for k, v in e.get("if", {}).items():
                out.add(v.split("/")[1] if isinstance(v, str) and "/" in v else re.sub(r"([A-Z])", r" \1", k).lower())
            for do in e["do"]:
                out.add(do["verb"].split("/")[1].replace("-", " "))
                if "stat" in do:
                    out.add(self.stats[do["stat"]]["display"].lower())
                if "status" in do:
                    out.add(do["status"].split("/")[1])
        return out

    def _alike(self):
        pool = {"weapon": "w", "fusion": "f", "character": "c", "item": "m", "serum": "m", "implant": "m"}
        feats = {p: self._features(p) for p in self.content.pieces}
        out = {p: [] for p in feats}
        ids = list(feats)
        for i, a in enumerate(ids):
            for b in ids[i + 1:]:
                if pool[self.content.pieces[a]] != pool[self.content.pieces[b]] or not feats[a] or not feats[b]:
                    continue
                share = len(feats[a] & feats[b]) / len(feats[a] | feats[b])
                if share >= ALIKE:
                    for x, y in ((a, b), (b, a)):
                        out[x].append({"id": y, "share": round(share, 2), "same": sorted(feats[a] & feats[b]), "differs": sorted(feats[y] - feats[x])})
        return {p: sorted(v, key=lambda d: -d["share"])[:3] for p, v in out.items()}

    # ---- the page's data

    def _modifier(self, m):
        s, v = self.stats[m["stat"]], m["value"]
        percent = m["op"] != "flat" or s["format"] == "percent"
        return f"{'+' if v > 0 else ''}{_num(v * 100) + '%' if percent else _num(v)} {s['display'].lower()}" + (
            " (" + ", ".join(_words(t) for t in m["filter"].get("all", [])) + ")" if m.get("filter") else "")

    def numbers(self, piece):
        c, d, kind = self.content, self.content.files[piece], self.content.pieces[piece]
        out = []
        if kind in ("weapon", "fusion"):
            s, params = d["stats"], (d.get("delivery") or {}).get("params", {})
            out += [["Damage", _num(s["damage"])], ["Attacks per second", _num(s["attacksPerSecond"])], ["Range", _num(s["range"])]]
            out += [[label, _num(params[k])] for k, label in PARAMS.items() if params.get(k)]
            if kind == "weapon":
                out += [["Price", str(d["price"])], ["Fuses with", ", ".join(c.name(w) for w in d.get("fusesWith", []))]]
            else:
                out.append(["Made from", " + ".join(c.name(w) for w in c.recipes[piece]["parents"])])
        elif kind == "item":
            limit = "One per player" if d.get("unique") else f"At most {d['maxHeld']}" if d.get("maxHeld") else "No limit"
            out += [["Price", str(d["price"]) if d["price"] else "0: never in the shop"], ["Rarity", RARITY.get(d.get("rarity"), "?")], ["Copies", limit]]
        elif kind in ("serum", "implant"):
            out.append(["Strain", c.strains[d["strain"]]["display"]])
            if kind == "implant":
                out.append(["Slot", _words(d["slot"]).capitalize()])
            if "exclusive" in d:
                out.append(["Only for", c.name(d["exclusive"])])
        else:
            weapons = d["startingWeapons"] + d.get("startingChoices", [])
            out += [["Role", self.roles[d["role"]]], ["Starts with", " or ".join(map(c.name, weapons)) + (", or any weapon" if d.get("startingAny") else "")]]
            mods = [self._modifier(m) for m in d.get("modifiers", [])]
            if mods:
                out.append(["Changes", "; ".join(mods)])
        stage = next(s for s in self.map.stages if s["id"] == c.stage(piece))
        if stage["id"] != "hard":
            out.append(["From", "Ascension 1" if kind == "serum" else "Ascension 2" if stage["id"] == "a1" else "Ascension 3"])
        return out

    def piece(self, piece):
        c, d, kind = self.content, self.content.files[piece], self.content.pieces[piece]
        text = d.get("description", "")
        job = self.jobs.get(piece) or (d["rule"] if kind == "character" else text)
        pic = self.picture_file(piece)
        home = [s["name"] for s in self.map.styles_of(piece)] or [h["theme"] + " (no single style)" for h in self.map.homeless if piece in h["pieces"]]
        return {"id": piece, "name": c.name(piece), "job": job, "text": text if text != job else "", "numbers": self.numbers(piece),
                "styles": home, "picture": f"/img/{piece}?v={int(pic.stat().st_mtime)}" if pic else None,
                "glyph": bool(pic and pic.suffix == ".svg"), "alike": [{**a, "name": c.name(a["id"])} for a in self.alike[piece]],
                "play": self.play.get(piece), "print": self.prints[piece], "verdict": True}

    def style_cells(self):
        c, out = self.content, []
        for s in self.map.styles:
            for st in self.map.stages:
                i = f"style/{s['id']}/{st['id']}"
                word, why = s["verdict"][st["id"]]
                numbers = []
                if st["id"] == "hard":
                    numbers.append(["Starts", "; ".join(f"{c.name(a)} + {c.name(b)}" for a, b in s["starts"])])
                for kinds, label in ((("weapon", "fusion"), "Weapons" if st["id"] == "hard" else "Fusions"), (("item", "serum", "implant"), "Key pieces")):
                    got = self.map.cell(s, st["id"], *kinds)
                    if got:
                        numbers.append([label, ", ".join(map(c.name, got))])
                if word != "ok":
                    numbers.append([word.capitalize(), why])
                out.append({"id": i, "name": f"{s['name']}: {st['name']}", "job": s["payoff"][st["id"]], "text": "", "numbers": numbers, "styles": [],
                            "picture": None, "glyph": False, "alike": [], "play": self.play.get(i), "print": None, "verdict": False})
        return out

    def caution(self, piece):
        """What the bots that took the measurements can't see in this piece (limits of Issue 5's report)."""
        out = []
        if "family:melee" in self.content.files[piece].get("tags", []):
            out.append("Bots don't play melee up close, so this undersells it. Don't cut it on this number alone.")
        if {"healer", "support"} & {s["id"] for s in self.map.styles_of(piece)}:
            out.append("Measured alone: what it does for teammates isn't counted.")
        return " ".join(out)

    def measures(self):
        """Issue 5's numbers (docs/balance/piece-measures.json), once there are any. See README.md for the format."""
        return load(self.measures_path) if self.measures_path.is_file() else None

    def groups(self):
        out = []
        for kind, title in GROUPS.items():
            pieces = self.style_cells() if kind == "style" else [self.piece(p) for p in sorted(self.content.of(kind), key=self.content.name)]
            out.append({"id": kind, "name": title, "pieces": pieces})
        return out

    def ids(self):
        return {*self.content.pieces, *(f"style/{s['id']}/{st['id']}" for s in self.map.styles for st in self.map.stages)}
