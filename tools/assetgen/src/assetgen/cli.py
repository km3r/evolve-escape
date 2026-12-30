"""assetgen command line. See tools/assetgen/README.md."""

from __future__ import annotations

import argparse
import json
import logging
import os
import shutil
import sys
from pathlib import Path

from . import config as config_mod
from . import pipeline, workflow
from .steps import load_all


def _cmd_list(cfg, args) -> int:
    print("recipes:")
    for k, r in cfg.recipes.items():
        print(f"  {k:22} {r.get('about', '')}")
    print("classes:")
    for k, c in cfg.classes.items():
        extra = f"{c['triangles']} tris, {c.get('texture', 0)}px tex" if "triangles" in c else ""
        print(f"  {k:22} prefix {c['prefix']:4} {extra}")
    print("steps:")
    for k, fn in sorted(load_all().items()):
        print(f"  {k:22} {'GPU: ' + fn.gpu if fn.gpu else 'CPU'}")
    return 0


def _cmd_new(cfg, args) -> int:
    cls, _, name = args.asset.partition("/")
    brief = {"name": name, "class": cls, "recipe": args.recipe, "subject": args.subject, "motif": args.motif or "",
             "variants": args.variants, "seed": 1000}
    if args.recipe == "sfx":
        brief["seconds"] = 2.0
    pipeline.check_brief(cfg, brief)
    path = cfg.art_src / cls / name / "brief.json"
    if path.exists() and not args.force:
        print(f"{path} exists (use --force to overwrite)", file=sys.stderr)
        return 1
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps({k: v for k, v in brief.items() if k not in ("name", "class")}, indent=2) + "\n",
                    encoding="utf-8")
    print(path)
    return 0


def _cmd_gen(cfg, args) -> int:
    briefs = [pipeline.load_brief(cfg, b) for b in args.briefs]
    for brief, _ in briefs:
        if args.variants:
            brief["variants"] = args.variants
        if args.seed is not None:
            brief["seed"] = args.seed
        if args.recipe:
            brief["recipe"] = args.recipe
        if args.source_image:
            brief["source_image"] = args.source_image
        pipeline.check_brief(cfg, brief)
    rt = None
    needs_gpu = not args.dry_run and any(
        load_all()[s["use"]].gpu for b, _ in briefs for s in cfg.recipes[b["recipe"]]["steps"])
    if needs_gpu:
        from .governor import build
        rt = build(cfg, tier=args.tier)
    failed = 0
    try:
        for brief, path in briefs:
            try:
                job = pipeline.run(cfg, brief, path, rt=rt, tier=args.tier, dry_run=args.dry_run)
                print(f"OK  {brief['class']}/{brief['name']}: {job.run_dir / 'final'}")
            except Exception as e:
                failed += 1
                logging.getLogger("assetgen").error("%s/%s failed: %s", brief["class"], brief["name"], e)
                if args.verbose:
                    raise
    finally:
        if rt is not None:
            rt.close()
    return 1 if failed else 0


def _latest_prov(cfg, ref) -> dict:
    _, path = pipeline.load_brief(cfg, ref)
    runs = sorted((path.parent / "gen").glob("*/provenance.json"))
    ok = [p for p in runs if json.loads(p.read_text())["status"] == "ok"]
    if not ok:
        raise SystemExit(f"no successful run for {ref}")
    return json.loads(ok[-1].read_text())


def _cmd_ledger(cfg, args) -> int:
    for ref in args.briefs:
        print(pipeline.ledger_row(_latest_prov(cfg, ref)))
    return 0


def _check(ok: bool, what: str, hint: str = "") -> bool:
    print(f"  [{'ok' if ok else '!!'}] {what}" + ("" if ok or not hint else f"  -> {hint}"))
    return ok


