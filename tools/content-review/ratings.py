"""Feel ratings and verdicts for the review page (standard library only).

<folder>/ratings.json holds the current state, <folder>/log.jsonl every change (append-only). A rating keeps the game
version, the content fingerprint and the piece's own fingerprint it was given for. Ratings come from the page and from
the game: playtest sessions log them as `rate` entries (docs/tech/playtest-tools.md), and they are copied in here, so they
outlive the session folders.
"""
import json
import os
import re
import subprocess
import sys
import threading
from pathlib import Path

from content import REPO
from pieces import ID, Pieces

sys.path.append(str(REPO / "tools" / "art-review"))          # its store has the file helpers; its server the HTTP part
from store import Refused, load_json, now, write_atomic  # noqa: E402

FOLDER = REPO / "docs" / "playtests" / "content-review"
SESSIONS = Path(os.environ.get("APPDATA", Path.home() / ".local" / "share")) / ("Godot" if os.name == "nt" else "godot") / "app_userdata" / "Evolve" / "playtests"
VERDICTS = ("keep", "fix", "replace", "cut")
SCALE = (1, 2, 3, 4, 5)
MAX_NOTE = 2000
PRINT = re.compile(r"[0-9A-F]{16}")


def version():
    """What game/tools/version.ps1 prints for this checkout."""
    try:
        r = subprocess.run(["git", "-C", str(REPO), "describe", "--tags", "--long", "--abbrev=7", "--match", "v[0-9]*"],
                           capture_output=True, text=True, timeout=10)
    except (OSError, subprocess.TimeoutExpired):
        return "unknown"
    m = re.fullmatch(r"v(.+)-(\d+)-g([0-9a-f]+)", r.stdout.strip())
    return "unknown" if not m else m[1] if m[2] == "0" else f"{m[1]}+{m[2]}.{m[3]}"


