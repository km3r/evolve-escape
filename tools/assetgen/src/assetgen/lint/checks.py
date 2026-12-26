"""The lints of docs/art/style-guide.md section 18, one plug-in per ID (see core.lint). Numbers in comments are the
section 18 rows. Each returns Findings; thresholds come from Context (the data homes), never from constants here.
"""

from __future__ import annotations

import math
import re

import numpy as np
from PIL import Image, ImageDraw

from . import raster
from .color import contrast, delta_e2000, hex_lab, hex_rgb, linear_to_srgb, nearest, srgb_to_lab, srgb_to_linear
from .core import NAME_RE, Asset, Context, Finding, lint


def _ok(lid, msg=""):
    return Finding(lid, "pass", msg)


def _bad(ctx: Context, lid, msg):
    return Finding(lid, ctx.level(lid), msg)


def is_model(a: Asset, ctx: Context) -> bool:
    return a.kind == "model"


def has_class(a: Asset, ctx: Context) -> bool:
    return a.kind == "model" and a.cls is not None


# ---------------------------------------------------------------- surface colours

def _atlas_names(ctx: Context) -> set[str]:
    return set(ctx.lint.get("paletteAtlasImages", []))


def _image_name(model, index) -> str:
    img = model.images[index]
    return img.get("name") or img.get("uri", f"image_{index}")


def is_atlas(a: Asset, ctx: Context, image_index) -> bool:
    return image_index is not None and _image_name(a.model, image_index) in _atlas_names(ctx)


def _texture_array(a: Asset, index: int) -> np.ndarray:
    key = ("tex", index)
    if key not in a.cache:
        a.cache[key] = np.asarray(a.model.image(index), np.float64) / 255.0
    return a.cache[key]


def _sample(tex: np.ndarray, uv: np.ndarray) -> np.ndarray:
    """Nearest texel at UVs (N,2), wrapping; glTF v runs top-down in image space."""
    h, w = tex.shape[:2]
    x = np.floor((uv[:, 0] % 1.0) * w).astype(int).clip(0, w - 1)
    y = np.floor((uv[:, 1] % 1.0) * h).astype(int).clip(0, h - 1)
    return tex[y, x]


def texel_rgb(a: Asset, mat, uv: np.ndarray) -> np.ndarray:
    """sRGB colour of a textured material at UVs (N,2): the texel times the base colour."""
    texel = _sample(_texture_array(a, mat.base_texture), uv)[:, :3]
    return linear_to_srgb(srgb_to_linear(texel) * np.array(mat.base[:3]))


def surface(a: Asset, ctx: Context) -> dict:
    """Per-triangle sRGB colour, emissive flag, and whether it comes from a full (non-atlas) texture."""
    if "surface" in a.cache:
        return a.cache["surface"]
    m = a.model
    n = len(m.tris)
    rgb = np.ones((n, 3))
    emissive = np.zeros(n, bool)
    textured = np.zeros(n, bool)
    for mi in np.unique(m.tri_material):
        sel = m.tri_material == mi
        if mi < 0:
            continue
        mat = m.materials[mi]
        base = np.array(mat.base[:3])
        if mat.base_texture is not None and m.tri_uv is not None:
            rgb[sel] = texel_rgb(a, mat, np.nan_to_num(m.tri_uv[sel].mean(1)))
            textured[sel] = not is_atlas(a, ctx, mat.base_texture)
        elif mat.base == (1, 1, 1, 1) and mat.is_emissive and max(mat.emissive) > 0:
            rgb[sel] = linear_to_srgb(np.array(mat.emissive))
        else:
            rgb[sel] = linear_to_srgb(base)
        emissive[sel] = mat.is_emissive
    out = {"rgb": rgb, "lab": srgb_to_lab(rgb), "emissive": emissive, "textured": textured}
    a.cache["surface"] = out
    return out


def flat_colours(a: Asset, ctx: Context) -> list[tuple[np.ndarray, bool]]:
    """Distinct (Lab, emissive) colours of the non-textured surfaces, to 0.5 dE."""
    s = surface(a, ctx)
    keep = ~s["textured"]
    out: list[tuple[np.ndarray, bool]] = []
    for lab, em in zip(s["lab"][keep], s["emissive"][keep]):
        if not any(e == em and float(delta_e2000(lab, l2)) < 0.5 for l2, e in out):
            out.append((lab, bool(em)))
    return out


def body_textures(a: Asset, ctx: Context) -> list[int]:
    return sorted({mat.base_texture for mat in a.model.materials
                   if mat.base_texture is not None and not is_atlas(a, ctx, mat.base_texture)})


