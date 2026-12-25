"""assetgen review (N1 Issue 17): sheets beside the golden set, the reply parser, and a round recorded end to end
(round file, README row, committed pair, review log, ledger note, waiver changes) on a throwaway mini repo."""

import json
import shutil

import numpy as np
import pytest
from PIL import Image

from assetgen import config
from assetgen.lint import core as lint_core
from assetgen.lint import raster
from assetgen.review import core as review
from assetgen.review import render
from lintfix import MiniRepo, box
from test_lint import weapon

README = """# Art review log

## Rounds
| Round | Date | Batch | Assets | Decisions asked | Result | File |
|---|---|---|---|---|---|---|
| B0 r1 | 2026-11-14 | B0 | x | y | z | [f](f) |

## Round file template
"""


@pytest.fixture
def mini(tmp_path):
    repo = MiniRepo(tmp_path / "repo")
    data = tmp_path / "data"
    shutil.copytree(config.DATA_DIR, data, ignore=shutil.ignore_patterns("review-log.json"))
    (data / "lint-waivers.json").write_text(json.dumps({"_doc": "test", "waivers": [
        {"asset": "wpn_dense", "lint": "triangles", "reason": "kit build over budget", "approvedBy": "pending: review",
         "date": "2026-12-11"},
        {"asset": "wpn_gone", "lint": "size", "reason": "matches nothing", "approvedBy": "pending: review",
         "date": "2026-12-11"}]}), encoding="utf-8")
    repo.glb("weapons", "wpn_dense.glb", weapon(div=20))
    repo.glb("weapons", "wpn_clean.glb", weapon(length=0.6))
    repo.glb("weapons", "wpn_gold.glb", weapon(length=0.7))
    pres = repo.content / "presentation" / "weapons"
    pres.mkdir(parents=True)
    for n in ("dense", "clean", "gold"):
        (pres / f"{n}.json").write_text(json.dumps({"id": f"weapon/{n}", "model": f"res://art/weapons/wpn_{n}.glb",
                                                    "yawDegrees": -90}), encoding="utf-8")
    (repo.content / "registries" / "camera.json").write_text(json.dumps({"maxSize": 28.6}), encoding="utf-8")
    reviews = repo.root / "docs/art/reviews"
    reviews.mkdir(parents=True)
    (reviews / "README.md").write_text(README, encoding="utf-8")
    st = review.settings(data)
    st["golden"] = ["wpn_gold", "chr_missing"]
    return repo, data, st


def ctx_for(repo, data):
    return lint_core.Context(repo=repo.root, data_dir=data)


def sheet(mini, targets, **kw):
    repo, data, st = mini
    return review.build(targets, ctx=ctx_for(repo, data), st=st, date="2026-12-11", log=lambda *_: None, **kw)


# ---------------------------------------------------------------- the renderer

def test_crossing_shapes_are_cut_where_they_meet():
    """A flat plate and a tall blade through it. Sorting whole triangles by their middle draws one shape over the other
    everywhere; with real depth each hides only what is behind it."""
    plate, blade = box(-1, 1, 0.4, 0.5, -1, 1), box(-0.05, 0.05, 0, 1, -0.9, 0.9)
    tris = np.concatenate([m[0][m[1]] for m in (plate, blade)]).astype(float)
    owner = np.array([1.0] * len(plate[1]) + [2.0] * len(blade[1]))
    for order in (slice(None), slice(None, None, -1)):              # the triangles' order must not matter
        img, mask = raster.colour_render(tris[order], owner[order], px_per_u=100, pitch_deg=90)      # from above
        assert mask.all() and img.shape == (200, 200)
        want = np.ones((200, 200))
        want[10:190, 95:105] = 2.0
        assert (img == want).all()
    ids, bary = raster.depth_render(tris, 100, pitch_deg=0)                                         # from the front
    seen = owner[ids]
    assert (seen[50:60] == 1).all()                                  # the plate's edge is in front of the blade
    assert (seen[:50, 95:105] == 2).all() and (seen[60:, 95:105] == 2).all()
    assert (ids[:50, :95] == -1).all()
    assert np.allclose(bary[ids >= 0].sum(1), 1)


# ---------------------------------------------------------------- sheets

