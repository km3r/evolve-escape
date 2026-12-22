"""assetgen lint (style guide section 18, N1 Issue 16): each lint bites on a small procedural fixture, a clean
fixture passes it, and every shipped asset passes or carries a logged waiver."""

import json

import numpy as np
import pytest
from PIL import Image, ImageDraw

from assetgen.lint import core
from lintfix import Builder, MiniRepo, box, png_bytes

GREY = "#9097A0"        # pal grey (L* ~62)
CHARCOAL = "#2B2D35"
LIGHT_GREY = "#B8BEC6"
HOSTILE = "#FF2D55"
CRYO = "#9FE8FF"


@pytest.fixture
def repo(tmp_path):
    return MiniRepo(tmp_path)


def lint_run(repo, targets, overrides=None, only=None, machines=()):
    ctx = core.Context(repo=repo.root)
    ctx.waivers = []                                  # the real waivers must not hide a fixture's failure
    ctx.lint["classOverrides"] = dict(overrides or {})
    ctx.lint["rig"]["machines"] = list(machines)
    results, _ = core.run([str(t) for t in targets], ctx=ctx, only=only)
    return {r.asset.stem: r for r in results}


def status(result, lint_id):
    got = [f.status for f in result.findings if f.lint == lint_id]
    assert got, f"{lint_id} did not run on {result.asset.stem}: {[f.lint for f in result.findings]}"
    return "fail" if "fail" in got else ("warn" if "warn" in got else got[0])


def weapon(colour=GREY, accent=CRYO, div=1, length=0.8):
    b = Builder()
    body = b.material("pal_body", colour)
    glow = b.material("pal_glow", accent, emissive=True)
    b.add(box(-length / 2, length / 2, 0, 0.15, -0.06, 0.06, div), body)
    b.add(box(length / 2 - 0.1, length / 2, 0.15, 0.2, -0.03, 0.03), glow)
    return b


def creature(joints=("body", "head", "leg_L", "leg_R"), colours=("#7D6A8F",), hostile=True, size=0.8, height=0.6):
    b = Builder()
    m = b.material("pal_mutant", colours[0])
    b.add(box(-size / 2, size / 2, 0, height, -size / 2, size / 2), m)
    if hostile:
        h = b.material("pal_hostile", HOSTILE, emissive=True)
        b.add(box(-0.1, 0.1, height, height + 0.05, size / 2 - 0.1, size / 2), h)
    b.joints = list(joints)
    return b


# ---------------------------------------------------------------- one failing fixture per lint

def test_triangles(repo):
    ok = repo.glb("weapons", "wpn_lean.glb", weapon())
    bad = repo.glb("weapons", "wpn_dense.glb", weapon(div=20))           # 12 + 800 top-grid triangles > 600
    r = lint_run(repo, [ok, bad], only={"triangles"})
    assert status(r["wpn_lean"], "triangles") == "pass"
    assert status(r["wpn_dense"], "triangles") == "fail"


def test_materials(repo):
    b = weapon()
    for i in range(4):
        b.add(box(0, 0.1, 0.2, 0.25 + i * 0.01, 0, 0.1), b.material(f"pal_x{i}", GREY))
    b.add(box(0, 0.1, 0.3, 0.35, 0, 0.1), b.material("Material_0", GREY))    # not a pal_ swatch
    bad = repo.glb("weapons", "wpn_many.glb", b)
    r = lint_run(repo, [bad], only={"materials"})
    assert status(r["wpn_many"], "materials") == "fail"
    msg = next(f.message for f in r["wpn_many"].findings if f.lint == "materials")
    assert "7 materials > 4" in msg and "Material_0" in msg


