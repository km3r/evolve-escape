"""`assetgen review`: the art review tool (N1 Issue 17, Q-164 volume tier).

`sheet` lints a batch (8-12 assets, or every pending lint waiver), renders contact sheets beside the golden set with
each asset's lint results and waivers inline, and writes a static review page plus a manifest into a gitignored
working folder (Q-122). `record` parses the reviewer's reply ("accept all except wpn_x: too dark"), then writes the
round file and its README row in docs/art/reviews/, one committed image pair, the review log (data/review-log.json),
the ledger notes (licenses.md) and the waiver changes (lint-waivers.json). CPU only: nothing is leased from gpushare.
"""

from __future__ import annotations

import datetime as dt
import fnmatch
import json
import re
import subprocess
from pathlib import Path

from PIL import Image

from .. import config as config_mod
from ..lint import core as lint_core
from ..lint.core import Asset, Context
from . import page, render

PENDING = lint_core.PENDING_WAIVER
REJECTED = lint_core.REJECTED_WAIVER
OPPOSITE = {"accept": "reject", "reject": "accept", "waive": "reject", "revise": "accept"}


class ReviewError(ValueError):
    pass


def settings(data_dir: Path | None = None) -> dict:
    p = Path(data_dir or config_mod.DATA_DIR) / "review.json"
    with open(p, encoding="utf-8") as f:
        return config_mod._strip_docs(json.load(f))


def _slug(s: str) -> str:
    return re.sub(r"[^a-z0-9-]+", "-", s.lower()).strip("-") or "batch"


def _git_version(repo: Path, rel: str) -> str:
    try:
        r = subprocess.run(["git", "log", "-1", "--format=%h %cs", "--", rel], cwd=repo, capture_output=True, text=True,
                           timeout=10)
        return r.stdout.strip() or "uncommitted"
    except (OSError, subprocess.SubprocessError):
        return "?"


# ---------------------------------------------------------------- the log

def log_path(ctx: Context, st: dict) -> Path:
    return ctx.data_dir / st["log"]


def load_log(ctx: Context, st: dict) -> dict:
    p = log_path(ctx, st)
    if not p.exists():
        return {"_doc": "Review log written by `assetgen review record` (N1 Issue 17): one entry per round, newest last. "
                        "The human-readable round files are in docs/art/reviews/.", "rounds": []}
    with open(p, encoding="utf-8") as f:
        return json.load(f)


