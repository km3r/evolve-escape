"""CPU renders for the lint: the game camera's orthographic view (60 degrees down, looking at the model's +Z front),
silhouettes, depth-tested renders, binary morphology, IoU and dHash. Pillow fills the silhouettes; no GPU.
"""

from __future__ import annotations

import math

import numpy as np
from PIL import Image, ImageDraw

SS = 4  # supersampling for coverage


def project(tris: np.ndarray, pitch_deg: float = 60.0, yaw_deg: float = 0.0) -> tuple[np.ndarray, np.ndarray]:
    """World triangles (T,3,3) -> screen xy (T,3,2) with +y up, and a depth per corner (T,3) (bigger = farther)."""
    yaw = math.radians(yaw_deg)
    c, s = math.cos(yaw), math.sin(yaw)
    rot = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
    p = tris @ rot.T
    pitch = math.radians(pitch_deg)
    up = np.array([0.0, math.cos(pitch), -math.sin(pitch)])
    fwd = np.array([0.0, -math.sin(pitch), -math.cos(pitch)])
    xy = np.stack([p[..., 0], p @ up], -1)
    return xy, p @ fwd


def projected_height(tris: np.ndarray, pitch_deg: float = 60.0, yaw_deg: float = 0.0) -> float:
    xy, _ = project(tris, pitch_deg, yaw_deg)
    return float(xy[..., 1].max() - xy[..., 1].min()) if len(xy) else 0.0


def _fill(size: tuple[int, int], polys: np.ndarray) -> Image.Image:
    img = Image.new("L", size, 0)
    draw = ImageDraw.Draw(img)
    for tri in polys:
        draw.polygon([tuple(map(float, v)) for v in tri], fill=255, outline=255)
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


def depth_render(tris: np.ndarray, px_per_u: float, yaw_deg: float = 0.0, pitch_deg: float = 60.0,
                 chunk: int = 2_000_000) -> tuple[np.ndarray, np.ndarray]:
    """Which triangle each pixel shows, by real per-pixel depth, so parts that cross each other are cut where they
    meet. Returns (ids, bary): ids (H,W) with -1 for the background, bary (H,W,3) = the pixel's corner weights."""
    xy, z = project(tris, pitch_deg, yaw_deg)
    lo, hi = xy.reshape(-1, 2).min(0), xy.reshape(-1, 2).max(0)
    w = max(1, int(math.ceil((hi[0] - lo[0]) * px_per_u)))
    h = max(1, int(math.ceil((hi[1] - lo[1]) * px_per_u)))
    x = (xy[..., 0] - lo[0]) * px_per_u - 0.5                    # pixel centres sit on whole numbers
    y = (hi[1] - xy[..., 1]) * px_per_u - 0.5
    ids = np.full(h * w, -1, np.int64)
    zbuf = np.full(h * w, np.inf)
    bary = np.zeros((h * w, 3))
    area = (x[:, 1] - x[:, 0]) * (y[:, 2] - y[:, 0]) - (x[:, 2] - x[:, 0]) * (y[:, 1] - y[:, 0])
    x0, x1 = np.ceil(x.min(1)).clip(0, w).astype(int), np.floor(x.max(1)).clip(-1, w - 1).astype(int)
    y0, y1 = np.ceil(y.min(1)).clip(0, h).astype(int), np.floor(y.max(1)).clip(-1, h - 1).astype(int)
    bw, bh = x1 - x0 + 1, y1 - y0 + 1
    keep = np.nonzero((np.abs(area) > 1e-9) & (bw > 0) & (bh > 0))[0]
    counts = (bw * bh)[keep]
    ends = np.cumsum(counts)
    start = 0
    while start < len(keep):                                     # every pixel of every bounding box, in chunks
        done = ends[start - 1] if start else 0
        stop = max(start + 1, int(np.searchsorted(ends, done + chunk, "right")))
        k, n = keep[start:stop], counts[start:stop]
        t = np.repeat(k, n)
        local = np.arange(len(t)) - np.repeat(np.cumsum(n) - n, n)
        px, py = x0[t] + local % bw[t], y0[t] + local // bw[t]
        b1 = ((px - x[t, 0]) * (y[t, 2] - y[t, 0]) - (x[t, 2] - x[t, 0]) * (py - y[t, 0])) / area[t]
        b2 = ((x[t, 1] - x[t, 0]) * (py - y[t, 0]) - (px - x[t, 0]) * (y[t, 1] - y[t, 0])) / area[t]
        b0 = 1 - b1 - b2
        inside = (b0 >= -1e-9) & (b1 >= -1e-9) & (b2 >= -1e-9)
        t, pix = t[inside], (py * w + px)[inside]
        b = np.stack([b0[inside], b1[inside], b2[inside]], 1)
        d = (b * z[t]).sum(1)
        order = np.argsort(-d, kind="stable")                    # far first: the nearest write is the last one
        near = np.full(h * w, -1, np.int64)
        near[pix[order]] = order
        hit = np.nonzero(near >= 0)[0]
        src = near[hit]
        closer = d[src] < zbuf[hit]
        hit, src = hit[closer], src[closer]
        zbuf[hit], ids[hit], bary[hit] = d[src], t[src], b[src]
        start = stop
    return ids.reshape(h, w), bary.reshape(h, w, 3)


def colour_render(tris: np.ndarray, colours: np.ndarray, px_per_u: float, yaw_deg: float = 0.0,
                  pitch_deg: float = 60.0) -> tuple[np.ndarray, np.ndarray]:
    """Depth-tested render of per-triangle values (T,) or colours (T,C). Returns (image, coverage mask)."""
    ids, _ = depth_render(tris, px_per_u, yaw_deg, pitch_deg)
    mask = ids >= 0
    vals = np.asarray(colours)
    out = np.zeros(ids.shape + vals.shape[1:], vals.dtype)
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