def texel_colours(a: Asset, index: int) -> tuple[np.ndarray, np.ndarray]:
    """Unique sRGB colours of a texture's opaque texels and their counts."""
    key = ("texels", index)
    if key not in a.cache:
        img = np.asarray(a.model.image(index))
        px = img[img[..., 3] > 0][:, :3].astype(np.int64)
        packed = (px[:, 0] << 16) | (px[:, 1] << 8) | px[:, 2]
        u, counts = np.unique(packed, return_counts=True)
        rgb = np.stack([(u >> 16) & 255, (u >> 8) & 255, u & 255], 1) / 255.0
        a.cache[key] = (rgb, counts)
    return a.cache[key]


def palette_labs(ctx: Context, cls: str | None = None) -> tuple[np.ndarray, list[dict]]:
    sw = ctx.swatches
    return np.array([hex_lab(s["hex"]) for s in sw]), sw


# ---------------------------------------------------------------- 1 triangles

@lint("triangles", "1", "tri", lambda a, c: has_class(a, c) and "triangles" in a.class_def)
def _triangles(a: Asset, ctx: Context):
    n, cap = a.model.triangle_count, a.class_def["triangles"]
    if n <= cap:
        return [_ok("triangles", f"{n} <= {cap}")]
    return [_bad(ctx, "triangles", f"{n:,} triangles > the {a.cls} budget {cap:,}")]


# ---------------------------------------------------------------- 2 materials and textures

@lint("materials", "2", "mat", lambda a, c: has_class(a, c) and "materials" in a.class_def)
def _materials(a: Asset, ctx: Context):
    m = a.model
    used = sorted({int(i) for i in np.unique(m.tri_material) if i >= 0})
    out = []
    cap = a.class_def["materials"]
    if len(used) > cap:
        out.append(f"{len(used)} materials > {cap} for {a.cls}")
    bad_names = [m.materials[i].name for i in used
                 if m.materials[i].base_texture is None or is_atlas(a, ctx, m.materials[i].base_texture)
                 if not m.materials[i].name.startswith("pal_")]
    if bad_names:
        out.append(f"non-palette materials {bad_names} (flat colours must be pal_* swatches)")
    limit = a.class_def.get("shipped_texture", 0)
    for i in range(len(m.images)):
        name = _image_name(m, i)
        if name in _atlas_names(ctx):
            continue
        w, h = m.image_size(i)
        if limit <= 0:
            out.append(f"image texture {name} ({w}x{h}) on a flat-colour class")
        elif max(w, h) > limit:
            out.append(f"texture {name} {w}x{h} > {limit} px")
    return [_bad(ctx, "materials", "; ".join(out))] if out else [_ok("materials", f"{len(used)} <= {cap}")]


# ---------------------------------------------------------------- 3 size class, 4 pivot, 5 footprint

@lint("size", "3", "siz", lambda a, c: has_class(a, c) and "size" in a.class_def)
def _size(a: Asset, ctx: Context):
    lo, hi = a.class_def["size"]
    tol = ctx.lint["size"]["tolerance"]
    t = a.display_tris
    if a.class_def.get("size_measure") == "height":
        v, what = float(t[..., 1].max() - t[..., 1].min()), "height"
    else:
        pitch = math.radians(ctx.lint["camera"]["pitch"])
        ext = t.reshape(-1, 3).max(0) - t.reshape(-1, 3).min(0)        # bounds at the presentation yaw
        v = float(ext[1] * math.cos(pitch) + ext[2] * math.sin(pitch))
        what = "projected height P = h cos60 + d sin60"
    msg = f"{what} {v:.2f} u at scale {a.display_scale:.3g}; {a.cls} range {lo}-{hi} u +-{tol:.0%}"
    if lo * (1 - tol) <= v <= hi * (1 + tol):
        return [_ok("size", msg)]
    return [_bad(ctx, "size", msg)]


@lint("pivot", "4", "piv", is_model)
def _pivot(a: Asset, ctx: Context):
    t = a.model.tris * a.display_scale
    if not len(t):
        return [_bad(ctx, "pivot", "no triangles")]
    lo, hi = t.reshape(-1, 3).min(0), t.reshape(-1, 3).max(0)
    p = ctx.lint["pivot"]
    off = math.hypot((lo[0] + hi[0]) / 2, (lo[2] + hi[2]) / 2)
    out = []
    if abs(lo[1]) > p["ground"]:
        out.append(f"lowest vertex y = {lo[1]:+.3f} u (feet must sit at 0 +- {p['ground']})")
    if off > p["centre"]:
        out.append(f"footprint centre {off:.2f} u from the origin (max {p['centre']})")
    return [_bad(ctx, "pivot", "; ".join(out))] if out else [_ok("pivot")]


@lint("footprint", "5", "fpr", lambda a, c: is_model(a, c) and a.sim_radius is not None)
def _footprint(a: Asset, ctx: Context):
    t = a.model.tris.reshape(-1, 3) * a.display_scale
    size = t.max(0) - t.min(0)
    r = max(size[0], size[2]) / 2
    ratio = r / a.sim_radius
    tol = ctx.lint["footprintTolerance"]
    msg = f"footprint radius {r:.2f} u vs sim radius {a.sim_radius} ({ratio - 1:+.0%})"
    return [_ok("footprint", msg) if abs(ratio - 1) <= tol else _bad(ctx, "footprint", msg + f", tolerance +-{tol:.0%}")]


