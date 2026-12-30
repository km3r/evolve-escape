"""Contact-sheet renders for `assetgen review`: each asset from the game camera (orthographic, 60 degrees down, the
same projection the lint uses), all at one scale so size classes compare; a silhouette lineup; greyscale and squint
copies; the optional 4P max-zoom crowd shot from the game's own --screenshot flag. CPU only (numpy + Pillow).
"""

from __future__ import annotations

import io
import json
import subprocess
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps

from ..lint import checks, raster
from ..lint.core import Asset, Context


def _font(size: int):
    try:
        return ImageFont.load_default(size=size)
    except TypeError:                       # Pillow without FreeType
        return ImageFont.load_default()


def hex_rgb(h: str) -> tuple[int, int, int]:
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


# ---------------------------------------------------------------- one asset

def view_yaw(a: Asset, st: dict) -> float:
    """Extra turn for the sheet only (held weapons point away from the game camera; the sheet shows them side on)."""
    return float(st.get("viewYaw", {}).get(a.cls or "", 0.0))


def model_height(a: Asset, ctx: Context, st: dict) -> float:
    return raster.projected_height(a.display_tris, ctx.lint["camera"]["pitch"], view_yaw(a, st))


def render_model(a: Asset, ctx: Context, px_per_u: float, st: dict) -> Image.Image | None:
    """Lit render (RGBA, transparent background) from the game camera at px_per_u: real depth and texture per pixel."""
    t = a.display_tris
    if not len(t):
        return None
    surf = checks.surface(a, ctx)
    ss, yaw = int(st["supersample"]), view_yaw(a, st)
    ids, bary = raster.depth_render(t, px_per_u * ss, yaw_deg=yaw, pitch_deg=ctx.lint["camera"]["pitch"])
    mask = ids >= 0
    tri, w = ids[mask], bary[mask]
    col = surf["rgb"][tri]                    # flat colours per triangle, textures per pixel
    m = a.model
    for ti in {m.materials[i].base_texture for i in np.unique(m.tri_material) if i >= 0} - {None}:
        used = np.array([i >= 0 and m.materials[i].base_texture == ti for i in m.tri_material])[tri]
        uv = np.einsum("pc,pck->pk", w[used], np.nan_to_num(m.tri_uv[tri[used]]))
        col[used] = checks.texel_rgb(a, m.materials[m.tri_material[tri[used]][0]], uv)
    # Shading normals, turned as display_tris and the view are, so lighting follows the camera.
    n = np.einsum("pc,pck->pk", w, m.tri_normal[tri])
    n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)
    turn = np.radians(float(a.pres.get("yawDegrees", 0.0)) + yaw)
    c, s_ = np.cos(turn), np.sin(turn)
    n = n @ np.array([[c, 0, s_], [0, 1, 0], [-s_, 0, c]]).T
    # Models are double-sided in the game: a face seen from behind is lit as if it faced the camera.
    xy, _ = raster.project(t, ctx.lint["camera"]["pitch"], yaw)
    e1, e2 = xy[:, 1] - xy[:, 0], xy[:, 2] - xy[:, 0]
    seen_from_behind = e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0] < 0
    n[seen_from_behind[tri]] *= -1
    light = np.asarray(st["light"], float)
    light /= np.linalg.norm(light)
    amb = float(st["ambient"])
    shade = amb + (1 - amb) * np.clip(n @ light, 0, 1)
    shade[surf["emissive"][tri]] = 1.0
    img = np.zeros(mask.shape + (3,))
    img[mask] = np.clip(col * shade[:, None], 0, 1)
    rgba = np.zeros(mask.shape + (4,), np.uint8)
    rgba[..., :3] = (img * 255).round().astype(np.uint8)
    rgba[..., 3] = mask * 255
    big = Image.fromarray(rgba, "RGBA")
    w, h = max(1, round(big.width / ss)), max(1, round(big.height / ss))
    return big.resize((w, h), Image.Resampling.BOX)


