"""Rounds, verdicts and reply files for the art review app (standard library only).

Rounds are discovered from art-src/review/gen/*/manifest.json (written by `assetgen review sheet`) and only read.
Verdicts go to <feedback>/verdicts.json (latest) and <feedback>/log.jsonl (every change, append-only); finishing a
round writes <feedback>/reply-<round folder>.txt for `assetgen review record <round> --reply-file`.
"""
import json
import os
import re
import threading
import time
from datetime import datetime
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
GEN = REPO / "art-src" / "review" / "gen"
FEEDBACK = REPO / "art-src" / "review" / "feedback"
LARGE = HERE / ".large"
REVIEW_LOG = REPO / "tools" / "assetgen" / "data" / "review-log.json"

VERDICTS = ("accept", "revise", "reject")
MAX_NOTE = 2000
SAFE_PNG = re.compile(r"[A-Za-z0-9_][A-Za-z0-9_.-]*\.png")
SHEET_LABELS = {"colour": "Colour", "grey": "Grey", "silhouette": "Silhouette", "squint": "Squint"}
LOOKALIKE = re.compile(r"([\w-]+) IoU (\d\.\d+)(?: \(max (\d\.\d+)\))?")


class Refused(ValueError):
    """A request the store won't carry out; `code` is the HTTP status."""

    def __init__(self, message, code=400):
        super().__init__(message)
        self.code = code


def load_json(path):
    with open(path, encoding="utf-8") as f:
        return json.load(f)


def write_atomic(path, text):
    path.parent.mkdir(parents=True, exist_ok=True)
    tmp = path.with_name(path.name + ".tmp")
    with open(tmp, "w", encoding="utf-8", newline="") as f:
        f.write(text)
        f.flush()
        os.fsync(f.fileno())
    for attempt in range(6):              # Windows refuses the swap while another process has the file open
        try:
            os.replace(tmp, path)
            return
        except PermissionError:
            if attempt == 5:
                raise
            time.sleep(0.05 * (attempt + 1))


def now():
    return datetime.now().astimezone().isoformat(timespec="seconds")


# ---------------------------------------------------------------- the reply text

def one_line(note):
    """A note as the reply parser needs it: one line (it splits on newlines and ';'), nothing it would strip."""
    lines = ["".join(c if c.isprintable() else " " for c in ln).strip() for ln in note.splitlines()]
    text = " / ".join(ln for ln in lines if ln).replace(";", ",")
    return "note: " + text if re.match(r"[,:.\-–—]", text) else text


def _clause(item_id, verdict, note):
    note = one_line(note)
    return f"{item_id}: {verdict}" + (f" - {note}" if note else "")


def shared_verdict(waiver, entries):
    """The verdict for a waiver row, from the verdicts on the assets it covers. Unanimous: that verdict. Anything else
    stays pending (revise), so nobody's acceptance is stretched over an asset they didn't accept."""
    got = {a: entries.get(a, {}).get("verdict") for a in waiver["matches"]}
    if not any(got.values()):
        return None
    notes = {a: one_line(entries.get(a, {}).get("note", "")) for a in waiver["matches"]}
    if len(set(got.values())) == 1:
        verdict = next(iter(got.values()))
        if len(got) == 1:
            return verdict, next(iter(notes.values()))
        return verdict, " / ".join(f"{a}: {n}" for a, n in notes.items() if n)
    parts = []
    for v in (*VERDICTS, None):
        names = [a + (f" ({notes[a]})" if notes[a] and v != "accept" else "") for a, x in got.items() if x == v]
        if names:
            parts.append(f"{v or 'no verdict'} on " + (f"{len(names)} assets" if v == "accept" else ", ".join(names)))
    return "revise", "mixed verdicts on the assets sharing this waiver, so it stays pending: " + " / ".join(parts)


def reply_text(rnd, entries, finished):
    """What `assetgen review record --reply-file` reads. Every waiver row gets its own line after the assets, because an
    asset's name also selects the waivers it shares and the last line wins."""
    assets, waivers = [], []
    for a in rnd["assets"]:
        e = entries.get(a["id"], {})
        if e.get("verdict") and a["listed"]:
            assets.append(_clause(a["id"], e["verdict"], e.get("note", "")))
    missing = [a["id"] for a in rnd["assets"] if a["listed"] and not entries.get(a["id"], {}).get("verdict")]
    for w in rnd["waivers"]:
        got = shared_verdict(w, entries)
        if got:
            waivers.append(_clause(w["id"], *got))
        else:
            missing.append(w["id"])
    head = [f"# Art review {rnd['round']}: verdicts the user gave in tools/art-review, finished {finished}"]
    if missing:
        head.append("# No verdict, so record with --partial: " + ", ".join(missing))
    for a in rnd["assets"]:
        e = entries.get(a["id"], {})
        if e.get("note") and not e.get("verdict"):
            head.append(f"# Note without a verdict on {a['id']}: {one_line(e['note'])}")
    return "\n".join(head + assets + waivers) + "\n", missing