def _cmd_doctor(cfg, args) -> int:
    from .governor import require_client
    require_client()
    from gpushare_client import request
    good = True
    print("governor (gpushare):")
    try:
        code, st = request("GET", "/v1/status", timeout=3)
        good &= _check(code == 200, f"broker answers ({st.get('mode')}, holders: {st.get('holders')})")
        cap = st.get("vram_mb", {}).get("capacity", 0)
        for kind, mb in cfg["governor"]["vram_mb"].items():
            good &= _check(mb <= cap, f"{kind} jobs declare {mb} MB (capacity {cap} MB)", "lower governor.vram_mb")
    except OSError as e:
        good &= _check(False, f"broker at 127.0.0.1:8095 ({e})", "start it: gpushare/scripts/install.ps1 -Start")
    from gpushare_client import read_token
    good &= _check(bool(read_token()), "broker token readable")

    print("runtime:")
    comfy_py = cfg.path("comfyui", "python")
    good &= _check(comfy_py.exists(), f"ComfyUI venv {comfy_py}", "run setup.ps1 -Stage image")
    ver = cfg.path("comfyui", "dir") / "comfyui_version.py"
    if ver.exists():
        v = ver.read_text().split('"')[-2]
        good &= _check(tuple(int(x) for x in v.split(".")[:2]) >= (0, 41), f"ComfyUI {v} (FLUX 3 needs >= 0.41)")
    p3 = cfg.path("comfyui", "dir") / "custom_nodes" / "Pixal3D-ComfyUI"
    _check(p3.exists(), "Pixal3D-ComfyUI node", "run setup.ps1 -Stage mesh")
    _check(cfg.path("moss", "python").exists(), f"MOSS venv {cfg.path('moss', 'python')}", "run setup.ps1 -Stage audio")
    _check(Path(cfg["blender"]).exists(), f"Blender {cfg['blender']}", "set 'blender' in config.local.json")
    _check(bool(shutil.which(cfg.raw.get("ffmpeg", "ffmpeg"))), "ffmpeg on PATH (for .ogg)")

    print("models:")
    md = cfg.path("models_dir")
    f = cfg["flux3"]
    for sub, name in (("diffusion_models", f["unet"]), ("text_encoders", f["text_encoder"]), ("vae", f["vae"])):
        good &= _check((md / sub / name).exists(), f"{sub}/{name}", "run setup.ps1 -Stage image")
    _check((md / "Pixal3D" / "TencentARC_Pixal3D").exists(), "Pixal3D/TencentARC_Pixal3D", "run setup.ps1 -Stage mesh")
    free_gb = shutil.disk_usage(md if md.exists() else Path.home()).free / 2 ** 30
    _check(free_gb > 20, f"{free_gb:.0f} GB free on the models drive")

    print("workflows:")
    for wf in sorted(config_mod.WORKFLOW_DIR.glob("*.json")):
        t = workflow.load(wf.stem)
        _check(True, f"{wf.name}: placeholders {sorted(t.placeholders())}")

    if args.live:
        print("live check (starts ComfyUI under the GPU lease, loads no models):")
        from .comfy import Comfy
        from .governor import build
        rt = build(cfg, tier=args.tier)
        try:
            comfy = Comfy(f"http://127.0.0.1:{cfg['comfyui']['port']}")
            info = rt.run("image", "comfyui", comfy.object_info, tier=args.tier)
            dummy = {k: 1 for k in ("width", "height", "batch", "seed", "steps", "cfg", "megapixels",
                                    "decimation_target", "texture_size", "guidance")}
            for wf in sorted(config_mod.WORKFLOW_DIR.glob("*.json")):
                t = workflow.load(wf.stem)
                graph = t.fill({**{p: "x" for p in t.placeholders()}, **dummy})
                problems = workflow.validate(graph, info)
                good &= _check(not problems, f"{wf.name} matches the installed nodes", "; ".join(problems))
        finally:
            rt.close()
    print("all good" if good else "problems found")
    return 0 if good else 1


def _cmd_status(cfg, args) -> int:
    from .governor import require_client
    require_client()
    from gpushare_client import request
    code, st = request("GET", "/v1/status", timeout=3)
    me = next((t for t in st.get("tenants", []) if t["name"] == cfg["governor"]["tenant"]), None)
    print(f"broker: {st.get('mode')} {st.get('reason') or ''} holders={st.get('holders')}")
    print(f"vram: {st.get('vram_mb')}")
    print(f"{cfg['governor']['tenant']}: {json.dumps(me) if me else 'not connected'}")
    return 0


def _cmd_lint(cfg, args) -> int:
    from .lint import core
    only = set(args.only.split(",")) if args.only else None
    results, ctx = core.run(args.targets, only=only)
    print(core.report(results, ctx, verbose=args.verbose))
    stale = core.unused_waivers(ctx) if not args.targets or args.targets == ["all"] else []
    for w in stale:
        print(f"note: waiver matched nothing (remove it?): {w.get('asset')} / {w.get('lint')}")
    if args.json:
        rows = [{"asset": r.asset.rel, "class": r.asset.cls, "kind": r.asset.kind, "failed": r.failed,
                 "findings": [{"lint": f.lint, "status": f.status, "message": f.message,
                               **({"waiver": f.waiver} if f.waiver else {})} for f in r.findings]} for r in results]
        Path(args.json).write_text(json.dumps(rows, indent=2) + "\n", encoding="utf-8")
    return 1 if any(r.failed for r in results) else 0


def _cmd_review(cfg, args) -> int:
    from .review import core as review
    try:
        if args.review_cmd == "sheet":
            work, m = review.build(args.targets, batch=args.batch, crowd=args.crowd, crowd_image=args.crowd_image,
                                   godot=cfg.raw.get("godot") or os.environ.get("EVOLVE_GODOT") or shutil.which("godot"))
            n_a = sum(1 for i in m["items"] if i["kind"] == "asset")
            print(f"{m['round']}: {n_a} asset(s), {len(m['items']) - n_a} pending waiver(s); golden set {len(m['golden'])}")
            for note in m["notes"]:
                print(f"note: {note}")
            print(f"open {work / 'review.html'}")
            print(f"then: uv run assetgen review record {m['round']} --reply \"accept all except ...\"  (or --reply-file reply.txt)")
            return 0
        reply = args.reply
        if args.reply_file:
            reply = Path(args.reply_file).read_text(encoding="utf-8")
        if not reply:
            print("give --reply TEXT or --reply-file FILE", file=sys.stderr)
            return 2
        review.record(args.round, reply, partial=args.partial, force=args.force, dry_run=args.dry_run)
        return 0
    except review.ReviewError as e:
        print(f"assetgen review: {e}", file=sys.stderr)
        return 1