# ---------------------------------------------------------------- 6 palette

# hero: smooth vertex colours blended from the shipped model's swatches; that model is the one checked.
@lint("palette", "6", "pal", lambda a, c: has_class(a, c) and a.cls not in ("vfx", "hero"))
def _palette(a: Asset, ctx: Context):
    p = ctx.lint["palette"]
    labs, sw = palette_labs(ctx)
    out = []
    flats = flat_colours(a, ctx)
    if flats:
        idx, de = nearest(np.array([l for l, _ in flats]), labs)
        off = [f"{sw[i]['id']}+{d:.1f}" for i, d in zip(idx, de) if d > p["flatMaxDeltaE"]]
        if off:
            out.append(f"flat colours off the palette (nearest swatch + dE): {off}")
        n = len({int(i) for i in idx})
        most = p.get("flatMaxColoursByClass", {}).get(a.cls, p["flatMaxColours"])
        if not body_textures(a, ctx) and n > most:
            out.append(f"{n} colours > {most}")
    for ti in body_textures(a, ctx):
        rgb, counts = texel_colours(a, ti)
        _, de = nearest(srgb_to_lab(rgb), labs)
        frac = counts[de <= p["texturedMaxDeltaE"]].sum() / max(1, counts.sum())
        if frac < p["texturedMinFraction"]:
            out.append(f"texture {_image_name(a.model, ti)}: {frac:.1%} of texels within dE {p['texturedMaxDeltaE']} "
                       f"of a swatch (needs {p['texturedMinFraction']:.0%})")
    return [_bad(ctx, "palette", "; ".join(out))] if out else [_ok("palette")]


# ---------------------------------------------------------------- 7 reserved hues

def _hostile_accent_present(a: Asset, ctx: Context, hostile_lab) -> bool:
    r = ctx.lint["reserved"]
    s = surface(a, ctx)
    if s["emissive"].any() and (delta_e2000(s["lab"][s["emissive"]], hostile_lab) <= r["accentMatchDeltaE"]).any():
        return True
    for e in a.presentation:
        if e.get("accents"):
            col = e.get("accentColor") or ctx.content_palette.get("hostile")
            if col and float(delta_e2000(hex_lab(col), hostile_lab)) <= r["accentMatchDeltaE"]:
                return True
    return False


@lint("reserved", "7", "res", lambda a, c: has_class(a, c) and a.cls != "hero")
def _reserved(a: Asset, ctx: Context):
    r = ctx.lint["reserved"]
    hostile_hex = ctx.content_palette.get("hostile")
    hostile_sw = ctx.swatch(r["hostileSwatch"]) or {}
    gold_sw = ctx.swatch(r["goldSwatch"]) or {}
    out = []
    flats = flat_colours(a, ctx)
    checks = []
    if hostile_hex and a.cls not in hostile_sw.get("use", []):
        checks.append(("hostile", hex_lab(hostile_hex), r["emissiveMinDeltaE"], r["otherMinDeltaE"]))
    if gold_sw and a.cls not in gold_sw.get("use", []):
        checks.append(("gold", hex_lab(gold_sw["hex"]), r["goldMinDeltaE"], r["goldMinDeltaE"]))
    for name, ref, em_min, other_min in checks:
        for lab, em in flats:
            d = float(delta_e2000(lab, ref))
            lim = em_min if em else other_min
            if d < lim:
                out.append(f"{'emissive ' if em else ''}colour dE {d:.1f} from reserved {name} (min {lim}; "
                           f"{name} is only for {', '.join((hostile_sw if name == 'hostile' else gold_sw).get('use', [])) or 'nothing'})")
        for ti in body_textures(a, ctx):
            rgb, counts = texel_colours(a, ti)
            close = delta_e2000(srgb_to_lab(rgb), ref) < other_min
            frac = counts[close].sum() / max(1, counts.sum())
            if frac > r["textureMaxFraction"]:
                out.append(f"{frac:.2%} of texture texels within dE {other_min} of reserved {name}")
    if a.cls in r["hostileAccentClasses"] and hostile_hex and not _hostile_accent_present(a, ctx, hex_lab(hostile_hex)):
        out.append("no hostile emissive accent (a pal_hostile glow swatch or presentation accents)")
    return [_bad(ctx, "reserved", "; ".join(out))] if out else [_ok("reserved")]


# ---------------------------------------------------------------- 8 value band

def _value_band(a: Asset, ctx: Context):
    bands = ctx.master.get("lint_value_bands", {})
    if a.cls == "stage-kit" or a.cls == "shop-kit":
        return ("obstacle", bands.get("obstacle")) if a.is_obstacle else (None, None)
    return a.cls, bands.get(a.cls or "")