def render_image(path: Path, height_px: int, max_w: int) -> Image.Image:
    img = Image.open(path).convert("RGBA")
    scale = min(height_px / img.height, max_w / img.width)
    return img.resize((max(1, round(img.width * scale)), max(1, round(img.height * scale))), Image.Resampling.LANCZOS)


# ---------------------------------------------------------------- sheets

@dataclass
class Tile:
    key: str
    image: Image.Image | None
    lines: list[tuple[str, str]] = field(default_factory=list)      # (text, colour hex)


@dataclass
class Section:
    title: str
    tiles: list[Tile]


STATUS_COLOUR = {"ok": "#7BE08A", "warn": "#FFD45E", "waived": "#7FC8FF", "FAIL": "#FF6B6B", "golden": "#E8E8E8",
                 "pending": "#FFB86B", "text": "#F2F2F2", "dim": "#B9BDC4"}


def len_lines(row) -> int:
    return max((len(t.lines) for t, _, _ in row), default=0)


def compose(sections: list[Section], st: dict, title: str, mode: str) -> Image.Image:
    """mode 'colour' (lit renders on the floor tone) or 'silhouette' (black fills on light grey)."""
    font = _font(13)
    big = _font(18)
    line_h = 16
    pad = st["pad"]
    width = st["sheetWidthPx"]
    # rows: compute first so every row knows its image height
    rows: list[tuple[str | None, list[tuple[Tile, int, int]], int]] = []
    for sec in sections:
        rows.append((sec.title, [], 0))
        x, row, row_h = pad, [], 0
        for t in sec.tiles:
            iw = t.image.width if t.image else 0
            tw = max(st["tileMinPx"], iw + 2 * pad)
            if row and x + tw > width - pad:
                rows.append((None, row, row_h))
                x, row, row_h = pad, [], 0
            row.append((t, x, tw))
            row_h = max(row_h, t.image.height if t.image else 0)
            x += tw
        if row:
            rows.append((None, row, row_h))
    height = pad + line_h * 2 + pad
    for head, row, row_h in rows:
        height += (line_h + pad) if head is not None else (row_h + len_lines(row) * line_h + 2 * pad)
    bg = st["background"] if mode == "colour" else st["silhouetteBackground"]
    sheet = Image.new("RGB", (width, height + pad), hex_rgb(bg))
    draw = ImageDraw.Draw(sheet)
    text_col = "#F2F2F2" if mode == "colour" else "#1E2126"
    draw.text((pad, pad), title, fill=text_col, font=big)
    y = pad + line_h * 2 + pad
    for head, row, row_h in rows:
        if head is not None:
            draw.text((pad, y), head, fill=text_col, font=font)
            draw.line((pad, y + line_h, width - pad, y + line_h), fill=text_col, width=1)
            y += line_h + pad
            continue
        for t, x, tw in row:
            if t.image is not None:
                ix = x + (tw - t.image.width) // 2
                iy = y + row_h - t.image.height                    # feet on one baseline
                if mode == "colour":
                    sheet.paste(t.image, (ix, iy), t.image)
                else:
                    black = Image.new("RGB", t.image.size, (0, 0, 0))
                    sheet.paste(black, (ix, iy), t.image.getchannel("A").point(lambda v: 255 if v >= 128 else 0))
            ty = y + row_h + pad // 2
            for text, colour in t.lines:
                fill = colour if mode == "colour" else "#1E2126"
                draw.text((x + 4, ty), _fit(draw, text, font, tw - 8), fill=fill, font=font)
                ty += line_h
        y += row_h + len_lines(row) * line_h + 2 * pad
    return sheet


def _fit(draw, text: str, font, max_w: int) -> str:
    if draw.textlength(text, font=font) <= max_w:
        return text
    while text and draw.textlength(text + "...", font=font) > max_w:
        text = text[:-1]
    return text + "..."