def test_sheet_renders_the_batch_beside_the_golden_set(mini):
    work, m = sheet(mini, ["wpn_dense", "wpn_clean"])
    assert m["round"] == "batch-r1" and m["golden"] == ["wpn_gold"]
    ids = {i["id"]: i for i in m["items"]}
    assert set(ids) == {"wpn_dense", "wpn_clean", "wpn_dense/triangles"}
    assert any(r["lint"] == "triangles" and r["status"] == "waived" and r["waiver"]["reason"] == "kit build over budget"
               for r in ids["wpn_dense"]["lint"])
    assert ids["wpn_dense/triangles"]["matches"] == ["wpn_dense"]
    for name in m["files"].values():
        assert Image.open(work / name).width > 100
    assert (work / "tiles/wpn_dense.png").exists()
    page = (work / "review.html").read_text(encoding="utf-8")
    assert "wpn_dense/triangles" in page and "kit build over budget" in page and "sheet-colour.png" in page
    assert "4P max-zoom" in m["crowd"] or "not taken" in m["crowd"]


def test_waiver_round_lists_every_pending_row(mini):
    _, m = sheet(mini, ["waivers"])
    assert m["batch"] == "waivers"
    assert {i["id"] for i in m["items"]} == {"wpn_dense/triangles", "wpn_gone/size"}
    assert all(i["kind"] == "waiver" for i in m["items"])


def test_crowd_command_uses_the_batch_ids_and_max_zoom(mini):
    repo, data, st = mini
    ctx = ctx_for(repo, data)
    assets = ctx.resolve([str(repo.art / "weapons/wpn_dense.glb"), str(repo.art / "weapons/wpn_clean.glb")])
    cmd = render.crowd_command(ctx, st["crowdShot"], assets, "godot.exe", repo.root / "shot.png")
    assert cmd[:2] == ["godot.exe", "--path"] and "--quit" in cmd
    assert cmd[cmd.index("--camera-size") + 1] == "28.6"
    assert [cmd[k + 1] for k, a in enumerate(cmd) if a == "--weapon"] == ["weapon/dense", "weapon/clean"]
    ok, why = render.crowd_shot(ctx, st["crowdShot"], assets, None, repo.root / "shot.png")
    assert not ok and "Godot" in why


# ---------------------------------------------------------------- the reply

ITEMS = [{"id": "wpn_a", "kind": "asset", "asset": "wpn_a"}, {"id": "wpn_bone-saw", "kind": "asset", "asset": "wpn_bone-saw"},
         {"id": "enm_brute/size", "kind": "waiver", "asset": "enm_brute", "lint": "size", "matches": ["enm_brute"]},
         {"id": "imp_*/value", "kind": "waiver", "asset": "imp_*", "lint": "value", "matches": ["imp_myo-head"]}]


def parse(text, partial=False):
    return review.parse_reply(text, ITEMS, review.settings(), partial=partial)


def test_reply_accept_all_except():
    v = parse("accept all except wpn_bone-saw: blade too thin, size")
    assert v["wpn_a"] == ("accept", "") and v["imp_*/value"] == ("accept", "")
    assert v["wpn_bone-saw"] == ("reject", "blade too thin") and v["enm_brute/size"] == ("reject", "")


def test_reply_explicit_clauses_beat_all_in_any_order():
    v = parse("revise bone-saw - thicker blade\naccept all\nenm_brute/size: reject - rescale it; imp_myo-head waive")
    assert v["wpn_bone-saw"] == ("revise", "thicker blade")
    assert v["enm_brute/size"] == ("reject", "rescale it")
    assert v["imp_*/value"] == ("accept", "")                 # waive on a waiver row = approve it
    assert v["wpn_a"] == ("accept", "")


def test_reply_errors_name_the_problem():
    with pytest.raises(review.ReviewError, match="not in this round: wpn_zz"):
        parse("accept all except wpn_zz")
    with pytest.raises(review.ReviewError, match="no verdict for"):
        parse("accept wpn_a")
    assert parse("accept wpn_a", partial=True) == {"wpn_a": ("accept", "")}
    with pytest.raises(review.ReviewError, match="can't read"):
        parse("looks fine to me")


# ---------------------------------------------------------------- end to end