# ---------------------------------------------------------------- the store

class Store:
    def __init__(self, gen=GEN, feedback=FEEDBACK, large=LARGE, data=HERE / "data", review_log=REVIEW_LOG):
        self.gen, self.feedback, self.large = Path(gen), Path(feedback), Path(large)
        self.data, self.review_log = Path(data), Path(review_log)
        self.path, self.log_path = self.feedback / "verdicts.json", self.feedback / "log.jsonl"
        self.lock = threading.Lock()

    # ---- rounds (read only)

    def rounds(self):
        """{folder name: round}, oldest first. Read on every call, so a new `review sheet` shows up without a restart."""
        suggestions = load_json(self.data / "suggestions.json")
        lints = load_json(self.data / "lints.json")
        manifests = {}
        for p in sorted(self.gen.glob("*/manifest.json")):
            manifests[p.parent.name] = load_json(p)
        art = {}                                                     # asset stem -> picture, for lookalikes in other rounds
        pictures = {}
        for folder, m in manifests.items():
            index = self.large / folder / "index.json"
            big = load_json(index) if index.exists() else {}
            pictures[folder] = {}
            for stem in self._stems(m):
                pic = self._picture(folder, stem, big.get(stem))
                if pic:
                    pictures[folder][stem] = pic
                    art.setdefault(stem, pic)
        recorded = {(r.get("date"), r.get("round")) for r in load_json(self.review_log)["rounds"]} \
            if self.review_log.exists() else set()
        out = {}
        for folder, m in manifests.items():
            r = self._round(folder, m, suggestions, lints, pictures[folder], {**art, **pictures[folder]})
            r["recorded"] = (m.get("date"), m["round"]) in recorded
            out[folder] = r
        return out

    @staticmethod
    def _stems(m):
        stems = []
        for i in m["items"]:
            stems += [i["asset"]] if i["kind"] == "asset" else i.get("matches", [])
        return list(dict.fromkeys(stems))

    def _url(self, kind, folder, name):
        base = self.large / folder if kind == "large" else self.gen / folder / ("tiles" if kind == "tile" else "")
        if not SAFE_PNG.fullmatch(name) or not (base / name).is_file():
            return None
        return f"/img/{folder}/{kind}/{name}?v={int((base / name).stat().st_mtime)}"

    def _picture(self, folder, stem, big):
        tile = self._url("tile", folder, f"{stem}.png")
        large = self._url("large", folder, f"{stem}.png") if big else None
        if not tile and not large:
            return None
        pic = {"tile": tile, "large": large}
        if large:
            pic.update({"w": big["w"], "h": big["h"], "units": round(big["w"] / big["pxPerU"], 4)})
        return pic

    def _round(self, folder, m, suggestions, lints, pictures, art):
        names = suggestions.get("names", {})
        sug = suggestions.get("rounds", {}).get(folder, {})

        def name(stem):
            return names.get(stem) or stem.split("_", 1)[-1].replace("-", " ").title()

        waivers = [{"id": i["id"], "lint": i["lint"], "matches": i["matches"], "reason": i["reason"],
                    "findings": i.get("findings", [])} for i in m["items"] if i["kind"] == "waiver"]
        listed = {i["asset"]: i for i in m["items"] if i["kind"] == "asset"}
        assets = []
        for stem in self._stems(m):
            item = listed.get(stem)
            mine = [w for w in waivers if stem in w["matches"]]
            rows = item["lint"] if item else [
                {"lint": w["lint"], "status": "waived", "message": f["message"],
                 "waiver": {"reason": w["reason"], "approvedBy": "pending"}}
                for w in mine for f in w["findings"] if f["asset"] == stem]
            failing, warnings = [], []
            for row in rows:
                lint = row["lint"].split(" ")[0]
                (warnings if row["status"] == "warn" else failing).append(
                    self._finding(row, lints.get(lint, {}), mine, name, art, sug.get("lints", {}).get(lint)))
            if item is None and not mine:
                continue
            s = sug.get("assets", {}).get(stem) or ({"verdict": sug["default"]} if sug.get("default") else None)
            assets.append({"id": stem, "name": name(stem), "class": (item or {}).get("class") or "", "listed": bool(item),
                           "version": (item or {}).get("version", ""), "picture": pictures.get(stem),
                           "failing": failing, "warnings": warnings, "suggestion": s,
                           "needed": bool(sug.get("askAll")) or bool(mine) or any(f["status"] == "fail" for f in failing)})
        files = m.get("files", {})
        groups = []
        for title, prefix in ((sug.get("sheetTitle", "Contact sheet"), ""), ("4-player crowd shot", "crowd")):
            views = []
            for key, label in SHEET_LABELS.items():
                k = key if not prefix else (prefix if key == "colour" else prefix + key.title())
                url = self._url("sheet", folder, files[k]) if k in files else None
                if url:
                    views.append({"id": key, "label": label, "url": url})
            if views:
                groups.append({"id": prefix or "sheet", "title": title, "views": views})
        return {"id": folder, "round": m["round"], "date": m["date"],
                "title": sug.get("title") or m["batch"].replace("-", " ").capitalize(),
                "sheets": groups, "assets": assets, "waivers": waivers}

    def _finding(self, row, words, mine, name, art, suggest):
        text = row["message"]
        for rule in words.get("messages", []):
            hit = re.search(rule["match"], text)
            if hit:
                text = rule["say"].format(hit.group(0), *hit.groups())
                break
        w = row.get("waiver") or {}
        lint = row["lint"].split(" ")[0]
        owner = next((x for x in mine if x["lint"] == lint), None)
        out = {"lint": row["lint"], "status": row["status"], "title": words.get("title", row["lint"]),
               "plain": text, "raw": row["message"], "reason": w.get("reason"),
               "pending": str(w.get("approvedBy", "")).lower().startswith("pending"),
               "sharedBy": len(owner["matches"]) if owner else 1, "suggest": suggest}
        if lint == "silhouette":
            out["lookalikes"] = [{"id": s, "name": name(s), "overlap": round(float(o) * 100), "picture": art.get(s)}
                                 for s, o, _ in LOOKALIKE.findall(row["message"])]
        return out

    def image(self, folder, kind, name):
        """The file behind an /img URL, or None. Only pictures a round lists are reachable: the request is compared
        with the URLs the rounds hand out and never used to build a path."""
        want = f"/img/{folder}/{kind}/{name}?"
        r = self.rounds().get(folder)
        if not r:
            return None
        urls = [v["url"] for g in r["sheets"] for v in g["views"]]
        for a in r["assets"]:
            urls += [u for u in ((a["picture"] or {}).get("tile"), (a["picture"] or {}).get("large")) if u]
        if not any(u.startswith(want) for u in urls):
            return None
        base = {"sheet": self.gen / folder, "tile": self.gen / folder / "tiles", "large": self.large / folder}[kind]
        return base / name

    # ---- verdicts

    def _read(self):
        # an unreadable file raises: never start over on top of the user's verdicts
        return load_json(self.path) if self.path.exists() else {"version": 1, "rounds": {}}

    def _commit(self, doc, event):
        """The log line first: if the second write fails the caller sees an error and the log still has the entry."""
        self.feedback.mkdir(parents=True, exist_ok=True)
        with open(self.log_path, "a", encoding="utf-8", newline="") as f:
            f.write(json.dumps({"at": now(), **event}, ensure_ascii=False) + "\n")
            f.flush()
            os.fsync(f.fileno())
        write_atomic(self.path, json.dumps(doc, indent=2, ensure_ascii=False) + "\n")

    def _open_round(self, doc, folder, rounds=None):
        r = (rounds or self.rounds()).get(folder) if isinstance(folder, str) else None
        if not r:
            raise Refused("no such round", 404)
        s = doc["rounds"].setdefault(folder, {"finished": None, "assets": {}, "bulk": None})
        return r, s

    @staticmethod
    def _editable(s):
        if s["finished"]:
            raise Refused("this round is finished: reopen it to change verdicts", 409)

    @staticmethod
    def _public(s):
        s = s or {}
        return {"finished": s.get("finished"), "canUndo": bool(s.get("bulk")),
                "assets": {k: {"verdict": e.get("verdict"), "note": e.get("note", ""), "bulk": bool(e.get("bulk"))}
                           for k, e in s.get("assets", {}).items()}}

    def state(self):
        with self.lock:
            doc = self._read()
        rounds = self.rounds()
        for folder, r in rounds.items():
            r["state"] = self._public(doc["rounds"].get(folder))
            for w in r["waivers"]:
                w.pop("findings", None)
        return {"rounds": list(rounds.values()), "maxNote": MAX_NOTE}

    def save(self, body):
        """Set the verdict and/or the note of one asset; a field left out keeps its value."""
        with self.lock:
            doc = self._read()
            r, s = self._open_round(doc, body.get("round"))
            asset = body.get("asset")
            if not isinstance(asset, str) or asset not in {a["id"] for a in r["assets"]}:
                raise Refused("no such asset in this round", 404)
            change = {k: body[k] for k in ("verdict", "note") if k in body}
            if not change:
                raise Refused("nothing to save")
            if change.get("verdict") not in (*VERDICTS, None):
                raise Refused("unknown verdict")
            note = change.get("note", "")
            if not isinstance(note, str) or len(note) > MAX_NOTE:
                raise Refused(f"a note is text of at most {MAX_NOTE} characters")
            self._editable(s)
            e = s["assets"].setdefault(asset, {"verdict": None, "note": ""})
            e.update(change)
            if "verdict" in change:
                e.pop("bulk", None)                                  # now the user's own tap: undo leaves it alone
            e["updated"] = now()
            self._commit(doc, {"event": "save", "round": r["id"], "asset": asset, **change})
            return self._public(s)

    def accept_rest(self, body):
        """Fill in the suggested verdict for the listed assets that still have none."""
        with self.lock:
            doc = self._read()
            r, s = self._open_round(doc, body.get("round"))
            self._editable(s)
            asked = body.get("assets")
            if not isinstance(asked, list) or not all(isinstance(a, str) for a in asked):
                raise Refused("list the assets to fill in")
            filled = {}
            for a in r["assets"]:
                e = s["assets"].get(a["id"], {"verdict": None, "note": ""})
                if a["id"] not in asked or e.get("verdict") or not a["suggestion"]:
                    continue
                before = e.get("note", "")
                e.update({"verdict": a["suggestion"]["verdict"], "note": before or a["suggestion"].get("note", ""),
                          "bulk": True, "updated": now()})
                s["assets"][a["id"]] = e
                filled[a["id"]] = {"before": before, "note": e["note"], "verdict": e["verdict"]}
            if not filled:
                raise Refused("every asset already has a verdict", 409)
            s["bulk"] = filled
            self._commit(doc, {"event": "accept-rest", "round": r["id"],
                               "assets": {k: v["verdict"] for k, v in filled.items()}})
            return self._public(s)

    def undo_rest(self, body):
        """Take back the last accept_rest, except where the user has since picked a verdict or rewritten the note."""
        with self.lock:
            doc = self._read()
            r, s = self._open_round(doc, body.get("round"))
            self._editable(s)
            if not s["bulk"]:
                raise Refused("nothing to undo", 409)
            undone = []
            for asset, was in s["bulk"].items():
                e = s["assets"].get(asset, {})
                if not e.pop("bulk", None):
                    continue
                undone.append(asset)
                e.update({"verdict": None, "note": was["before"] if e["note"] == was["note"] else e["note"], "updated": now()})
            s["bulk"] = None
            self._commit(doc, {"event": "undo-accept-rest", "round": r["id"], "assets": undone})
            return self._public(s)

    def reply_path(self, folder):
        return self.feedback / f"reply-{folder}.txt"

    def finish(self, body):
        with self.lock:
            doc = self._read()
            r, s = self._open_round(doc, body.get("round"))
            self._editable(s)
            left = [a["id"] for a in r["assets"] if a["needed"] and not s["assets"].get(a["id"], {}).get("verdict")]
            if left and body.get("allowUndecided") is not True:
                raise Refused(f"{len(left)} assets still need a verdict", 409)
            if not any(e.get("verdict") for e in s["assets"].values()):
                raise Refused("no verdicts in this round yet", 409)
            s["finished"] = now()
            text, _ = reply_text(r, s["assets"], s["finished"])
            write_atomic(self.reply_path(r["id"]), text)
            self._commit(doc, {"event": "finish", "round": r["id"], "reply": text})
            return self._public(s)

    def reopen(self, body):
        with self.lock:
            doc = self._read()
            r, s = self._open_round(doc, body.get("round"))
            if not s["finished"]:
                raise Refused("this round isn't finished", 409)
            s["finished"] = None
            self._commit(doc, {"event": "reopen", "round": r["id"]})
            self.reply_path(r["id"]).unlink(missing_ok=True)         # a stale reply must not be recorded; the log keeps it
            return self._public(s)