def test_size_and_footprint(repo):
    ok = repo.glb("enemies", "enm_small.glb", creature(size=0.8, height=0.5))        # P = 0.25 + 0.69
    big = repo.glb("enemies", "enm_huge.glb", creature(size=3.0, height=2.5))
    repo.enemy("small", "res://art/enemies/enm_small.glb", radius=0.4)
    repo.enemy("huge", "res://art/enemies/enm_huge.glb", radius=0.4)               # footprint 1.5 vs radius 0.4
    r = lint_run(repo, [ok, big], {"enm_small": "enemy-swarm", "enm_huge": "enemy-swarm"}, only={"size", "footprint"})
    assert status(r["enm_small"], "size") == "pass" and status(r["enm_huge"], "size") == "fail"
    assert status(r["enm_small"], "footprint") == "pass" and status(r["enm_huge"], "footprint") == "warn"


def test_pivot(repo):
    b = Builder()
    b.add(box(-0.2, 0.2, 0.3, 0.6, 0.2, 0.6), b.material("pal_grey", GREY))      # floating and off-centre
    bad = repo.glb("kit", "env_lab-float.glb", b)
    ok = repo.glb("kit", "env_lab-crate.glb", weapon())
    r = lint_run(repo, [ok, bad], only={"pivot"})
    assert status(r["env_lab-crate"], "pivot") == "pass"
    assert status(r["env_lab-float"], "pivot") == "fail"


def test_palette_flat_and_textured(repo):
    off = repo.glb("weapons", "wpn_offpal.glb", weapon(colour="#3A7F2B"))         # not a swatch
    tex = Builder()
    tex.add(box(-0.3, 0.3, 0, 1.7, -0.2, 0.2), tex.material("textured", "#FFFFFF"),
            uv=np.tile([[0.1, 0.1]], (8, 1)))
    noise = np.random.default_rng(1).integers(0, 256, (64, 64, 3), dtype=np.uint8)
    tex.image = png_bytes(Image.fromarray(noise).convert("RGBA"))
    noisy = repo.glb("characters", "chr_noisy.glb", tex)
    ok = repo.glb("weapons", "wpn_onpal.glb", weapon())
    r = lint_run(repo, [off, noisy, ok], only={"palette"})
    assert status(r["wpn_onpal"], "palette") == "pass"
    assert status(r["wpn_offpal"], "palette") == "fail"
    assert status(r["chr_noisy"], "palette") == "fail"


def test_mini_bosses_may_use_more_colours(repo):
    def seven():
        b = creature()
        for i, h in enumerate(("#474B55", "#6B707A", "#5E4E72", "#6A4A35", "#4F807C")):
            b.add(box(i * 0.05, i * 0.05 + 0.04, 0.6, 0.7, 0, 0.1), b.material(f"pal_{i}", h))
        return b
    boss, mob = repo.glb("bosses", "bos_seven.glb", seven()), repo.glb("enemies", "enm_seven.glb", seven())
    r = lint_run(repo, [boss, mob], {"bos_seven": "miniboss", "enm_seven": "enemy-mid"}, only={"palette"})
    assert status(r["bos_seven"], "palette") == "pass"
    assert status(r["enm_seven"], "palette") == "fail"


def test_reserved_hues(repo):
    red = repo.glb("weapons", "wpn_red.glb", weapon(accent=HOSTILE))             # hostile glow on a weapon
    gold = repo.glb("weapons", "wpn_gold.glb", weapon(accent="#FFC83D"))         # pickup gold on a weapon
    blind = repo.glb("enemies", "enm_blind.glb", creature(hostile=False))         # enemy without a hostile accent
    ok = repo.glb("enemies", "enm_eyes.glb", creature())
    r = lint_run(repo, [red, gold, blind, ok], {"enm_blind": "enemy-swarm", "enm_eyes": "enemy-swarm"}, only={"reserved"})
    assert status(r["wpn_red"], "reserved") == "fail"
    assert status(r["wpn_gold"], "reserved") == "fail"
    assert status(r["enm_blind"], "reserved") == "fail"
    assert status(r["enm_eyes"], "reserved") == "pass"