def test_record_writes_round_log_ledger_pair_and_waivers(mini):
    repo, data, st = mini
    work, m = sheet(mini, ["weapon"])
    assert m["round"] == "weapon-r1"
    reply = "accept all except wpn_dense: too dense\nwpn_dense/triangles: reject - rebuild under 300"
    entry = review.record("weapon-r1", reply, date="2026-12-12", ctx=ctx_for(repo, data), st=st, log=lambda *_: None)

    rf = repo.root / "docs/art/reviews/2026-12-11-weapon-r1.md"
    text = rf.read_text(encoding="utf-8")
    assert "| wpn_clean |" in text and "Accept" in text and "too dense" in text and "rebuild under 300" in text
    readme = (repo.root / "docs/art/reviews/README.md").read_text(encoding="utf-8")
    rows = readme.split("## Round file template")[0]
    assert "| weapon r1 | 2026-12-11 |" in rows and "[2026-12-11-weapon-r1.md]" in rows
    for img in entry["images"]:                                   # Q-122: one committed pair, small JPEGs
        p = repo.root / img
        assert p.suffix == ".jpg" and p.stat().st_size <= st["committedPair"]["maxBytes"]
        assert max(Image.open(p).size) <= st["committedPair"]["maxPx"]
    assert len(entry["images"]) == 2

    log = json.loads((data / "review-log.json").read_text(encoding="utf-8"))
    assert log["rounds"][-1]["round"] == "weapon-r1"
    assert {i["id"]: i["verdict"] for i in log["rounds"][-1]["items"]}["wpn_dense"] == "reject"

    ledger = (repo.root / "docs/art/licenses.md").read_text(encoding="utf-8")
    assert "wpn_clean.glb`) | test | - | own work | 2026-12-11 | - · review weapon-r1: accept |" in ledger
    assert "review weapon-r1: reject" in ledger

    waivers = json.loads((data / "lint-waivers.json").read_text(encoding="utf-8"))["waivers"]
    row = next(w for w in waivers if w["asset"] == "wpn_dense")
    assert row["approvedBy"].startswith("rejected") and "rebuild under 300" in row["review"]
    # a rejected waiver stops waiving: the gate fails the asset until it's fixed
    results, _ = lint_core.run([str(repo.art / "weapons/wpn_dense.glb")], ctx=ctx_for(repo, data), only={"triangles"})
    assert results[0].failed

    with pytest.raises(review.ReviewError, match="already in the review log"):
        review.record("weapon-r1", reply, ctx=ctx_for(repo, data), st=st, log=lambda *_: None)
    _, m2 = sheet(mini, ["weapon"])
    assert m2["round"] == "weapon-r2"


def test_waive_verdict_logs_a_waiver_and_accept_approves_one(mini):
    repo, data, st = mini
    w = json.loads((data / "lint-waivers.json").read_text(encoding="utf-8"))
    w["waivers"] = [x for x in w["waivers"] if x["asset"] != "wpn_dense"]           # wpn_dense now fails unwaived
    (data / "lint-waivers.json").write_text(json.dumps(w), encoding="utf-8")
    sheet(mini, ["wpn_dense"], batch="dense")
    review.record("dense-r1", "waive wpn_dense: kit build, approved", date="2026-12-12", ctx=ctx_for(repo, data), st=st,
                  log=lambda *_: None)
    rows = json.loads((data / "lint-waivers.json").read_text(encoding="utf-8"))["waivers"]
    added = next(x for x in rows if x["asset"] == "wpn_dense")
    assert added["lint"] == "triangles" and added["approvedBy"] == "user (review dense-r1)"
    assert added["reason"] == "kit build, approved"

    sheet(mini, ["waivers"])
    review.record("waivers-r1", "accept all", date="2026-12-12", ctx=ctx_for(repo, data), st=st, log=lambda *_: None)
    rows = json.loads((data / "lint-waivers.json").read_text(encoding="utf-8"))["waivers"]
    assert next(x for x in rows if x["asset"] == "wpn_gone")["approvedBy"] == "user (review waivers-r1)"


# ---------------------------------------------------------------- the real data

def test_golden_set_exists_in_the_shipped_art():
    ctx = lint_core.Context()
    st = review.settings()
    models, _ = review.golden_assets(ctx, st)
    assert sorted(a.stem for a in models if a.path.parent.name != "ref") == sorted(st["golden"])


def test_real_pending_waivers_become_review_items(tmp_path):
    ctx = lint_core.Context()
    st = review.settings()
    st["workRoot"] = str(tmp_path / "work")
    st["log"] = str(tmp_path / "log.json")
    for w in ctx.waivers[::6]:                      # real rows, reopened here: the live file may have none pending
        w["approvedBy"] = "pending: test"
    pending = [w for w in ctx.waivers if str(w.get("approvedBy", "")).startswith("pending")]
    assert pending
    _, m = review.build(["waivers"], ctx=ctx, st=st, log=lambda *_: None)
    assert len(m["items"]) == len(pending)
    assert all(i["matches"] for i in m["items"]), [i["id"] for i in m["items"] if not i["matches"]]