def value_stats(a: Asset, ctx: Context) -> tuple[float, float, float] | None:
    """(median, p20, p80) L* of non-emissive pixels in an unlit albedo render from the game camera."""
    if "value" in a.cache:
        return a.cache["value"]
    s = surface(a, ctx)
    t = a.display_tris
    pitch = ctx.lint["camera"]["pitch"]
    h = raster.projected_height(t, pitch)
    ppu = max(ctx.lint["value"]["pxPerU"], 128 / max(h, 1e-3))
    vals = np.where(s["emissive"], -1.0, s["lab"][:, 0])
    img, mask = raster.colour_render(t, vals, ppu, pitch_deg=pitch)
    px = img[mask & (img >= 0)]
    a.cache["value"] = None if not len(px) else (float(np.median(px)), float(np.percentile(px, 20)),
                                                  float(np.percentile(px, 80)))
    return a.cache["value"]


@lint("value", "8", "val", lambda a, c: has_class(a, c) and _value_band(a, c)[1] is not None)
def _value(a: Asset, ctx: Context):
    key, band = _value_band(a, ctx)
    st = value_stats(a, ctx)
    if st is None:
        return [_bad(ctx, "value", "no non-emissive pixels")]
    med, p20, p80 = st
    out = []
    msg = f"median L* {med:.0f} ({key} band {band[0]}-{band[1]}; unlit albedo)"
    if not band[0] <= med <= band[1]:
        out.append(_bad(ctx, "value", msg))
    else:
        out.append(_ok("value", msg))
    split = ctx.master["lint_value_bands"].get("split")
    if split is not None and p80 - p20 < split:
        out.append(_bad(ctx, "value-split", f"light/dark split p80-p20 = {p80 - p20:.0f} L* < {split}"))
    vb = ctx.master["lint_value_bands"].get("implant_vs_bodies")
    if a.cls == "implant" and vb:
        for body in vb["bodies"]:
            peer = next((p for p in ctx.peers if p.stem == body and p.kind == "model"), None)
            ps = value_stats(peer, ctx) if peer else None
            if ps and abs(ps[0] - med) < vb["min_diff"]:
                out.append(_bad(ctx, "value", f"median L* {med:.0f} within {vb['min_diff']} of {body}'s body ({ps[0]:.0f})"))
    return out


# ---------------------------------------------------------------- 9 silhouette IoU, 10 smallest shape

def masks(a: Asset, ctx: Context) -> dict[int, np.ndarray]:
    if "masks" not in a.cache:
        s = ctx.lint["silhouette"]
        pitch = ctx.lint["camera"]["pitch"]
        canvas = (s["heightPx"] * 2 + 32, s["heightPx"] * 7)
        a.cache["masks"] = {y: raster.centred(raster.silhouette(a.display_tris, s["heightPx"], y, pitch), canvas)
                            for y in s["yaws"]}
    return a.cache["masks"]


def silhouette_iou(a: Asset, b: Asset, ctx: Context) -> float:
    ma, mb = masks(a, ctx), masks(b, ctx)
    return max(raster.iou(ma[y], mb[y]) for y in ma)


@lint("silhouette", "9", "sil", lambda a, c: is_model(a, c) and a.cls in c.lint["silhouette"]["classes"])
def _silhouette(a: Asset, ctx: Context):
    s = ctx.lint["silhouette"]
    enemy = set(s["enemyClasses"])
    worst: list[tuple[float, float, str]] = []
    for p in ctx.peers:
        if p is a or p.kind != "model" or p.stem == a.stem or p.cls not in s["classes"]:
            continue
        if p.cls == a.cls:
            limit = s["sameClassMax"]
        elif (a.cls in enemy and p.cls == "character") or (a.cls == "character" and p.cls in enemy):
            limit = s["enemyVsCharacterMax"]
        else:
            continue
        v = silhouette_iou(a, p, ctx)
        worst.append((v - limit, v, f"{p.stem} IoU {v:.2f} (max {limit})"))
    if not worst:
        return [_ok("silhouette", "no peers")]
    worst.sort(reverse=True)
    over = [w[2] for w in worst if w[0] > 0]
    if over:
        return [_bad(ctx, "silhouette", "too close to " + "; ".join(over[:4]) + (" ..." if len(over) > 4 else ""))]
    return [_ok("silhouette", "closest " + worst[0][2])]


@lint("smallest-shape", "10", "sml", lambda a, c: is_model(a, c) and a.cls in c.lint["silhouette"]["classes"])
def _smallest(a: Asset, ctx: Context):
    s = ctx.lint["smallestShape"]
    m = raster.silhouette(a.display_tris, s["heightPx"], 0.0, ctx.lint["camera"]["pitch"])
    opened = raster.opening(m, raster.disc(s["heightPx"] * s["discFraction"]))
    kept = opened.sum() / max(1, m.sum())
    msg = f"{kept:.0%} of the area survives an opening by 1/{round(1 / s['discFraction'])} of the height"
    return [_ok("smallest-shape", msg) if kept >= s["minKept"] else _bad(ctx, "smallest-shape", msg + f" (min {s['minKept']:.0%})")]