def main(argv: list[str] | None = None) -> int:
    ap = argparse.ArgumentParser(prog="assetgen", description="Evolve's local AI asset pipelines (GPU via gpushare)")
    ap.add_argument("-v", "--verbose", action="store_true")
    ap.add_argument("--config", type=Path, help="use this config file instead of config.json (+ config.local.json)")
    sub = ap.add_subparsers(dest="cmd", required=True)

    sub.add_parser("list", help="recipes, asset classes and steps")

    p = sub.add_parser("new", help="write a brief: assetgen new weapon/railgun --recipe model-3d --subject '...'")
    p.add_argument("asset", help="<class>/<name>")
    p.add_argument("--recipe", required=True)
    p.add_argument("--subject", required=True)
    p.add_argument("--motif")
    p.add_argument("--variants", type=int, default=4)
    p.add_argument("--force", action="store_true")

    tiers = ["interactive", "batch", "idle", "standby"]
    p = sub.add_parser("gen", help="run briefs through their recipes")
    p.add_argument("briefs", nargs="+", help="brief.json paths, their folders, or <class>/<name>")
    p.add_argument("--tier", choices=tiers, help="gpushare tier (default from config: batch). 'idle' = overnight")
    p.add_argument("--variants", type=int, help="override the brief's variant count")
    p.add_argument("--seed", type=int)
    p.add_argument("--recipe", help="run another recipe on these briefs (e.g. concept-2d to preview concepts first)")
    p.add_argument("--source-image", help="concept to mesh, with --recipe model-3d-from-image (a path under the repo)")
    p.add_argument("--dry-run", action="store_true", help="no GPU: placeholder outputs, real CPU steps")

    p = sub.add_parser("ledger", help="licenses.md rows from each brief's latest successful run")
    p.add_argument("briefs", nargs="+")

    p = sub.add_parser("doctor", help="check broker, installs, models and workflows")
    p.add_argument("--live", action="store_true", help="also start ComfyUI (under the lease) and validate workflows")
    p.add_argument("--tier", choices=tiers)

    sub.add_parser("status", help="the GPU broker's view of assetgen")

    p = sub.add_parser("lint", help="the asset gate (style-guide.md section 18): assetgen lint [all|<class>|<file.glb|.png>|<folder>|palette|reviews]")
    p.add_argument("targets", nargs="*", help="default: all (every shipped asset + the palette)")
    p.add_argument("--only", help="comma-separated lint IDs")
    p.add_argument("--json", help="also write the results as JSON here")

    p = sub.add_parser("review", help="art review (Q-164): contact sheets beside the golden set, verdicts, the review log")
    rsub = p.add_subparsers(dest="review_cmd", required=True)
    q = rsub.add_parser("sheet", help="lint + contact sheets + review page for a batch: <class>|<file>|<stem glob>|waivers")
    q.add_argument("targets", nargs="*", help="like lint targets, plus stem globs (wpn_*) and 'waivers' (default)")
    q.add_argument("--batch", help="batch name for the round ID (default: the class, 'waivers' or 'batch')")
    q.add_argument("--crowd", action="store_true", help="also take the 4P max-zoom crowd shot with the game (client must be built)")
    q.add_argument("--crowd-image", help="use this screenshot as the crowd shot")
    q = rsub.add_parser("record", help="parse the reviewer's reply and write the round file, log, ledger notes and waivers")
    q.add_argument("round", help="round ID (weapon-r1) or its working folder")
    q.add_argument("--reply", help="the reply text, e.g. \"accept all except wpn_bone-saw: blade too thin\"")
    q.add_argument("--reply-file", help="a file with the reply (review.html saves reply.txt)")
    q.add_argument("--partial", action="store_true", help="allow items without a verdict")
    q.add_argument("--force", action="store_true", help="record a round that is already in the log")
    q.add_argument("--dry-run", action="store_true", help="parse and print the verdicts, write nothing")

    args = ap.parse_args(argv)
    logging.basicConfig(level=logging.DEBUG if args.verbose else logging.INFO,
                        format="%(asctime)s %(levelname).1s %(name)s: %(message)s", datefmt="%H:%M:%S")
    cfg = config_mod.load(args.config)
    return {"list": _cmd_list, "new": _cmd_new, "gen": _cmd_gen, "ledger": _cmd_ledger, "doctor": _cmd_doctor,
            "status": _cmd_status, "lint": _cmd_lint, "review": _cmd_review}[args.cmd](cfg, args)


if __name__ == "__main__":
    sys.exit(main())
