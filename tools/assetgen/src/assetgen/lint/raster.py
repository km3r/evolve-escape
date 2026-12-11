"""CPU renders for the lint: the game camera's orthographic view (60 degrees down, looking at the model's +Z front),
silhouettes, flat-colour painter's renders, binary morphology, IoU and dHash. Pillow fills the triangles; no GPU.
"""

from __future__ import annotations

import math

import numpy as np
from PIL import Image, ImageDraw

SS = 4  # supersampling for coverage


def project(tris: np.ndarray, pitch_deg: float = 60.0, yaw_deg: float = 0.0) -> tuple[np.ndarray, np.ndarray]:
    """World triangles (T,3,3) -> screen xy (T,3,2) with +y up, and a depth per triangle (bigger = farther)."""
    yaw = math.radians(yaw_deg)
    c, s = math.cos(yaw), math.sin(yaw)
    rot = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
    p = tris @ rot.T
    pitch = math.radians(pitch_deg)
    up = np.array([0.0, math.cos(pitch), -math.sin(pitch)])
    fwd = np.array([0.0, -math.sin(pitch), -math.cos(pitch)])
    xy = np.stack([p[..., 0], p @ up], -1)
    depth = (p @ fwd).mean(1)
    return xy, depth


def projected_height(tris: np.ndarray, pitch_deg: float = 60.0, yaw_deg: float = 0.0) -> float:
    xy, _ = project(tris, pitch_deg, yaw_deg)
    return float(xy[..., 1].max() - xy[..., 1].min()) if len(xy) else 0.0


def _fill(size: tuple[int, int], polys: np.ndarray, colours=None, mode: str = "L") -> Image.Image:
    img = Image.new(mode, size, 0)
    draw = ImageDraw.Draw(img)
    for k, tri in enumerate(polys):
        pts = [tuple(map(float, v)) for v in tri]
        fill = 255 if colours is None else colours[k]
        draw.polygon(pts, fill=fill, outline=fill)
    return img


def silhouette(tris: np.ndarray, height_px: int = 64, yaw_deg: float = 0.0, pitch_deg: float = 60.0,
               max_aspect: float = 6.0) -> np.ndarray:
    """Black-fill render, scaled so the silhouette is `height_px` tall (bool array, row 0 = top)."""
    xy, _ = project(tris, pitch_deg, yaw_deg)
    if not len(xy):
        return np.zeros((height_px, height_px), bool)
    lo, hi = xy.reshape(-1, 2).min(0), xy.reshape(-1, 2).max(0)
    span = np.maximum(hi - lo, 1e-6)
    scale = height_px / span[1]
    if span[0] * scale > height_px * max_aspect:          # very flat views: cap the width instead
        scale = height_px * max_aspect / span[0]
    w = max(1, int(math.ceil(span[0] * scale)))
    h = max(1, int(math.ceil(span[1] * scale)))
    pix = np.empty_like(xy)
    pix[..., 0] = (xy[..., 0] - lo[0]) * scale * SS
    pix[..., 1] = (hi[1] - xy[..., 1]) * scale * SS
    big = np.asarray(_fill((w * SS, h * SS), pix), np.float32) / 255
    cov = big.reshape(h, SS, w, SS).mean((1, 3))
    return cov >= 0.5


def colour_render(tris: np.ndarray, colours: np.ndarray, px_per_u: float, yaw_deg: float = 0.0,
                  pitch_deg: float = 60.0) -> tuple[np.ndarray, np.ndarray]:
    """Painter's render of per-triangle values (T,) or colours (T,C). Returns (image, coverage mask)."""
    xy, depth = project(tris, pitch_deg, yaw_deg)
    lo, hi = xy.reshape(-1, 2).min(0), xy.reshape(-1, 2).max(0)
    w = max(1, int(math.ceil((hi[0] - lo[0]) * px_per_u)))
    h = max(1, int(math.ceil((hi[1] - lo[1]) * px_per_u)))
    pix = np.empty_like(xy)
    pix[..., 0] = (xy[..., 0] - lo[0]) * px_per_u
    pix[..., 1] = (hi[1] - xy[..., 1]) * px_per_u
    order = np.argsort(-depth)                                   # far first
    ids = _fill((w, h), pix[order], colours=[int(i) + 1 for i in order], mode="I")
    ids = np.asarray(ids, np.int64) - 1
    mask = ids >= 0
    vals = np.asarray(colours)
    out = np.zeros((h, w) + vals.shape[1:], vals.dtype)
    out[mask] = vals[ids[mask]]
    return out, mask