# ---------------------------------------------------------------- 11 rig names and sockets

def _rig_refs(a: Asset, ctx: Context) -> set[str]:
    keys = set(ctx.lint["rig"]["refKeys"])
    skip = set(ctx.lint["rig"].get("refSkip", []))   # e.g. an implant's mount names the wearer's bone, not its own
    found: set[str] = set()

    def walk(o):
        if isinstance(o, dict):
            for k, v in o.items():
                if k in skip:
                    continue
                if k in keys and isinstance(v, str):
                    found.add(v)
                else:
                    walk(v)
        elif isinstance(o, list):
            for v in o:
                walk(v)

    for e in a.presentation:
        walk({k: v for k, v in e.items() if not k.startswith("_")})
    return found


def _is_ranged(a: Asset, ctx: Context) -> bool:
    tags = set((a.content or {}).get("tags", []))
    return bool(a.content) and not (tags & set(ctx.lint["rig"]["muzzleExcludeTags"]))


def _rig_applies(a: Asset, ctx: Context) -> bool:
    cd = a.class_def
    return is_model(a, ctx) and bool(cd.get("required_nodes") or cd.get("node_pattern") or cd.get("optional_nodes")
                                     or _rig_refs(a, ctx))


@lint("rig", "11", "rig", _rig_applies)
def _rig(a: Asset, ctx: Context):
    cd, m = a.class_def, a.model
    out, findings = [], []
    names = m.joint_names if cd.get("node_scope") == "joints" else m.node_names
    machine = a.stem in ctx.lint["rig"].get("machines", [])
    if cd.get("node_scope") == "joints" and (cd.get("node_pattern") or cd.get("required_nodes")) and not names \
            and not (machine and len(m.mesh_node_names) == 1):       # a machine with no moving parts is one rigid node
        out.append("no skeleton (the section 14 rig for this class)")
    missing = [n for n in cd.get("required_nodes", []) if n not in names]
    if missing:
        out.append(f"missing {missing}")
    pat = "@machine" if machine else cd.get("node_pattern")
    if pat:
        if pat.startswith("@"):
            pat = ctx.lint["rig"]["patterns"][pat[1:]]
        bad = [n for n in names if not re.match(pat, n)]
        if bad:
            out.append(f"names outside the section 14 scheme {bad}")
        dup = sorted({n for n in names if names.count(n) > 1})
        if dup:
            out.append(f"duplicate names {dup}")
    refs = _rig_refs(a, ctx)
    absent = sorted(r for r in refs if r not in m.node_names)
    if absent:
        out.append(f"presentation rig map names nodes the model lacks: {absent}")
    findings.append(_bad(ctx, "rig", "; ".join(out)) if out else _ok("rig"))
    if a.cls in ("weapon", "evolved") and _is_ranged(a, ctx):
        opt = [n for n in cd.get("optional_nodes", []) if n not in m.node_names]
        if opt:
            findings.append(_bad(ctx, "rig-optional", f"no {opt} (ranged weapon; warn until the client reads sockets)"))
    return findings


# ---------------------------------------------------------------- 12 UVs and texel density

def _uv_tris(a: Asset, ctx: Context):
    m = a.model
    tex = [mat.base_texture for mat in m.materials]
    sel = np.array([0 <= i < len(tex) and tex[i] is not None and not is_atlas(a, ctx, tex[i]) for i in m.tri_material], bool)
    return sel


