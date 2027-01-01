"""The game's content as the review page and the play-style map need it: pieces by ID, read straight from the JSON pack.

Standard library only. A *piece* is a weapon, fusion, item, serum, implant or character that needs a verdict (0.2); the
play styles are rated too, but need none. Hidden weapon parts (`"part": true`) belong to the weapon that names them.
"""
import json
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
CONTENT = REPO / "game" / "content"
STYLES = HERE / "data" / "play-styles.json"

GROUPS = {"weapon": "Weapons", "fusion": "Fusions", "item": "Items", "serum": "Serums", "implant": "Implants",
          "character": "Characters", "style": "Play styles"}
FOLDERS = {"weapon": "weapons", "item": "items", "mutation": "mutations", "character": "characters"}
STAGE_TOOLS = {"tool/serums": "a1", "tool/implants": "a1", "tool/fusion": "a3"}


def load(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


class Content:
    def __init__(self, root=CONTENT, pack="base"):
        self.root, self.pack = Path(root), Path(root) / pack
        self.files = {}                                   # every piece file by ID, hidden parts included
        for folder in FOLDERS.values():
            for p in sorted((self.pack / folder).glob("*.json")):
                d = load(p)
                self.files[d["id"]] = d
        self.recipes = {r["result"]: r for r in map(load, sorted((self.pack / "recipes").glob("*.json")))}
        self.strains = {s["tag"]: s for s in map(load, sorted((self.pack / "strains").glob("*.json")))}
        self.pieces = {i: self.kind(d) for i, d in self.files.items() if not d.get("part")}

    def kind(self, d):
        folder = d["id"].split("/")[0]
        if folder == "mutation":
            return d["kind"]
        return "fusion" if d["id"] in self.recipes else folder

    def name(self, piece):
        d = self.files[piece]
        return d["display"]

    def of(self, kind):
        return [i for i, k in self.pieces.items() if k == kind]

    def stage(self, piece):
        """The first stage of the ladder where a piece can be had: serums and implants from A1/A2, fusions from A3."""
        kind, needs = self.pieces[piece], self.files[piece].get("needsTool")
        return {"serum": "a1", "implant": "a1", "fusion": "a3"}.get(kind) or STAGE_TOOLS.get(needs, "hard")


def _full(kind, short):
    return f"{kind}/{short}"


class StyleMap:
    """play-styles.json resolved against the content: who is in which cell."""

    def __init__(self, content, path=STYLES):
        self.content, self.data = content, load(path)
        self.stages = self.data["stages"]
        self.styles = [self._style(s) for s in self.data["styles"]]
        self.homeless = [{"theme": h["theme"], "note": h["note"], "pieces": self._listed(h)} for h in self.data["homeless"]]

    def _style(self, s):
        rule = s["weapons"]
        ids = {_full("weapon", x) for x in [*rule.get("ids", []), *rule.get("extra", [])]}
        tags = set(rule.get("any", []))
        weapons = [i for i, k in self.content.pieces.items()
                   if k in ("weapon", "fusion") and (i in ids or tags & set(self.content.files[i]["tags"]))]
        missing = ids - set(weapons)
        starts = [(_full("character", c), _full("weapon", w)) for c, w in s["starts"]]
        return {**s, "starts": starts, "missing": sorted(missing), "pieces": weapons + self._listed(s)}

    def _listed(self, s):
        return [_full("item", i) for i in [*s.get("items", []), *(x for v in s.get("itemsLater", {}).values() for x in v)]] + \
               [_full("mutation", i) for i in [*s.get("serums", []), *s.get("implants", [])]]

    def cell(self, style, stage, *kinds):
        """The pieces of a style that a stage adds, in the order the data lists them."""
        c = self.content
        return [p for p in style["pieces"] if p in c.pieces and c.stage(p) == stage and (not kinds or c.pieces[p] in kinds)]

    def styles_of(self, piece):
        """A piece's styles; a character's are the ones it is a start for."""
        return [s for s in self.styles if piece in s["pieces"] or any(piece == who for who, _ in s["starts"])]

    def problems(self):
        c, out = self.content, []
        placed = {}
        for s in self.styles:
            where = f"style {s['id']}"
            for p in s["missing"] + [p for p in s["pieces"] if p not in c.pieces]:
                out.append(f"{where}: no piece {p}")
            for who, weapon in s["starts"]:
                ch = c.files.get(who)
                if not ch or weapon not in c.pieces:
                    out.append(f"{where}: no start {who} + {weapon}")
                elif weapon not in ch["startingWeapons"] + ch.get("startingChoices", []) and not (
                        ch.get("startingAny") and c.pieces[weapon] == "weapon"):
                    out.append(f"{where}: {who} can't start with {weapon}")
                placed.setdefault(who, []).append(s["id"])
            for p in s["pieces"]:
                placed.setdefault(p, []).append(s["id"])
            for st in self.stages:
                if s["verdict"][st["id"]][0] not in ("ok", "thin", "empty", "crowded"):
                    out.append(f"{where}: unknown verdict word in {st['id']}")
                if s["verdict"][st["id"]][0] != "ok" and not s["verdict"][st["id"]][1]:
                    out.append(f"{where}: {st['id']} is {s['verdict'][st['id']][0]} without a sentence")
                word = s["verdict"][st["id"]][0]
                if (not self.cell(s, st["id"])) != (word == "empty"):
                    out.append(f"{where}: {st['id']} has {len(self.cell(s, st['id']))} pieces but is called {word}")
        for h in self.homeless:
            for p in h["pieces"]:
                if p not in c.pieces:
                    out.append(f"homeless: no piece {p}")
                elif p in placed:
                    out.append(f"{p} is homeless and also in {', '.join(placed[p])}")
                placed.setdefault(p, []).append("homeless")
        out += [f"{p} is in no style and not listed as homeless" for p in c.pieces if p not in placed]
        return out