def test_value_band(repo):
    dark = repo.glb("weapons", "wpn_dark.glb", weapon(colour=CHARCOAL))           # L* ~18 < 45
    ok = repo.glb("weapons", "wpn_mid.glb", weapon(colour=GREY))
    r = lint_run(repo, [dark, ok], only={"value"})
    assert status(r["wpn_mid"], "value") == "pass"
    assert status(r["wpn_dark"], "value") == "fail"


def test_silhouette_iou(repo):
    a = repo.glb("weapons", "wpn_twin-a.glb", weapon())
    b = repo.glb("weapons", "wpn_twin-b.glb", weapon(colour=LIGHT_GREY))         # same shape, other colour
    disc = Builder()
    disc.add(box(-0.2, 0.2, 0, 0.6, -0.2, 0.2), disc.material("pal_grey", GREY))
    c = repo.glb("weapons", "wpn_block.glb", disc)
    r = lint_run(repo, [a, b, c], only={"silhouette"})
    assert status(r["wpn_twin-a"], "silhouette") == "fail"
    assert status(r["wpn_block"], "silhouette") == "pass"


def test_silhouette_enemy_vs_character(repo):
    chr_ = creature(joints=(), hostile=False)
    chr_.joints = ["root", "hips", "spine", "chest", "head", "thigh.L", "thigh.R", "shin.L", "shin.R", "upperarm.L",
                   "upperarm.R", "forearm.L", "forearm.R"]
    c = repo.glb("characters", "chr_cube.glb", chr_)
    e = repo.glb("enemies", "enm_cube.glb", creature())
    r = lint_run(repo, [c, e], {"enm_cube": "enemy-mid"}, only={"silhouette"})
    assert status(r["enm_cube"], "silhouette") == "fail"
    assert "max 0.7" in next(f.message for f in r["enm_cube"].findings if f.lint == "silhouette")


def test_smallest_shape(repo):
    b = Builder()
    m = b.material("pal_grey", GREY)
    b.add(box(-0.1, 0.1, 0, 0.1, -0.1, 0.1), m)
    b.add(box(-0.01, 0.01, 0.1, 1.2, -0.01, 0.01), m)                            # a thin antenna = most of the height
    spike = repo.glb("weapons", "wpn_antenna.glb", b)
    ok = repo.glb("weapons", "wpn_brick.glb", weapon())
    r = lint_run(repo, [spike, ok], only={"smallest-shape"})
    assert status(r["wpn_brick"], "smallest-shape") == "pass"
    assert status(r["wpn_antenna"], "smallest-shape") == "warn"


def test_rig_names(repo):
    bad = repo.glb("enemies", "enm_oddrig.glb", creature(joints=("body", "hips", "leg_L0")))
    ok = repo.glb("enemies", "enm_goodrig.glb", creature(joints=("body", "leg_L0", "leg_R0", "head")))
    repo.enemy("goodrig", "res://art/enemies/enm_goodrig.glb", 0.4,
               creature={"bones": [{"bone": "leg_L0"}, {"bone": "tail"}]})        # the rig map names a missing node
    r = lint_run(repo, [bad, ok], {"enm_oddrig": "enemy-swarm", "enm_goodrig": "enemy-swarm"}, only={"rig"})
    assert status(r["enm_oddrig"], "rig") == "fail"
    msg = next(f.message for f in r["enm_goodrig"].findings if f.lint == "rig")
    assert status(r["enm_goodrig"], "rig") == "fail" and "tail" in msg and "names outside" not in msg