@lint("uv", "12", "uv", lambda a, c: is_model(a, c) and a.model.tri_uv is not None and bool(_uv_tris(a, c).any()))
def _uv(a: Asset, ctx: Context):
    u = ctx.lint["uv"]
    m = a.model
    sel = _uv_tris(a, ctx)
    uv = m.tri_uv[sel]
    xyz = m.tris[sel] * a.display_scale
    tex_index = m.materials[int(m.tri_material[sel][0])].base_texture
    tw, th = m.image_size(tex_index)
    out = []
    outside = ((uv < -1e-3) | (uv > 1 + 1e-3)).any(2).any(1).mean()
    if outside > u["outside"]:
        out.append(f"{outside:.1%} of triangles have UVs outside 0-1")
    # overlap: same-winding triangles covering the same texels (mirrored halves have opposite winding and may stack)
    n = u["overlapGridPx"]
    signed = ((uv[:, 1, 0] - uv[:, 0, 0]) * (uv[:, 2, 1] - uv[:, 0, 1])
              - (uv[:, 2, 0] - uv[:, 0, 0]) * (uv[:, 1, 1] - uv[:, 0, 1])) / 2
    counts = {1: np.zeros((n, n), np.int32), -1: np.zeros((n, n), np.int32)}
    gy, gx = np.mgrid[0:n, 0:n]
    cx, cy = (gx + 0.5) / n, (gy + 0.5) / n
    for t, sgn in zip(np.clip(uv, 0, 1), np.sign(signed)):
        if sgn == 0:
            continue
        x0, x1 = int(t[:, 0].min() * n), int(math.ceil(t[:, 0].max() * n))
        y0, y1 = int(t[:, 1].min() * n), int(math.ceil(t[:, 1].max() * n))
        if x1 <= x0 or y1 <= y0:
            continue
        px, py = cx[y0:y1, x0:x1], cy[y0:y1, x0:x1]
        (ax, ay), (bx, by), (qx, qy) = t
        d = (by - qy) * (ax - qx) + (qx - bx) * (ay - qy)
        if d == 0:
            continue
        l1 = ((by - qy) * (px - qx) + (qx - bx) * (py - qy)) / d
        l2 = ((qy - ay) * (px - qx) + (ax - qx) * (py - qy)) / d
        inside = (l1 >= 0) & (l2 >= 0) & (l1 + l2 <= 1)
        counts[int(sgn)][y0:y1, x0:x1] += inside
    covered = (counts[1] + counts[-1]) > 0
    over = ((counts[1] > 1) | (counts[-1] > 1)).sum() / max(1, covered.sum())
    if over > u["maxOverlap"]:
        out.append(f"{over:.1%} of the used texels are shared by same-winding triangles (overlap)")
    # texel density per UV island (vertices shared in the index buffer = one island)
    uv_area = np.abs(signed) * tw * th
    w_area = np.linalg.norm(np.cross(xyz[:, 1] - xyz[:, 0], xyz[:, 2] - xyz[:, 0]), axis=1) / 2
    verts = m.tri_vertex[sel]
    parent = {}

    def find(v):
        while parent.setdefault(v, v) != v:
            parent[v] = parent[parent[v]]
            v = parent[v]
        return v

    for a0, b0, c0 in verts:
        ra, rb, rc = find(int(a0)), find(int(b0)), find(int(c0))
        parent[rb] = ra
        parent[find(rc)] = ra
    island = np.array([find(int(v[0])) for v in verts])
    dens = {}
    for k in np.unique(island):
        s = island == k
        if w_area[s].sum() > 0:
            dens[k] = (math.sqrt(uv_area[s].sum() / w_area[s].sum()), w_area[s].sum())
    if dens:
        vals = np.array([d for d, _ in dens.values()])
        wts = np.array([w for _, w in dens.values()])
        order = np.argsort(vals)
        cum = np.cumsum(wts[order])
        med = float(vals[order][np.searchsorted(cum, cum[-1] / 2)])
        if not u["minPxPerU"] <= med <= u["maxPxPerU"]:
            out.append(f"texel density {med:.0f} px/u outside {u['minPxPerU']}-{u['maxPxPerU']}")
        off = wts[(vals > med * u["islandRatio"]) | (vals < med / u["islandRatio"])].sum() / wts.sum()
        if off > 0.05:
            out.append(f"{off:.0%} of the surface is on islands more than x{u['islandRatio']} off the median density ({med:.0f} px/u)")
    return [_bad(ctx, "uv", "; ".join(out))] if out else [_ok("uv")]


# ---------------------------------------------------------------- 13 biome accent

def _reference_colours(ctx: Context) -> list[tuple[str, str]]:
    refs = [(f"P{i + 1}", h) for i, h in enumerate(ctx.content_palette.get("players", []))]
    refs += [(e["id"].split("/")[-1], e["color"]) for e in ctx.elements if e.get("color")]
    if ctx.content_palette.get("hostile"):
        refs.append(("hostile", ctx.content_palette["hostile"]))
    gold = ctx.swatch(ctx.lint["reserved"]["goldSwatch"])
    if gold:
        refs.append(("gold", gold["hex"]))
    return refs


@lint("biome-accent", "13", "bio", lambda a, c: a.kind == "palette")
def _biome_accent(a: Asset, ctx: Context):
    import json
    with open(a.path, encoding="utf-8") as f:
        pal = json.load(f)
    rows = [s for s in pal.get("swatches", []) if s.get("biome") and (s.get("emissive") or s.get("role") == "accent")]
    if not rows:
        return [_ok("biome-accent", "no biome accent or emissive swatches yet")]
    refs = _reference_colours(ctx)
    lim = ctx.lint["biomeAccentMinDeltaE"]
    out = []
    for s in rows:
        for name, h in refs:
            d = float(delta_e2000(hex_lab(s["hex"]), hex_lab(h)))
            if d < lim:
                out.append(f"{s['id']} ({s['biome']}) dE {d:.1f} from {name}")
    return [_bad(ctx, "biome-accent", f"accent too close (min {lim}): " + "; ".join(out))] if out \
        else [_ok("biome-accent", f"{len(rows)} accent swatches clear")]