class Ratings:
    def __init__(self, folder=FOLDER, sessions=SESSIONS, make_pieces=Pieces, get_version=version):
        self.folder, self.sessions = Path(folder), Path(sessions)
        self.path, self.log_path = self.folder / "ratings.json", self.folder / "log.jsonl"
        self.make_pieces, self.get_version = make_pieces, get_version
        self.lock = threading.Lock()
        self.cache, self.signature, self.read_logs = None, None, {}

    # ---- the content (read again when a file changed)

    def pieces(self):
        root = self.cache.content.root if self.cache else None
        if root is None or self._sign(root) != self.signature:
            self.cache = self.make_pieces()
            self.signature = self._sign(self.cache.content.root)
            self.cache.version = self.get_version()
        return self.cache

    @staticmethod
    def _sign(root):
        return sorted((str(p), p.stat().st_mtime_ns) for p in Path(root).rglob("*.json"))

    # ---- files

    def _read(self):
        # an unreadable file raises: never start over on top of the user's ratings
        return load_json(self.path) if self.path.exists() else {"version": 1, "pieces": {}}

    def _commit(self, doc, events):
        self.folder.mkdir(parents=True, exist_ok=True)
        with open(self.log_path, "a", encoding="utf-8", newline="") as f:
            f.writelines(json.dumps({"saved": now(), **e}, ensure_ascii=False) + "\n" for e in events)
            f.flush()
            os.fsync(f.fileno())
        write_atomic(self.path, json.dumps(doc, indent=1, ensure_ascii=False) + "\n")

    # ---- ratings given in the game

    def _session_ratings(self):
        """Every rating in the playtest sessions, each with a key that says which log line it came from."""
        out = []
        for log in sorted(self.sessions.glob("*/log.jsonl")):
            stamp = (log.stat().st_mtime_ns, log.stat().st_size)
            if self.read_logs.get(log, (None,))[0] != stamp:
                self.read_logs[log] = (stamp, self._parse(log))
            out += self.read_logs[log][1]
        return out

    @staticmethod
    def _parse(log):
        out = []
        for line in log.read_text(encoding="utf-8", errors="replace").splitlines():
            if '"rate"' not in line:
                continue
            try:
                e = json.loads(line)
                if e.get("kind") != "rate":
                    continue
                about = e.get("context") or {}
                for piece, given in (e.get("answers") or {}).items():
                    if not ID.fullmatch(piece) or given not in ("?", *map(str, SCALE)):
                        continue
                    fp = about.get("piece:" + piece)
                    out.append((piece, {
                        "at": str(e["utc"])[:19] + "Z", "by": "game", "player": int(e.get("slot", 0)) + 1, "rating": None if given == "?" else int(given),
                        "version": str(about.get("build", "unknown")), "content": str(about.get("content", "")),
                        "piece": fp if fp and PRINT.fullmatch(fp) else None, "scenario": about.get("scenario"),
                        **({"tuned": True} if about.get("tuned") else {}),
                        "from": f"{log.parent.name}/{e.get('run', 0)}/{e.get('slot', 0)}/{e.get('at', 0)}"}))
            except (ValueError, KeyError, TypeError, AttributeError):
                continue                                                # a torn or foreign line
        return out

    def _import(self, doc):
        new = []
        for piece, r in self._session_ratings():
            have = doc["pieces"].setdefault(piece, {}).setdefault("ratings", [])
            if all(x.get("from") != r["from"] for x in have):
                have.append(r)
                have.sort(key=lambda x: x["at"])
                new.append({"event": "from the game", "id": piece, **r})
        if new:
            self._commit(doc, new)

    # ---- the page

    def state(self):
        with self.lock:
            doc, p = self._read(), self.pieces()
            self._import(doc)
            groups, measures = p.groups(), p.measures()
        for g in groups:
            for x in g["pieces"]:
                x["state"] = self._public(doc["pieces"].get(x["id"]), x["print"])
                x["measured"] = ((measures or {}).get("pieces") or {}).get(x["id"])
                x["caution"] = p.caution(x["id"]) if x["measured"] else ""
        return {"groups": groups, "version": p.version, "content": p.fingerprint, "maxNote": MAX_NOTE,
                "measures": {k: measures.get(k) for k in ("version", "content", "report")} if measures else None}

    @staticmethod
    def _public(entry, print_now):
        """`changed`: the piece isn't what it was when this was given."""
        entry = entry or {}

        def mark(x):
            return {**{k: v for k, v in x.items() if k != "from"}, "changed": bool(print_now and x.get("piece") and x["piece"] != print_now)}
        return {"ratings": [mark(r) for r in entry.get("ratings", [])][::-1],
                "verdict": mark(entry["verdict"]) if entry.get("verdict") else None, "note": entry.get("note", "")}

    def save(self, body):
        """Any of `rating` (1 to 5, "?" = couldn't tell, null = take back), `verdict` and `note` for one piece."""
        with self.lock:
            doc, p = self._read(), self.pieces()
            piece = body.get("id")
            if not isinstance(piece, str) or piece not in p.ids():
                raise Refused("no such piece", 404)
            change = {k: body[k] for k in ("rating", "verdict", "note") if k in body}
            if not change:
                raise Refused("nothing to save")
            stamp = {"version": p.version, "content": p.fingerprint, "piece": p.prints.get(piece)}
            entry = doc["pieces"].setdefault(piece, {})
            if "rating" in change:
                given = change["rating"]
                if given not in (*SCALE, "?", None) or isinstance(given, bool):
                    raise Refused("a rating is 1 to 5, or ?")
                ratings = entry.setdefault("ratings", [])
                # A second tap corrects the page's own rating for the same piece; an older one, or one from the game, stays.
                ratings[:] = [r for r in ratings if not (r["by"] == "page" and r["version"] == stamp["version"] and r["piece"] == stamp["piece"])]
                if given is not None:
                    ratings.append({"at": _utc(), "by": "page", "player": None, "rating": None if given == "?" else given, **stamp, "scenario": None})
            if "verdict" in change:
                if change["verdict"] not in (*VERDICTS, None):
                    raise Refused("a verdict is keep, fix, replace or cut")
                if piece.startswith("style/"):
                    raise Refused("play styles get a rating, not a verdict")
                entry["verdict"] = {"verdict": change["verdict"], "at": _utc(), **stamp} if change["verdict"] else None
            if "note" in change:
                if not isinstance(change["note"], str) or len(change["note"]) > MAX_NOTE:
                    raise Refused(f"a note is text of at most {MAX_NOTE} characters")
                entry["note"] = change["note"]
            self._commit(doc, [{"event": "page", "id": piece, **change, **stamp}])
            return self._public(entry, stamp["piece"])

    def image(self, piece):
        with self.lock:
            return (self.cache or self.pieces()).picture_file(piece)      # a page asks for dozens: no check for changed files each time


def _utc():
    from datetime import datetime, timezone
    return datetime.now(timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")