def test_rig_four_legs_and_machines(repo):
    legs = repo.glb("enemies", "enm_fourlegs.glb", creature(joints=("body", "leg_FL", "leg_FR", "leg_HL", "leg_HR")))
    turret = ("base", "turret", "barrel", "leg_C", "sock_muzzle")
    machine = repo.glb("enemies", "enm_gun.glb", creature(joints=turret))
    unmarked = repo.glb("enemies", "enm_plaingun.glb", creature(joints=turret))
    tailed = repo.glb("enemies", "enm_tailgun.glb", creature(joints=("base", "tail")))
    rigid = repo.glb("enemies", "enm_block.glb", creature(joints=()))
    boneless = repo.glb("enemies", "enm_blob.glb", creature(joints=()))
    paths = [legs, machine, unmarked, tailed, rigid, boneless]
    r = lint_run(repo, paths, {p.stem: "enemy-mid" for p in paths}, only={"rig"}, machines=["enm_gun", "enm_tailgun", "enm_block"])
    got = {p.stem: status(r[p.stem], "rig") for p in paths}
    assert got == {"enm_fourlegs": "pass", "enm_gun": "pass", "enm_plaingun": "fail", "enm_tailgun": "fail",
                   "enm_block": "pass", "enm_blob": "fail"}


def test_rig_character_needs_the_biped(repo):
    b = creature(joints=("root", "hips", "spine"), hostile=False)
    p = repo.glb("characters", "chr_partial.glb", b)
    r = lint_run(repo, [p], only={"rig"})
    assert status(r["chr_partial"], "rig") == "fail"
    assert "missing" in next(f.message for f in r["chr_partial"].findings if f.lint == "rig")


def test_uvs(repo):
    b = Builder()
    pos, tris = box(-0.3, 0.3, 0, 1.7, -0.2, 0.2)
    uv = np.array([[0.1, 0.1], [1.6, 0.2], [0.2, 1.9], [0.9, 0.9], [0.4, 0.4], [0.5, 0.6], [0.6, 0.5], [0.7, 0.7]])
    b.add((pos, tris), b.material("textured", "#FFFFFF"), uv=uv)
    b.image = png_bytes(Image.new("RGBA", (64, 64), (144, 151, 160, 255)))
    p = repo.glb("characters", "chr_uvs.glb", b)
    r = lint_run(repo, [p], only={"uv"})
    assert status(r["chr_uvs"], "uv") == "warn"
    assert "outside 0-1" in next(f.message for f in r["chr_uvs"].findings if f.lint == "uv")


def test_biome_accent(repo, tmp_path):
    pal = {"swatches": [{"id": "moss", "hex": "#2F3A2C", "biome": "overgrown"},
                        {"id": "spore-blue", "hex": "#4F8AFF", "biome": "overgrown", "emissive": True},   # ~P1 blue
                        {"id": "reactor", "hex": "#7FA8B8", "biome": "core", "role": "accent"}]}
    p = tmp_path / "biome-palette.json"
    p.write_text(json.dumps(pal), encoding="utf-8")
    r = lint_run(repo, [p], only={"biome-accent"})
    f = next(f for f in r["biome-palette"].findings if f.lint == "biome-accent")
    assert f.status == "fail" and "spore-blue" in f.message and "moss" not in f.message


def _icon(draw_fn, size=256):
    img = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(img), size)
    return png_bytes(img)


def test_icon_stroke(repo):
    def hair(d, s):                                            # 1 px lines at 256 = far under 2 px at 22 px
        for k in range(5):
            d.line([(70 + k * 25, 60), (70 + k * 25, 196)], fill=(255, 255, 255, 255), width=2)

    def bold(d, s):
        d.ellipse([60, 60, 196, 196], fill=(255, 255, 255, 255))

    thin = repo.file("icons", "ico_item_hair.png", _icon(hair))
    ok = repo.file("icons", "ico_item_bold.png", _icon(bold))
    r = lint_run(repo, [thin, ok], only={"icon-stroke"})
    assert status(r["ico_item_bold"], "icon-stroke") == "pass"
    assert status(r["ico_item_hair"], "icon-stroke") == "fail"


def test_icon_dhash(repo):
    def bar(d, s):
        d.rectangle([40, 100, 216, 156], fill=(255, 255, 255, 255))
        d.polygon([(40, 100), (128, 40), (216, 100)], fill=(159, 232, 255, 255))

    a = repo.file("icons", "ico_item_one.png", _icon(bar))
    b = repo.file("icons", "ico_item_two.png", _icon(bar))
    r = lint_run(repo, [a, b], only={"icon-dhash"})
    assert status(r["ico_item_one"], "icon-dhash") == "fail"