# ---------------------------------------------------------------- 15-17 icons

def _icon_rgba(a: Asset, px: int) -> np.ndarray:
    key = ("icon", px)
    if key not in a.cache:
        img = Image.open(a.path).convert("RGBA")
        a.cache[key] = np.asarray(img.resize((px, px), Image.Resampling.BOX), np.float64) / 255.0
    return a.cache[key]


def _is_render_icon(a: Asset, ctx: Context) -> bool:
    return any(a.path.name.startswith(p) for p in ctx.lint["icon"]["renderPrefixes"])


@lint("icon-stroke", "15", "stk", lambda a, c: a.kind == "icon" and not _is_render_icon(a, c))
def _icon_stroke(a: Asset, ctx: Context):
    ic = ctx.lint["icon"]
    n = ic["strokePx"]
    mask = _icon_rgba(a, n)[..., 3] >= 0.5
    out = []
    if not mask.any():
        return [_bad(ctx, "icon-stroke", "empty icon")]
    se = raster.square(int(round(ic["minStrokePx"])))
    thin = (mask & ~raster.opening(mask, se)).sum() / mask.sum()
    if thin > ic["maxThin"]:
        out.append(f"{thin:.0%} of the ink is thinner than {ic['minStrokePx']} px at {n} px")
    gaps = (raster.closing(mask, se) & ~mask).sum() / mask.sum()
    if gaps > ic["maxGapFill"]:
        out.append(f"gaps under {ic['minStrokePx']} px close up ({gaps:.0%} of the ink area)")
    ys, xs = np.nonzero(mask)
    r = np.hypot(xs + 0.5 - n / 2, ys + 0.5 - n / 2).max() / n
    if r > ic["safeRadius"] + 0.5 / n:
        out.append(f"ink reaches r {r:.2f} of the unit (safe radius {ic['safeRadius']})")
    return [_bad(ctx, "icon-stroke", "; ".join(out))] if out else [_ok("icon-stroke")]


def _marker_hashes(ctx: Context) -> dict[str, int]:
    ic = ctx.lint["icon"]
    n, big = ic["dhashPx"], ic["dhashPx"] * 8
    card = tuple(int(v * 255) for v in hex_rgb(ic["card"]))
    out = {}
    for name in ic["markers"]:
        img = Image.new("RGB", (big, big), card)
        d = ImageDraw.Draw(img)
        c, r = big / 2, big * 0.32
        shape = {"circle": None,
                 "triangle": [(c, c - r), (c + r * 0.87, c + r * 0.5), (c - r * 0.87, c + r * 0.5)],
                 "square": [(c - r * 0.8, c - r * 0.8), (c + r * 0.8, c - r * 0.8), (c + r * 0.8, c + r * 0.8), (c - r * 0.8, c + r * 0.8)],
                 "diamond": [(c, c - r), (c + r, c), (c, c + r), (c - r, c)]}[name]
        if shape is None:
            d.ellipse([c - r, c - r, c + r, c + r], fill=(255, 255, 255))
        else:
            d.polygon(shape, fill=(255, 255, 255))
        out[name] = raster.dhash(np.asarray(img.resize((n, n), Image.Resampling.BOX).convert("L"), np.float64))
    return out


def icon_hash(a: Asset, ctx: Context) -> int:
    if "dhash" not in a.cache:
        ic = ctx.lint["icon"]
        rgba = _icon_rgba(a, ic["dhashPx"])
        card = hex_rgb(ic["card"])
        rgb = rgba[..., :3] * rgba[..., 3:] + card * (1 - rgba[..., 3:])
        grey = (rgb @ np.array([0.299, 0.587, 0.114])) * 255
        a.cache["dhash"] = raster.dhash(grey)
    return a.cache["dhash"]


@lint("icon-dhash", "16", "dh", lambda a, c: a.kind == "icon")
def _icon_dhash(a: Asset, ctx: Context):
    ic = ctx.lint["icon"]
    h = icon_hash(a, ctx)
    others = {f"marker {k}": v for k, v in _marker_hashes(ctx).items()}
    others.update({p.stem: icon_hash(p, ctx) for p in ctx.peers if p.kind == "icon" and p is not a and p.stem != a.stem})
    if not others:
        return [_ok("icon-dhash")]
    dist = sorted((raster.hamming(h, v), k) for k, v in others.items())
    d, who = dist[0]
    if d < ic["dhashMin"]:
        return [_bad(ctx, "icon-dhash", f"dHash distance {d} to {who} (min {ic['dhashMin']})")]
    if d < ic["dhashWarn"]:
        return [Finding("icon-dhash", "warn", f"dHash distance {d} to {who} (warn below {ic['dhashWarn']}; compare on the sheet)")]
    return [_ok("icon-dhash", f"closest {who} at {d}")]