def _write_json(path: Path, d: dict) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(d, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


# ---------------------------------------------------------------- building a round

def _expand_targets(ctx: Context, targets: list[str]) -> list[str]:
    """Lint targets, plus asset stems and stem globs (wpn_bone-saw, wpn_*) over the shipped files."""
    out = []
    for t in targets:
        if not Path(t).exists() and t not in ctx.classes and t not in ("all", "palette", "reviews"):
            hits = [str(f) for f in ctx.shipped_files() if f.suffix in (".glb", ".png") and fnmatch.fnmatch(f.stem, t)]
            if not hits:
                raise ReviewError(f"{t!r} matches no shipped asset")
            out += hits
        else:
            out.append(t)
    return out


def _finding_rows(findings) -> list[dict]:
    return [{"lint": f.lint, "status": f.status, "message": f.message,
             **({"waiver": {k: f.waiver.get(k) for k in ("asset", "lint", "reason", "approvedBy", "date")}}
                if f.waiver else {})}
            for f in findings if f.status != "pass" and f.level != "n/a"]


def _summary(rows: list[dict]) -> tuple[str, str]:
    """(short text, status key) for a tile label."""
    by = {s: sorted({r["lint"] for r in rows if r["status"] == s}) for s in ("fail", "waived", "warn")}
    if by["fail"]:
        return "FAIL " + ",".join(by["fail"]), "FAIL"
    if by["waived"]:
        return "waived " + ",".join(by["waived"]), "waived"
    if by["warn"]:
        return "warn " + ",".join(by["warn"]), "warn"
    return "lint ok", "ok"


def _is_pending(w: dict) -> bool:
    return str(w.get("approvedBy", "")).lower().startswith(PENDING)


def waiver_id(w: dict) -> str:
    return f"{w.get('asset')}/{w.get('lint')}"


def golden_assets(ctx: Context, st: dict) -> tuple[list[Asset], list[Path]]:
    by_stem = {}
    for f in ctx.shipped_files():
        if f.suffix in (".glb", ".png"):
            by_stem.setdefault(f.stem, f)
    models = [ctx.make_asset(by_stem[s]) for s in st["golden"] if s in by_stem]
    images: list[Path] = []
    for d in st.get("goldenDirs", []):
        root = ctx.repo / d
        if not root.exists():
            continue
        for f in sorted(root.rglob("*")):
            if "gen" in f.relative_to(root).parts or not f.is_file():
                continue
            if f.suffix.lower() == ".glb":
                models.append(ctx.make_asset(f))
            elif f.suffix.lower() in (".png", ".jpg", ".jpeg"):
                images.append(f)
    return models, images


def build(targets: list[str], *, batch: str | None = None, date: str | None = None, crowd: bool = False,
          crowd_image: str | None = None, godot: str | None = None, ctx: Context | None = None,
          st: dict | None = None, log=print) -> tuple[Path, dict]:
    """Lint, render and write one round's working folder. Returns (folder, manifest)."""
    from ..lint import checks  # noqa: F401  (registers the lints)
    ctx = ctx or Context()
    st = st or settings(ctx.data_dir)
    targets = list(targets) or ["waivers"]
    waiver_round = targets == ["waivers"]
    if batch is None:
        batch = "waivers" if waiver_round else (targets[0] if len(targets) == 1 and targets[0] in ctx.classes else "batch")
    batch = _slug(batch)
    date = date or dt.date.today().isoformat()

    results, _ = lint_core.run(["all"] if waiver_round else _expand_targets(ctx, targets), ctx=ctx)
    by_stem = {r.asset.stem: r for r in results}

    # asset items (models, icons, other shipped files); sidecar textures fold into their model
    asset_results = [r for r in results if r.asset.kind in ("model", "icon", "file")] if not waiver_round else []
    extra: dict[str, list[dict]] = {}
    for r in results:
        if r.asset.kind == "sidecar" and r.asset.parent:
            extra.setdefault(r.asset.parent, []).extend(
                {**row, "lint": f"{row['lint']} ({r.asset.path.name})"} for row in _finding_rows(r.findings))

    # waiver items: the pending rows the batch uses (or every pending row for the waiver round)
    used: dict[int, list[str]] = {}
    for r in results:
        for f in r.findings:
            if f.waiver is not None and _is_pending(f.waiver):
                used.setdefault(id(f.waiver), []).append(r.asset.stem)
    pending_rows = [w for w in ctx.waivers if _is_pending(w) and (waiver_round or id(w) in used)]

    items: list[dict] = []
    for r in asset_results:
        rows = _finding_rows(r.findings) + extra.get(r.asset.stem, [])
        items.append({"id": r.asset.stem, "kind": "asset", "asset": r.asset.stem, "class": r.asset.cls,
                      "path": r.asset.rel, "res": r.asset.res_path, "version": _git_version(ctx.repo, r.asset.rel),
                      "lint": rows, "summary": _summary(rows)[0], "tile": f"tiles/{r.asset.stem}.png"})
    for w in pending_rows:
        stems = sorted(set(used.get(id(w), [])))
        msgs = [{"asset": s, "message": f.message} for s in stems for f in by_stem[s].findings if f.waiver is w]
        items.append({"id": waiver_id(w), "kind": "waiver", "asset": w.get("asset"), "lint": w.get("lint"),
                      "reason": w.get("reason"), "approvedBy": w.get("approvedBy"), "date": w.get("date"),
                      "matches": stems, "findings": msgs,
                      "tiles": [f"tiles/{s}.png" for s in stems if by_stem[s].asset.kind in ("model", "icon")]})
    if not items:
        raise ReviewError("nothing to review: no assets matched and no pending waivers")

    # round number and folder
    prior = [r for r in load_log(ctx, st)["rounds"] if r.get("batch") == batch]
    n = len(prior) + 1
    round_id = f"{batch}-r{n}"
    work = ctx.repo / st["workRoot"] / f"{date}-{round_id}"
    (work / "tiles").mkdir(parents=True, exist_ok=True)
    notes: list[str] = []
    n_assets = sum(1 for i in items if i["kind"] == "asset")
    if n_assets > st["batchMax"]:
        notes.append(f"{n_assets} assets: more than the {st['batchMax']} a sheet should hold (Q-164); consider splitting")

    # renders
    shown: list[Asset] = []
    seen = set()
    for r in (asset_results or [by_stem[s] for i in items for s in i.get("matches", [])]):
        a = r.asset if r.asset.kind != "sidecar" else None
        if a is not None and a.stem not in seen and a.kind in ("model", "icon"):
            seen.add(a.stem)
            shown.append(a)
    gold_models, gold_images = golden_assets(ctx, st)
    sh = st["sheet"]
    # one scale for the batch and the golden assets of its classes (sizes compare); the whole golden set at its own
    batch_classes = {a.cls for a in shown}
    shown_stems = {a.stem for a in shown}
    peers_gold = [a for a in gold_models if a.cls in batch_classes and a.stem not in shown_stems]

    def scale(assets: list[Asset]) -> float:
        tallest = max([render.model_height(a, ctx, sh) for a in assets if a.kind == "model"] + [1e-3])
        return min(sh["maxPxPerU"], sh["maxModelPx"] / tallest)

    ppu, ppu_gold = scale(shown + peers_gold), scale(gold_models)

    def tile_image(a: Asset, px_per_u: float) -> Image.Image | None:
        try:
            if a.kind == "model":
                return render.render_model(a, ctx, px_per_u, sh)
            return render.render_image(a.path, sh["imagePx"], sh["sheetWidthPx"] // 2)
        except Exception as e:  # an unreadable asset still gets a tile (its lint says why)
            notes.append(f"{a.stem}: no render ({type(e).__name__}: {e})")
            return None

    def gold_tile(a: Asset, px_per_u: float) -> render.Tile:
        return render.Tile(a.stem, tile_image(a, px_per_u), [(a.stem, render.STATUS_COLOUR["golden"]),
                                                            ("golden set", render.STATUS_COLOUR["dim"])])

    item_by_asset = {i["asset"]: i for i in items if i["kind"] == "asset"}
    batch_tiles = []
    for a in shown:
        img = tile_image(a, ppu)
        render.tile_png(img, sh).save(work / "tiles" / f"{a.stem}.png")
        rows = item_by_asset[a.stem]["lint"] if a.stem in item_by_asset else _finding_rows(by_stem[a.stem].findings)
        text, key = _summary(rows)
        lines = [(a.stem, render.STATUS_COLOUR["text"]), (a.cls or a.kind, render.STATUS_COLOUR["dim"]),
                 (text, render.STATUS_COLOUR[key])]
        if any(_is_pending(rw.get("waiver") or {}) for rw in rows):
            lines.append(("waiver pending", render.STATUS_COLOUR["pending"]))
        batch_tiles.append(render.Tile(a.stem, img, lines))
    batch_tiles += [gold_tile(a, ppu) for a in peers_gold]
    gold_tiles = [gold_tile(a, ppu_gold) for a in gold_models]
    gold_tiles += [render.Tile(p.stem, render.render_image(p, sh["imagePx"], sh["sheetWidthPx"] // 2),
                               [(p.stem, render.STATUS_COLOUR["golden"]), ("golden set (ref)", render.STATUS_COLOUR["dim"])])
                   for p in gold_images]
    sections = [render.Section(f"batch: {batch} ({len(shown)} assets + {len(peers_gold)} golden of the same class; "
                               f"game camera, one scale: {ppu:.0f} px/u)", batch_tiles),
                render.Section(f"golden set ({len(gold_tiles)}; one scale: {ppu_gold:.0f} px/u)", gold_tiles)]
    title = f"Art review {round_id} · {date} · assetgen review"
    colour = render.compose(sections, sh, title, "colour")
    sil = render.compose(sections, sh, title + " · silhouettes", "silhouette")
    files = {"colour": "sheet-colour.png", "silhouette": "sheet-silhouette.png", "grey": "sheet-grey.png",
             "squint": "sheet-squint.png"}
    colour.save(work / files["colour"])
    sil.save(work / files["silhouette"])
    render.grey(colour).save(work / files["grey"])
    render.squint(colour, sh["squintBlurPx"]).save(work / files["squint"])

    # the 4P max-zoom crowd shot
    crowd_note = "not taken (run `assetgen review sheet ... --crowd` with the client built, or pass --crowd-image)"
    if crowd_image:
        Image.open(crowd_image).convert("RGB").save(work / "crowd-4p.png")
        crowd_note = f"from {crowd_image}"
    elif crowd:
        ok, why = render.crowd_shot(ctx, st["crowdShot"], shown, godot, (work / "crowd-4p.png").resolve())
        crowd_note = f"game: {why}" if ok else f"not taken: {why}"
    if (work / "crowd-4p.png").exists():
        shot = Image.open(work / "crowd-4p.png").convert("RGB")
        render.grey(shot).save(work / "crowd-4p-grey.png")
        render.squint(shot, sh["squintBlurPx"]).save(work / "crowd-4p-squint.png")
        files.update({"crowd": "crowd-4p.png", "crowdGrey": "crowd-4p-grey.png", "crowdSquint": "crowd-4p-squint.png"})
    log(f"crowd shot: {crowd_note}")

    manifest = {"round": round_id, "batch": batch, "n": n, "date": date, "targets": targets, "pxPerU": round(ppu, 1),
                "golden": [a.stem for a in gold_models] + [p.stem for p in gold_images], "files": files,
                "crowd": crowd_note, "notes": notes, "items": items}
    _write_json(work / "manifest.json", manifest)
    (work / "review.html").write_text(page.html(manifest, st), encoding="utf-8")
    return work, manifest


# ---------------------------------------------------------------- the reply

def verdict_words(st: dict) -> dict[str, str]:
    return {w: v for v, words in st["verdicts"].items() for w in words}


def _tokens(s: str) -> list[str]:
    return [t.strip(".;'\"`").lower() for t in re.split(r"[\s,]+|\band\b", s) if t.strip(".;'\"` ")]


_NOTE_SEPS = (":", " - ", " – ", " — ", "(")


def _split_note(s: str) -> tuple[str, str]:
    cut = min((i for i in (s.find(x) for x in _NOTE_SEPS) if i >= 0), default=-1)
    if cut < 0:
        return s, ""
    return s[:cut], s[cut:].lstrip(":-–— (").rstrip(") ").strip()


def select(items: list[dict], token: str) -> list[dict]:
    """Items a reply token names: an item ID, an asset stem or its short name, a waiver's asset pattern or a stem it
    matches, a lint ID (waiver items), or 'assets' / 'waivers'."""
    t = token.lower()
    if t in ("assets", "waivers"):
        return [i for i in items if i["kind"] == t[:-1]]
    out = []
    for i in items:
        if i["id"].lower() == t:
            out.append(i)
        elif i["kind"] == "asset" and (t == i["asset"].lower() or t == i["asset"].split("_", 1)[-1].lower()):
            out.append(i)
        elif i["kind"] == "waiver" and (t == str(i["asset"]).lower() or t == str(i["lint"]).lower()
                                        or t in [m.lower() for m in i["matches"]]
                                        or t in [m.split("_", 1)[-1].lower() for m in i["matches"]]):
            out.append(i)
    return out


def parse_reply(text: str, items: list[dict], st: dict, partial: bool = False) -> dict[str, tuple[str, str]]:
    """'accept all except wpn_a, wpn_b' · 'reject wpn_a: too dark' · 'wpn_a: revise - thicker blade' ·
    'enm_brute/size accept'. One clause per line (or ';'). Explicit clauses beat 'all'; later beats earlier."""
    words = verdict_words(st)
    vpat = "|".join(sorted(map(re.escape, words), key=len, reverse=True))
    default: dict[str, tuple[str, str]] = {}
    explicit: dict[str, tuple[str, str]] = {}
    unknown: list[str] = []

    def assign(target: dict, tokens: list[str], verdict: str, note: str):
        for tok in tokens:
            hits = select(items, tok)
            if not hits:
                unknown.append(tok)
            for i in hits:
                target[i["id"]] = (verdict, note)

    for raw in re.split(r"[\n;]", text):
        clause = raw.strip().strip("-*• ").strip()
        if not clause or clause.startswith("#"):
            continue
        m = re.match(rf"^({vpat})\b\s*(.*)$", clause, re.I)
        if m:
            verdict, rest = words[m.group(1).lower()], m.group(2).strip()
            ma = re.match(r"^(?:all|everything)\b\s*(.*)$", rest, re.I)
            if ma:
                tail = ma.group(1).strip()
                me = re.match(r"^(?:except|but)\b\s*(.*)$", tail, re.I)
                note = ""
                if me:
                    for part in re.split(r",(?![^()]*\))", me.group(1)):
                        sel, pnote = _split_note(part)
                        assign(default, _tokens(sel), OPPOSITE[verdict], pnote)
                else:
                    note = tail.lstrip(":-–— ").strip()
                for i in items:
                    default.setdefault(i["id"], (verdict, note))
                continue
            sel, note = _split_note(rest)
            assign(explicit, _tokens(sel), verdict, note)
            continue
        m = re.match(rf"^(.+?)\s*(?:[:=]\s*|\s+)({vpat})\b[\s,:.\-–—]*(.*)$", clause, re.I)
        if m:
            assign(explicit, _tokens(m.group(1)), words[m.group(2).lower()], m.group(3).strip())
            continue
        raise ReviewError(f"can't read {raw.strip()!r}: start with a verdict ({', '.join(st['verdicts'])}) "
                          "or write '<asset>: <verdict> - <note>'")
    if unknown:
        raise ReviewError(f"not in this round: {', '.join(sorted(set(unknown)))}")
    out = {**{k: v for k, v in default.items()}, **explicit}
    for i in items:
        if i["id"] in out and i["kind"] == "waiver" and out[i["id"]][0] == "waive":
            out[i["id"]] = ("accept", out[i["id"]][1])
    missing = [i["id"] for i in items if i["id"] not in out]
    if missing and not partial:
        raise ReviewError(f"no verdict for: {', '.join(missing)} (or say 'accept all', or pass --partial)")
    return out


# ---------------------------------------------------------------- recording

def find_round(ctx: Context, st: dict, ref: str) -> Path:
    p = Path(ref)
    if (p / "manifest.json").exists():
        return p
    root = ctx.repo / st["workRoot"]
    hits = sorted(d for d in root.glob("*") if (d / "manifest.json").exists() and (d.name == ref or d.name.endswith("-" + ref)))
    if not hits:
        raise ReviewError(f"no review folder for {ref!r} under {root}")
    return hits[-1]


def _round_file_name(m: dict) -> str:
    return f"{m['date']}-{m['round']}.md"


def _verdict_label(v: str) -> str:
    return {"accept": "Accept", "reject": "Reject", "revise": "Revise", "waive": "Accept + waive"}[v]


def _esc(s) -> str:
    return str(s if s is not None else "").replace("|", "\\|").replace("\n", " ")


def _committed_pair(m: dict, work: Path, img_dir: Path, st: dict) -> list[str]:
    files = m["files"]
    pair = (files["crowd"], files["crowdGrey"]) if "crowd" in files else (files["colour"], files["grey"])
    out = []
    cp = st["committedPair"]
    for name in pair:
        dest = img_dir / (Path(name).stem + ".jpg")
        render.save_jpeg(Image.open(work / name), dest, cp["maxPx"], cp["maxBytes"], cp["quality"])
        out.append(dest.name)
    return out


def round_markdown(m: dict, verdicts: dict[str, tuple[str, str]], images: list[str], img_rel: str, recorded: str,
                   reply: str, ledger_misses: list[str], work_rel: str) -> str:
    assets = [i for i in m["items"] if i["kind"] == "asset"]
    waivers = [i for i in m["items"] if i["kind"] == "waiver"]
    L = [f"# Art review {m['round']} ({m['batch']})", "",
         f"Date: {m['date']} · Shown by: `assetgen review sheet` · Verdicts by: user ({recorded}) · Recorded by: `assetgen review record`",
         "", "## Asked this round",
         f"- Per-item verdict (Q-164 volume tier): {len(assets)} asset(s), {len(waivers)} pending lint waiver(s)."]
    L += ["", "## Sheets",
          f"- Committed pair (Q-122): " + " · ".join(f"[{n}]({img_rel}/{n})" for n in images),
          f"- Working shots (gitignored): `{work_rel}/` (colour, silhouette, grey and squint sheets; tiles; `review.html`)",
          f"- 4P max-zoom crowd shot: {m['crowd']}",
          f"- Golden set beside the batch: {', '.join(m['golden'])}"]
    for n in m.get("notes", []):
        L.append(f"- Note: {n}")
    if assets:
        L += ["", "## Entries",
              "| Asset | Version (last commit) | Screenshots | Lint pre-check | Verdict | Next change |",
              "|---|---|---|---|---|---|"]
        for i in assets:
            v, note = verdicts.get(i["id"], ("", ""))
            L.append(f"| {i['asset']} | {_esc(i.get('version'))} | tile `{i['tile']}` | {_esc(i['summary'])} | "
                     f"{_verdict_label(v) if v else 'no verdict'} | {_esc(note)} |")
    if waivers:
        L += ["", "## Lint waivers",
              "| Waiver (asset / lint) | Reason | Assets it covers | Verdict | Note |", "|---|---|---|---|---|"]
        for i in waivers:
            v, note = verdicts.get(i["id"], ("", ""))
            label = {"accept": "Accept (approved)", "reject": "Reject (fix the asset)", "revise": "Revise (stays pending)"}.get(v, "no verdict")
            L.append(f"| `{_esc(i['id'])}` | {_esc(i['reason'])} | {_esc(', '.join(i['matches']))} | {label} | {_esc(note)} |")
    L += ["", "## Notes", "- Reply as given:", "", "```text", reply.strip(), "```"]
    if ledger_misses:
        L.append(f"- No ledger row in `licenses.md` for: {', '.join(ledger_misses)}.")
    return "\n".join(L) + "\n"


def _readme_row(m: dict, verdicts: dict[str, tuple[str, str]], fname: str) -> str:
    counts: dict[str, int] = {}
    for v, _ in verdicts.values():
        counts[v] = counts.get(v, 0) + 1
    result = ", ".join(f"{n} {v}" for v, n in sorted(counts.items()))
    n_a = sum(1 for i in m["items"] if i["kind"] == "asset")
    n_w = len(m["items"]) - n_a
    what = ", ".join(x for x in (f"{n_a} assets" if n_a else "", f"{n_w} lint waivers" if n_w else "") if x)
    return (f"| {m['batch']} r{m['n']} | {m['date']} | {m['batch']} (assetgen review) | {what} | per-item verdict | "
            f"{result} | [{fname}]({fname}) |")


def add_readme_row(readme: Path, row: str) -> None:
    lines = readme.read_text(encoding="utf-8").splitlines()
    try:
        start = next(k for k, ln in enumerate(lines) if ln.strip().lower() == "## rounds")
    except StopIteration:
        lines += ["", "## Rounds", "| Round | Date | Batch | Assets | Decisions asked | Result | File |",
                  "|---|---|---|---|---|---|---|", row]
    else:
        k = start + 1
        while k < len(lines) and not lines[k].startswith("|"):
            k += 1
        while k < len(lines) and lines[k].startswith("|"):
            k += 1
        lines.insert(k, row)
    readme.write_text("\n".join(lines) + "\n", encoding="utf-8")


def update_ledger(ledger: Path, entries: list[tuple[str, str, str]], tag: str) -> list[str]:
    """Appends '· review <round>: <verdict> (<date>)' to the Notes cell of each asset's newest ledger row.
    entries: (asset stem, res path, verdict). Returns the stems with no row."""
    if not ledger.exists():
        return [e[0] for e in entries]
    lines = ledger.read_text(encoding="utf-8").splitlines()
    misses = []
    for stem, res, verdict in entries:
        rows = [k for k, ln in enumerate(lines) if ln.lstrip().startswith("|") and res and res in ln]
        if not rows:
            misses.append(stem)
            continue
        k = rows[-1]
        if f"review {tag}:" in lines[k]:
            continue
        ln = lines[k].rstrip()
        lines[k] = ln[:-1].rstrip() + f" · review {tag}: {verdict} |" if ln.endswith("|") else ln + f" · review {tag}: {verdict}"
    ledger.write_text("\n".join(lines) + "\n", encoding="utf-8")
    return misses


def apply_waivers(path: Path, m: dict, verdicts: dict[str, tuple[str, str]], tag: str, date: str) -> list[str]:
    """Approve, reject or keep each reviewed waiver row; add rows for 'waive' verdicts. Returns change lines."""
    with open(path, encoding="utf-8") as f:
        doc = json.load(f)
    rows = doc.setdefault("waivers", [])
    changes = []
    for i in m["items"]:
        if i["id"] not in verdicts:
            continue
        v, note = verdicts[i["id"]]
        if i["kind"] == "waiver":
            row = next((w for w in rows if w.get("asset") == i["asset"] and w.get("lint") == i["lint"]), None)
            if row is None:
                changes.append(f"waiver {i['id']}: gone from lint-waivers.json, skipped")
                continue
            if v == "accept":
                row["approvedBy"], row["date"] = f"user (review {tag})", date
            elif v == "reject":
                row["approvedBy"], row["date"] = f"{REJECTED}: user (review {tag}); fix the asset or the data", date
            row["review"] = f"{tag} {date}: {v}" + (f": {note}" if note else "")
            changes.append(f"waiver {i['id']}: {v}")
        elif v == "waive":
            for f in i["lint"]:
                if f["status"] != "fail":
                    continue
                lid = f["lint"].split(" ")[0]
                if any(w.get("asset") == i["asset"] and w.get("lint") == lid for w in rows):
                    continue
                rows.append({"asset": i["asset"], "lint": lid, "reason": note or f"waived at review {tag}",
                             "approvedBy": f"user (review {tag})", "date": date})
                changes.append(f"waiver {i['asset']}/{lid}: added")
    _write_json(path, doc)
    return changes


def record(ref: str, reply: str, *, date: str | None = None, partial: bool = False, force: bool = False,
           dry_run: bool = False, ctx: Context | None = None, st: dict | None = None, log=print) -> dict:
    ctx = ctx or Context()
    st = st or settings(ctx.data_dir)
    work = find_round(ctx, st, ref)
    with open(work / "manifest.json", encoding="utf-8") as f:
        m = json.load(f)
    verdicts = parse_reply(reply, m["items"], st, partial=partial)
    recorded = date or dt.date.today().isoformat()
    tag = m["round"]
    lg = load_log(ctx, st)
    if any(r.get("round") == tag and r.get("date") == m["date"] for r in lg["rounds"]) and not force:
        raise ReviewError(f"{tag} ({m['date']}) is already in the review log (use --force to record it again)")
    entry = {"round": tag, "batch": m["batch"], "n": m["n"], "date": m["date"], "recorded": recorded,
             "file": None, "images": [], "reply": reply.strip(),
             "items": [{"id": i["id"], "kind": i["kind"], "verdict": verdicts.get(i["id"], (None, ""))[0],
                        "note": verdicts.get(i["id"], (None, ""))[1],
                        **({"lint": i["summary"], "version": i.get("version")} if i["kind"] == "asset" else
                           {"reason": i["reason"], "matches": i["matches"]})} for i in m["items"]]}
    for i in entry["items"]:
        log(f"  {i['id']:40} {i['verdict'] or '-':8} {i['note']}")
    if dry_run:
        return entry

    review_root = ctx.repo / st["reviewRoot"]
    fname = _round_file_name(m)
    img_rel = f"img/{tag}"
    images = _committed_pair(m, work, review_root / img_rel, st)
    asset_verdicts = [(i["asset"], i.get("res"), verdicts[i["id"]][0]) for i in m["items"]
                      if i["kind"] == "asset" and i["id"] in verdicts]
    misses = update_ledger(ctx.repo / ctx.lint["provenance"]["ledger"], asset_verdicts, tag) if asset_verdicts else []
    changes = apply_waivers(ctx.data_dir / "lint-waivers.json", m, verdicts, tag, recorded)
    try:
        work_rel = work.resolve().relative_to(ctx.repo.resolve()).as_posix()
    except ValueError:
        work_rel = work.as_posix()
    (review_root / fname).write_text(round_markdown(m, verdicts, images, img_rel, recorded, reply, misses, work_rel),
                                     encoding="utf-8")
    readme = review_root / "README.md"
    if readme.exists():
        add_readme_row(readme, _readme_row(m, verdicts, fname))
    entry.update({"file": f"{st['reviewRoot']}/{fname}", "images": [f"{st['reviewRoot']}/{img_rel}/{n}" for n in images],
                  "waiverChanges": changes, "ledgerMisses": misses})
    lg["rounds"].append(entry)
    _write_json(log_path(ctx, st), lg)
    log(f"wrote {st['reviewRoot']}/{fname}, {len(images)} committed image(s), {len(changes)} waiver change(s), "
        f"review log {st['log']}")
    return entry