def test_icon_dhash_against_markers(repo):
    def dot(d, s):
        d.ellipse([46, 46, 210, 210], fill=(255, 255, 255, 255))   # a solid circle = the P1 marker

    p = repo.file("icons", "ico_item_dot.png", _icon(dot))
    r = lint_run(repo, [p], only={"icon-dhash"})
    assert status(r["ico_item_dot"], "icon-dhash") == "fail"
    assert "marker circle" in next(f.message for f in r["ico_item_dot"].findings if f.lint == "icon-dhash")


def test_icon_fill(repo):
    def speck(d, s):
        d.ellipse([118, 118, 138, 138], fill=(255, 255, 255, 255))

    def dim(d, s):
        d.rectangle([20, 20, 236, 236], fill=(30, 34, 44, 255))   # close to the card colour

    small = repo.file("icons", "ico_wpn_speck.png", _icon(speck))
    low = repo.file("icons", "ico_wpn_dim.png", _icon(dim))
    r = lint_run(repo, [small, low], only={"icon-fill"})
    assert "fills" in next(f.message for f in r["ico_wpn_speck"].findings if f.lint == "icon-fill")
    assert "contrast" in next(f.message for f in r["ico_wpn_dim"].findings if f.lint == "icon-fill")


def test_file_size(repo):
    big = repo.file("kit", "env_lab-huge.glb", b"\0" * (10 * 2 ** 20 + 1))
    r = lint_run(repo, [big], only={"file-size"})
    assert status(r["env_lab-huge"], "file-size") == "fail"


def test_name(repo):
    caps = repo.glb("weapons", "wpn_Rail_Gun.glb", weapon())
    wrong = repo.glb("weapons", "enm_stray.glb", weapon())                          # enemy prefix in weapons/
    unknown = repo.glb("weapons", "gun_thing.glb", weapon())
    ok = repo.glb("weapons", "wpn_rail-gun_v2.glb", weapon())
    r = lint_run(repo, [caps, wrong, unknown, ok], only={"name"})
    assert status(r["wpn_rail-gun_v2"], "name") == "pass"
    for stem in ("wpn_Rail_Gun", "enm_stray", "gun_thing"):
        assert status(r[stem], "name") == "fail", stem


def test_provenance(repo):
    ok = repo.glb("weapons", "wpn_logged.glb", weapon())
    bad = repo.glb("weapons", "wpn_orphan.glb", weapon(), ledger=False)
    r = lint_run(repo, [ok, bad], only={"provenance"})
    assert status(r["wpn_logged"], "provenance") == "pass"
    assert status(r["wpn_orphan"], "provenance") == "fail"


def test_waiver_turns_a_failure_into_a_logged_pass(repo):
    bad = repo.glb("weapons", "wpn_dense.glb", weapon(div=20))
    ctx = core.Context(repo=repo.root)
    ctx.waivers = [{"asset": "wpn_dense", "lint": "triangles", "reason": "test", "approvedBy": "test", "date": "2026-12-11"}]
    results, _ = core.run([str(bad)], ctx=ctx, only={"triangles"})
    assert not results[0].failed and results[0].findings[0].status == "waived"
    assert not core.unused_waivers(ctx)


def test_every_lint_has_a_data_level():
    from assetgen.lint import checks  # noqa: F401
    levels = core.Context().lint["levels"]
    for lid in core.LINTS:
        assert lid in levels, lid


# ---------------------------------------------------------------- the shipped set

def test_shipped_assets_pass_or_are_waived():
    results, ctx = core.run(["all"])
    failed = [(r.asset.stem, f.lint, f.message) for r in results for f in r.findings if f.status == "fail"]
    assert not failed, "\n".join(map(str, failed))
    for w in ctx.waivers:
        assert {"asset", "lint", "reason", "approvedBy", "date"} <= set(w), w
    assert not core.unused_waivers(ctx), core.unused_waivers(ctx)