def grey(img: Image.Image) -> Image.Image:
    return ImageOps.grayscale(img).convert("RGB")


def squint(img: Image.Image, blur_px: float) -> Image.Image:
    return grey(img).filter(ImageFilter.GaussianBlur(blur_px))


def tile_png(img: Image.Image | None, st: dict) -> Image.Image:
    pad = st["pad"]
    w = max(st["tileMinPx"], (img.width if img else 0) + 2 * pad)
    h = (img.height if img else 0) + 2 * pad
    out = Image.new("RGB", (w, h), hex_rgb(st["background"]))
    if img is not None:
        out.paste(img, ((w - img.width) // 2, pad), img)
    return out


# ---------------------------------------------------------------- committed pair (Q-122)

def save_jpeg(img: Image.Image, path: Path, max_px: int, max_bytes: int, qualities: list[int]) -> int:
    """JPEG no larger than max_px on its long side and max_bytes on disk (Q-122). Returns the byte size."""
    img = img.convert("RGB")
    scale = min(1.0, max_px / max(img.size))
    while True:
        im = img if scale >= 1.0 else img.resize((max(1, int(img.width * scale)), max(1, int(img.height * scale))),
                                                  Image.Resampling.LANCZOS)
        for q in qualities:
            buf = io.BytesIO()
            im.save(buf, "JPEG", quality=q, optimize=True)
            if buf.tell() <= max_bytes:
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(buf.getvalue())
                return buf.tell()
        scale *= 0.8


# ---------------------------------------------------------------- the 4P max-zoom crowd shot

def crowd_command(ctx: Context, cs: dict, assets: list[Asset], godot: str, out_png: Path) -> list[str]:
    max_zoom = ""
    for r in ctx.lint["contentRoots"]:
        p = ctx.repo / r / "registries" / "camera.json"
        if p.exists():
            with open(p, encoding="utf-8") as f:
                max_zoom = str(json.load(f).get("maxSize", ""))
            break
    args = [a.replace("{maxZoom}", max_zoom) for a in cs["base"]]
    used: dict[str, int] = {}
    for a in assets:
        tmpl = cs["perClass"].get(a.cls or "")
        cid = a.pres.get("_id")
        if not tmpl or not cid:
            continue
        flag = tmpl[0]
        cap = cs.get("maxPerFlag", {}).get(flag)
        if cap is not None and used.get(flag, 0) >= cap:
            continue
        used[flag] = used.get(flag, 0) + 1
        name = cid.split("/", 1)[-1]
        args += [x.replace("{id}", cid).replace("{name}", name) for x in tmpl]
    return [godot, "--path", str(ctx.repo / cs["project"]), "--", *args,
            "--screenshot", str(out_png), "--screenshot-at", str(cs["screenshotAt"]), "--quit"]


def crowd_shot(ctx: Context, cs: dict, assets: list[Asset], godot: str | None, out_png: Path) -> tuple[bool, str]:
    """Runs the game for one screenshot. (ok, note): the note says why it was skipped or failed."""
    if not godot or not Path(godot).exists():
        return False, "no Godot binary (set EVOLVE_GODOT, or 'godot' in tools/assetgen/config.local.json)"
    if not (ctx.repo / cs["needs"]).exists():
        return False, f"the client isn't built and imported ({cs['needs']} missing; see game/README.md)"
    cmd = crowd_command(ctx, cs, assets, godot, out_png)
    try:
        r = subprocess.run(cmd, capture_output=True, text=True, timeout=cs["timeoutS"], encoding="utf-8",
                           errors="replace")
    except subprocess.TimeoutExpired:
        return False, f"the game didn't finish within {cs['timeoutS']} s"
    if not out_png.exists():
        tail = (r.stderr or r.stdout or "").strip().splitlines()[-3:]
        return False, f"no screenshot (exit {r.returncode}): {' / '.join(tail)}"
    return True, " ".join(cmd[1:])