@lint("icon-fill", "17", "fil", lambda a, c: a.kind == "icon" and _is_render_icon(a, c))
def _icon_fill(a: Asset, ctx: Context):
    ic = ctx.lint["icon"]
    rgba = _icon_rgba(a, ic["dhashPx"])
    fill = (rgba[..., 3] >= 0.5).mean()
    out = []
    if fill < ic["fillMin"]:
        out.append(f"silhouette fills {fill:.0%} of the {ic['dhashPx']} px box (min {ic['fillMin']:.0%})")
    alpha = rgba[..., 3:]
    if alpha.sum() > 0:
        mean = (rgba[..., :3] * alpha).sum((0, 1)) / alpha.sum()
        c = contrast(mean, hex_rgb(ic["card"]))
        if c < ic["minContrast"]:
            out.append(f"contrast {c:.1f}:1 with the card (min {ic['minContrast']}:1)")
    return [_bad(ctx, "icon-fill", "; ".join(out))] if out else [_ok("icon-fill", f"fill {fill:.0%}")]


# ---------------------------------------------------------------- 18 file size, 19 name, 20 provenance

@lint("file-size", "18", "sz", lambda a, c: a.kind != "palette")
def _file_size(a: Asset, ctx: Context):
    fs = ctx.lint["fileSize"]
    size = a.path.stat().st_size
    if size > fs["failBytes"]:
        return [_bad(ctx, "file-size", f"{size / 2 ** 20:.1f} MB > {fs['failBytes'] / 2 ** 20:.0f} MB (ADR-0005)")]
    warn = fs["warnBytes"]
    if a.kind == "model":
        limit = warn.get(a.cls or "", warn["flat"])
    elif a.kind == "icon":
        limit = warn["icon"]
    elif a.kind == "review":
        limit = warn["reviewJpeg"]
        with Image.open(a.path) as im:
            if max(im.size) > fs["reviewJpegMaxPx"]:
                return [Finding("file-size", "warn", f"{im.size[0]}x{im.size[1]} px > {fs['reviewJpegMaxPx']} px")]
    else:
        limit = None
    if limit and size > limit:
        return [Finding("file-size", "warn", f"{size / 1024:.0f} KB > {limit / 1024:.0f} KB")]
    return [_ok("file-size", f"{size / 1024:.0f} KB")]


@lint("name", "19", "nam", lambda a, c: a.kind in ("model", "icon", "file", "sidecar"))
def _name(a: Asset, ctx: Context):
    if a.kind == "sidecar":
        return [_ok("name", f"import sidecar of {a.parent}.glb")]
    m = NAME_RE.match(a.path.name)
    if not m:
        return [_bad(ctx, "name", f"{a.path.name} is not <prefix>_<kebab-name>[_<variant>].<ext> (lower case)")]
    cands = ctx.prefix_classes.get(m["prefix"])
    if not cands:
        return [_bad(ctx, "name", f"unknown prefix {m['prefix']}_ (classes.json)")]
    allowed = ctx.lint["folders"].get(a.folder or "")
    if allowed is not None and not set(cands) & set(allowed):
        return [_bad(ctx, "name", f"prefix {m['prefix']}_ ({', '.join(cands)}) does not belong in art/{a.folder}/")]
    if a.kind == "model" and a.cls is None:
        return [_bad(ctx, "name", f"prefix {m['prefix']}_ is shared by {cands}: add the asset to art-src/<class>/ or lint.json classOverrides")]
    return [_ok("name")]


def _ledger_rows(ctx: Context, needles: list[str]) -> list[str]:
    return [ln for ln in ctx.ledger.splitlines() if ln.lstrip().startswith("|") and any(n in ln for n in needles)]


@lint("provenance", "20", "prv", lambda a, c: a.kind in ("model", "icon", "file", "sidecar") and a.res_path is not None)
def _provenance(a: Asset, ctx: Context):
    target = a
    if a.kind == "sidecar":
        target = ctx.make_asset(a.path.parent / f"{a.parent}.glb")
    rows = _ledger_rows(ctx, [target.res_path, f"`{target.path.name}`"])
    if not rows:
        return [_bad(ctx, "provenance", f"no row for {target.res_path} in {ctx.lint['provenance']['ledger']}")]
    out = [_ok("provenance", f"{len(rows)} ledger row(s)")]
    marker = ctx.lint["provenance"]["generatedMarker"]
    if a.kind != "sidecar" and any(marker in r and ("model-3d" in r or "concept-2d" in r) for r in rows):
        m = NAME_RE.match(target.path.name)
        name = m["name"] if m else target.stem
        runs = list((ctx.repo / "art-src").glob(f"*/{name}/gen/*/provenance.json"))
        if not runs:
            out.append(Finding("provenance-run", ctx.level("provenance-run"),
                               f"AI-generated per the ledger, but no art-src/*/{name}/gen/*/provenance.json on this machine (gen/ is gitignored)"))
    return out