def centred(mask: np.ndarray, canvas: tuple[int, int]) -> np.ndarray:
    """Place a mask on a canvas with its centroid at the canvas centre."""
    out = np.zeros(canvas, bool)
    ys, xs = np.nonzero(mask)
    if not len(ys):
        return out
    cy, cx = int(round(ys.mean())), int(round(xs.mean()))
    oy, ox = canvas[0] // 2 - cy, canvas[1] // 2 - cx
    y0, x0 = max(0, oy), max(0, ox)
    y1, x1 = min(canvas[0], oy + mask.shape[0]), min(canvas[1], ox + mask.shape[1])
    if y1 > y0 and x1 > x0:
        out[y0:y1, x0:x1] = mask[y0 - oy:y1 - oy, x0 - ox:x1 - ox]
    return out


def iou(a: np.ndarray, b: np.ndarray) -> float:
    union = np.logical_or(a, b).sum()
    return float(np.logical_and(a, b).sum() / union) if union else 0.0


def _shift(mask: np.ndarray, dy: int, dx: int, fill: bool) -> np.ndarray:
    out = np.full_like(mask, fill)
    h, w = mask.shape
    ys, yd = (slice(0, h - dy), slice(dy, h)) if dy >= 0 else (slice(-dy, h), slice(0, h + dy))
    xs, xd = (slice(0, w - dx), slice(dx, w)) if dx >= 0 else (slice(-dx, w), slice(0, w + dx))
    out[yd, xd] = mask[ys, xs]
    return out


def disc(diameter: float) -> list[tuple[int, int]]:
    r = diameter / 2
    n = int(math.ceil(r))
    c = (diameter - 1) / 2
    return [(dy, dx) for dy in range(-n, n + 1) for dx in range(-n, n + 1)
            if (dy + (c % 1)) ** 2 + (dx + (c % 1)) ** 2 <= r * r + 1e-9]


def square(size: int) -> list[tuple[int, int]]:
    return [(dy, dx) for dy in range(size) for dx in range(size)]


def erode(mask: np.ndarray, se: list[tuple[int, int]]) -> np.ndarray:
    out = np.ones_like(mask)
    for dy, dx in se:
        out &= _shift(mask, -dy, -dx, False)
    return out


def dilate(mask: np.ndarray, se: list[tuple[int, int]]) -> np.ndarray:
    out = np.zeros_like(mask)
    for dy, dx in se:
        out |= _shift(mask, dy, dx, False)
    return out


def opening(mask: np.ndarray, se) -> np.ndarray:
    pad = 12
    m = np.pad(mask, pad)
    return dilate(erode(m, se), se)[pad:-pad, pad:-pad]


def closing(mask: np.ndarray, se) -> np.ndarray:
    pad = 12
    m = np.pad(mask, pad)
    return erode(dilate(m, se), se)[pad:-pad, pad:-pad]


def dhash(grey: np.ndarray) -> int:
    """64-bit difference hash of a greyscale image (any size): 9x8 area resize, left < right per row."""
    img = Image.fromarray(np.clip(grey, 0, 255).astype(np.uint8)).resize((9, 8), Image.Resampling.BOX)
    a = np.asarray(img, np.int16)
    bits = (a[:, 1:] > a[:, :-1]).ravel()
    return int(sum(1 << i for i, b in enumerate(bits) if b))


def hamming(a: int, b: int) -> int:
    return bin(a ^ b).count("1")
