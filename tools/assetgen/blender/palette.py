"""Blender headless: snap a textured GLB to the master palette (docs/art/m6-art-plan.md section 3a, Q-073).

blender --background --factory-startup --python palette.py -- in.glb out.glb <palette.json> <class> <mode> <report.json> [min_island] [max_colours] [concept|-] [swatch,ids|-] [glow_raise]

mode "texture" (Q-073 option B): every texel of the generated texture is snapped to its nearest palette colour; UVs stay.
mode "flat"    (option C): each face takes the nearest palette colour of its average texture colour; colour islands
               smaller than `min_island` (a fraction of all faces, default 0.01) merge into their largest neighbour;
               the generated texture is dropped and each face's UVs point at its swatch in pal_master.png.
Emissive swatches (element colours, hostile red, light) only win when the colour is already close (dE < EMISSIVE_DE),
so a pale blue jumpsuit never starts glowing like Cryo. Swatches with a "use" list only apply to those classes.
concept (optional, texture mode): the concept image's few flat colours become the material set; each texel goes to its
nearest material (hue counts more than lightness), which folds the light and shadow Pixal3D bakes into the texture back
into one colour per material (M6 B0 r5, user: "still glitchy"); each material then snaps to the palette.
"""

import json
import sys
from collections import Counter, defaultdict

import bpy
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst, pal_path, cls, mode, report = argv[:6]
min_island = float(argv[6]) if len(argv) > 6 else 0.02
max_colours = int(argv[7]) if len(argv) > 7 else 5
concept = argv[8] if len(argv) > 8 and argv[8] != "-" else None
only = set(argv[9].split(",")) if len(argv) > 9 and argv[9] != "-" else None
glow_raise = float(argv[10]) if len(argv) > 10 else 0.0
EMISSIVE_DE = 14.0
if mode not in ("texture", "flat"):
    raise SystemExit(f"mode must be texture or flat, not {mode}")

pal = json.load(open(pal_path))
sw_px, cols = pal["swatch_px"], pal["columns"]
swatches = [s for s in pal["swatches"]]
allowed = [i for i, s in enumerate(swatches) if not s.get("use") or cls in s["use"]]
# Enemy classes (those the hostile swatch is for) glow only hostile red: style guide section 5 reserves it for enemy
# accents, and element colours mean player effects (M6 B3: the Lunger's red-orange eye stripe snapped to thermal).
if any(s["id"] == "hostile" and cls in s.get("use", []) for s in swatches):
    allowed = [i for i in allowed if not swatches[i].get("emissive") or swatches[i]["id"] == "hostile"]
# A brief's "swatches" list limits the body colours for that asset (M6 B3: the Lunger's dark violet sits just under the
# enemy value band and drifted to grey); glow swatches still follow the rules above.
if only:
    allowed = [i for i in allowed if swatches[i]["id"] in only or swatches[i].get("emissive")]


def hex_rgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)])


def srgb_to_lab(rgb):
    rgb = np.asarray(rgb, dtype=np.float64)
    lin = np.where(rgb <= 0.04045, rgb / 12.92, ((rgb + 0.055) / 1.055) ** 2.4)
    m = np.array([[0.4124, 0.3576, 0.1805], [0.2126, 0.7152, 0.0722], [0.0193, 0.1192, 0.9505]])
    xyz = lin @ m.T / np.array([0.95047, 1.0, 1.08883])
    f = np.where(xyz > 0.008856, np.cbrt(xyz), 7.787 * xyz + 16 / 116)
    return np.stack([116 * f[..., 1] - 16, 500 * (f[..., 0] - f[..., 1]), 200 * (f[..., 1] - f[..., 2])], -1)


pal_rgb = np.array([hex_rgb(s["hex"]) for s in swatches])
pal_lab = srgb_to_lab(pal_rgb)
emissive = np.array([bool(s.get("emissive")) for s in swatches])
match_de = np.array([float(s.get("match_de", EMISSIVE_DE)) for s in swatches])
allowed_mask = np.zeros(len(swatches), bool)
allowed_mask[allowed] = True
band = pal.get("value_bands", {}).get(cls)
if band:  # style-guide value band for this class (non-emissive swatches only)
    allowed_mask &= emissive | ((pal_lab[:, 0] >= band[0]) & (pal_lab[:, 0] <= band[1]))


def lab_to_srgb(lab):
    lab = np.asarray(lab, dtype=np.float64)
    fy = (lab[..., 0] + 16) / 116
    f = np.stack([fy + lab[..., 1] / 500, fy, fy - lab[..., 2] / 200], -1)
    xyz = np.where(f > 0.206893, f ** 3, (f - 16 / 116) / 7.787) * np.array([0.95047, 1.0, 1.08883])
    m = np.array([[3.2406, -1.5372, -0.4986], [-0.9689, 1.8758, 0.0415], [0.0557, -0.2040, 1.0570]])
    lin = np.clip(xyz @ m.T, 0, 1)
    return np.where(lin <= 0.0031308, 12.92 * lin, 1.055 * lin ** (1 / 2.4) - 0.055)


def into_band(rgb, weights=None):
    """Squeeze the colours' lightness (5th-95th percentile) into the class's value band, keeping hue and the asset's
    own light/dark split (style guide section 3: one clear light/dark split, inside the class's L* range)."""
    if not band or len(rgb) == 0:
        return rgb
    lab = srgb_to_lab(rgb)
    lo, hi = np.percentile(lab[:, 0], [5, 95])
    t = np.clip((lab[:, 0] - lo) / max(hi - lo, 1e-3), 0, 1)
    lab[:, 0] = band[0] + 4 + t * (band[1] - band[0] - 8)
    return lab_to_srgb(lab)


def nearest(rgb, hue_weight=1.0):
    """Index of the nearest allowed swatch for each colour (N, 3) in sRGB 0-1. hue_weight > 1 counts the a/b (hue)
    difference more than lightness: material colours keep their hue (M6 B1b: Bulwark's navy armour, L* 19, snapped
    to neutral charcoal at L* 18 rather than steel-dark at L* 23)."""
    lab = srgb_to_lab(rgb)
    d = np.linalg.norm((lab[:, None, :] - pal_lab[None, :, :]) * np.array([1.0, hue_weight, hue_weight]), axis=-1)
    d[:, ~allowed_mask] = np.inf
    plain = d.copy()
    plain[:, emissive] = np.inf
    best_plain = plain.argmin(1)
    em = d.copy()
    em[:, ~emissive] = np.inf
    best_em = em.argmin(1)
    sat_ok = np.hypot(lab[:, 1], lab[:, 2]) >= 0.6 * np.hypot(pal_lab[best_em, 1], pal_lab[best_em, 2])
    use_em = (em[np.arange(len(d)), best_em] < match_de[best_em]) & sat_ok
    return np.where(use_em, best_em, best_plain)


def calibrate(rgb, weights, concept_fg):
    """Shift the generated colours toward the concept's: weighted mean and spread matched per Lab channel (Reinhard
    colour transfer). Pixal3D's albedo brightness varies per asset (texture-vs-concept exponent 0.89-1.69 over 7
    meshes, M6 B0 r2), so the unlit concept is the colour reference. Mean/spread rather than quantile matching: a
    small accent (the Brute's red eyes) owns the top of a channel in the concept, and quantile matching handed its
    values to whatever large area holds those ranks in the texture (the club, M6 B0 r3)."""
    w = weights / weights.sum()
    t = srgb_to_lab(rgb)
    c = srgb_to_lab(concept_fg)
    mt = (t * w[:, None]).sum(0)
    st = np.sqrt((((t - mt) ** 2) * w[:, None]).sum(0)) + 1e-6
    mc, sc = c.mean(0), c.std(0) + 1e-6
    return np.clip(lab_to_srgb((t - mt) / st * sc + mc), 0, 1)


def concept_pixels(path):
    cimg = bpy.data.images.load(path)
    cw, chh = cimg.size
    cpx = np.array(cimg.pixels[:], dtype=np.float32).reshape(chh, cw, -1)
    return cpx[cpx[..., 3] > 0.5][:, :3]


def concept_materials(path, k):
    """The unlit concept's flat colours as k materials: area-sampled k-means (++ seeding, so small accents such as
    eyes get a centre) in Lab with hue weighted over lightness. Returns (median sRGB per material, centres, weights)."""
    cimg = bpy.data.images.load(path)
    cw, chh = cimg.size
    cpx = np.array(cimg.pixels[:], dtype=np.float32).reshape(chh, cw, -1)
    fg = cpx[cpx[..., 3] > 0.5][:, :3]
    fg = fg[np.random.default_rng(0).choice(len(fg), min(len(fg), 40000), replace=False)]
    wl = np.array([1.0, 3.0, 3.0])
    flab = srgb_to_lab(fg) * wl
    cen = flab[np.random.default_rng(1).choice(len(flab), 1)]
    while len(cen) < k:
        d2 = np.min(((flab[:, None] - cen[None]) ** 2).sum(-1), 1)
        cen = np.vstack([cen, flab[np.random.default_rng(len(cen)).choice(len(flab), 1, p=d2 / d2.sum())]])
    for _ in range(25):
        lb = np.argmin(((flab[:, None] - cen[None]) ** 2).sum(-1), 1)
        for c in range(k):
            if (lb == c).any():
                cen[c] = flab[lb == c].mean(0)
    mat = np.array([np.median(fg[lb == c], 0) if (lb == c).any() else fg[0] for c in range(k)])
    # Shading clusters: even an unlit concept keeps soft shading, so one chromatic material splits into a light and
    # a dark cluster and the model alternates between them (M6 B0 r3 Brute). Merge chromatic clusters with the same
    # hue (< 15 degrees) and similar saturation (ratio < 1.5; B1a: 25 / 1.8 chained Sightline's olive, ochre and skin into one); neutral greys stay apart (Baseline's suit vs vest), and
    # so do a saturated accent and a dull material of the same hue (red eyes vs a brown club).
    lab = srgb_to_lab(mat)
    C = np.hypot(lab[:, 1], lab[:, 2])
    hue = np.degrees(np.arctan2(lab[:, 2], lab[:, 1]))
    size = np.array([(lb == c).sum() for c in range(k)])
    parent = list(range(k))
    for i in range(k):
        for j in range(i + 1, k):
            dh = abs((hue[i] - hue[j] + 180) % 360 - 180)
            if C[i] > 15 and C[j] > 15 and dh < 15 and max(C[i], C[j]) / min(C[i], C[j]) < 1.5:
                parent[j] = parent[i] if size[parent[i]] >= size[j] else parent[j]
                if size[j] > size[parent[i]]:
                    parent[i] = j
    roots = sorted({parent[i] for i in range(k)})
    remap = np.array([roots.index(parent[i]) for i in range(k)])
    mat = mat[roots]
    cen = np.array([cen[np.nonzero(remap == r)[0]].mean(0) for r in range(len(roots))])
    return mat, cen, wl


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
obj = next(o for o in bpy.context.scene.objects if o.type == "MESH")
me = obj.data
mat = me.materials[0] if me.materials else None
img = None
if mat and mat.use_nodes:
    # The image wired into Base Color (glTF materials also carry a non-colour metal/roughness image; reading that one
    # instead gave the M6 B0 Baseline a patchy grey head).
    bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    links = bsdf.inputs["Base Color"].links if bsdf else []
    if links and links[0].from_node.type == "TEX_IMAGE":
        img = links[0].from_node.image
    else:
        img = next((n.image for n in mat.node_tree.nodes
                    if n.type == "TEX_IMAGE" and n.image and n.image.colorspace_settings.name == "sRGB"), None)
if img is None:
    raise SystemExit("no base colour texture in " + src)
W, H = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(H, W, 4)

stats = {"mode": mode, "palette_version": pal["version"], "faces": len(me.polygons)}


if mode == "texture":
    flat = px[..., :3].reshape(-1, 3)
    uniq, inv = np.unique((flat * 255).round().astype(np.uint8), axis=0, return_inverse=True)
    if concept:
        mat_rgb, cen, wl = concept_materials(concept, max_colours)
        mat_sw = nearest(into_band(mat_rgb), hue_weight=2.0)
        live = flat.reshape(-1, 3).max(-1) >= 0.03  # atlas padding doesn't count
        counts = np.bincount(inv.reshape(-1)[live], minlength=len(uniq)).astype(float) + 1e-6
        ucal = calibrate(uniq / 255.0, counts, concept_pixels(concept))
        ulab = srgb_to_lab(ucal) * wl
        idx = mat_sw[np.argmin(((ulab[:, None] - cen[None]) ** 2).sum(-1), 1)]
        stats["concept_materials"] = [swatches[i]["id"] for i in mat_sw]
    else:
        idx = nearest(into_band(uniq / 255.0))
    # Majority filter on the snapped swatch map (7x7, twice): AI textures carry speckle that snaps into streaks and
    # blotches ("glitchy", M6 B0 r4). Atlas padding (near-black texels) neither votes nor changes.
    sw_map = idx[inv.reshape(-1)].reshape(H, W)
    pad = flat.reshape(H, W, 3).max(-1) < 0.03
    used_sw = np.unique(sw_map[~pad])
    for _ in range(2):
        votes = np.zeros((len(used_sw), H, W), np.float32)
        for k, sid in enumerate(used_sw):
            m = ((sw_map == sid) & ~pad).astype(np.float32)
            c = np.pad(m, 3).cumsum(0).cumsum(1)
            c = np.pad(c, ((1, 0), (1, 0)))
            votes[k] = c[7:, 7:] - c[:-7, 7:] - c[7:, :-7] + c[:-7, :-7]
        sw_map = np.where(pad, sw_map, used_sw[votes.argmax(0)])
    out = pal_rgb[sw_map.reshape(-1)]
    px[..., :3] = out.reshape(H, W, 3)
    img.pixels[:] = px.reshape(-1)
    img.pack()
    used = Counter(sw_map.reshape(-1).tolist())
    stats["swatches"] = {swatches[i]["id"]: round(c / len(flat), 4) for i, c in used.most_common()}
else:
    uv = me.uv_layers.active.data
    # Average texture colour per face: sample each loop's UV and the UV centroid, nearest texel.
    face_rgb = np.zeros((len(me.polygons), 3))
    for p in me.polygons:
        uvs = np.array([uv[li].uv[:] for li in p.loop_indices])
        # The weld before decimation lets one face's corners sit in different UV islands, so its UV centroid can land
        # anywhere in the atlas. Keep the corners of the dominant island (near the median corner), then sample inside
        # them (the corners themselves sit on island borders, where the atlas padding is black).
        med = np.median(uvs, 0)
        near = uvs[np.linalg.norm(uvs - med, axis=1) < 0.06]
        if len(near) == 0:
            near = uvs[:1]
        c = near.mean(0, keepdims=True)
        pts = np.vstack([c, (2 * c + near) / 3])
        xs = np.clip((pts[:, 0] % 1.0) * W, 0, W - 1).astype(int)
        ys = np.clip((pts[:, 1] % 1.0) * H, 0, H - 1).astype(int)
        face_rgb[p.index] = np.median(px[ys, xs, :3], axis=0)
    # Style guide section 0: 2-4 flat colours + 1 accent. Each face takes its nearest swatch with hue counting 2.5x
    # lightness (the generated texture bakes light and shadow into the colour, so one material spans a wide lightness
    # range but keeps its hue), then only the `max_colours` swatches with the most area survive; the other faces move
    # to their nearest survivor. (k-means clustering before this mixed shadowed skin into the grey suit, M6 B0.)
    areas = np.array([p.area for p in me.polygons])
    # Accents first, on the original colours (M6 B0 r2: the band remap below darkened the Brute's red eyes before
    # this test, and the colour cap dropped them for their tiny area). Accents are always kept.
    em_idx = np.nonzero(emissive & allowed_mask)[0]
    orig_lab = srgb_to_lab(face_rgb)
    if concept:
        # Materials from the unlit concept (true, saturated colours; the generated texture is paler and grever):
        # each face goes to its nearest concept material, then works on that material's colour (M6 B0 r2 Brute).
        mat_rgb, mat_cen, wl = concept_materials(concept, max_colours)
        cal_lab = srgb_to_lab(calibrate(face_rgb, areas, concept_pixels(concept)))
        # Segment, then classify (M6 B0 r3): the generated colours are unreliable face by face (baked shading,
        # brightness drift), but its material edges are reliable. Grow regions over neighbouring faces whose colours
        # differ by < SEG_DE (gradual shading chains together, material edges split), fold small regions into their
        # closest neighbour, then give each region the concept material of its area-weighted mean colour.
        SEG_DE = 7.0
        ef = defaultdict(list)
        for poly in me.polygons:
            for ek in poly.edge_keys:
                ef[ek].append(poly.index)
        pairs = [(fs[0], fs[1]) for fs in ef.values() if len(fs) == 2]
        par = list(range(len(cal_lab)))

        def root(i):
            while par[i] != i:
                par[i] = par[par[i]]
                i = par[i]
            return i
        for a_, b_ in pairs:
            if np.linalg.norm(cal_lab[a_] - cal_lab[b_]) < SEG_DE:
                ra, rb = root(a_), root(b_)
                if ra != rb:
                    par[rb] = ra
        min_area = 0.01 * areas.sum()
        # Concept materials that will glow (eyes, visors, lenses): their regions are small by nature, so they are never
        # folded away as specks (M6 B3: the Guard's visor slit merged into its helmet).
        mat_lab = srgb_to_lab(mat_rgb)
        glow_mat = np.zeros(len(mat_rgb), bool)
        for e in em_idx:
            de = np.linalg.norm(mat_lab - pal_lab[e], axis=-1)
            glow_mat |= (de < match_de[e]) & (np.hypot(mat_lab[:, 1], mat_lab[:, 2]) >= 0.6 * np.hypot(*pal_lab[e, 1:]))

        def glow_region(mean):
            return glow_mat[np.argmin((((mean * wl)[None] - mat_cen) ** 2).sum(-1))]
        for _ in range(20):  # fold small regions into their closest neighbouring region
            reg = np.array([root(i) for i in range(len(par))])
            r_area = Counter()
            r_sum = defaultdict(lambda: np.zeros(3))
            for i, r in enumerate(reg):
                r_area[r] += areas[i]
                r_sum[r] += cal_lab[i] * areas[i]
            r_mean = {r: r_sum[r] / r_area[r] for r in r_area}
            nb = defaultdict(set)
            for a_, b_ in pairs:
                if reg[a_] != reg[b_]:
                    nb[reg[a_]].add(reg[b_])
                    nb[reg[b_]].add(reg[a_])
            changed = 0
            for r in sorted(r_area, key=lambda r: r_area[r]):
                if r_area[r] >= min_area or not nb[r] or root(r) != r or glow_region(r_mean[r]):
                    continue
                tgt = min(nb[r], key=lambda q: np.linalg.norm(r_mean[root(q)] - r_mean[r]))
                par[r] = root(tgt)
                changed += 1
            if not changed:
                break
        reg = np.array([root(i) for i in range(len(par))])
        face_mat = np.zeros(len(reg), int)
        for r in set(reg):
            m = reg == r
            mean = (cal_lab[m] * areas[m, None]).sum(0) / areas[m].sum()
            face_mat[m] = np.argmin((((mean * wl)[None] - mat_cen) ** 2).sum(-1))
        face_rgb = mat_rgb[face_mat]
        stats["segments"] = int(len(set(reg)))
        orig_lab = srgb_to_lab(face_rgb)
        stats["concept_materials_rgb"] = [[round(float(c), 3) for c in m] for m in mat_rgb]
    de_em = np.linalg.norm(orig_lab[:, None, :] - pal_lab[None, em_idx, :], axis=-1)
    # A glow swatch also needs the colour to be at least 60% as saturated as the swatch: dE alone let a dark brown
    # club pass as hostile red (M6 B0 r3).
    chroma = np.hypot(orig_lab[:, 1], orig_lab[:, 2])[:, None]
    sw_chroma = np.hypot(pal_lab[em_idx, 1], pal_lab[em_idx, 2])[None, :]
    de_em = np.where(chroma >= 0.6 * sw_chroma, de_em, np.inf)
    is_em = (de_em < match_de[em_idx][None, :]).any(1) if len(em_idx) else np.zeros(len(face_rgb), bool)
    em_choice = em_idx[de_em.argmin(1)] if len(em_idx) else np.zeros(len(face_rgb), int)
    lab = srgb_to_lab(into_band(face_rgb))
    wts = np.array([1.0, 2.5, 2.5])
    d = np.linalg.norm((lab[:, None, :] - pal_lab[None, :, :]) * wts, axis=-1)
    d[:, ~allowed_mask] = np.inf
    d[:, emissive] = np.inf
    face_sw = d.argmin(1)
    by_area = Counter()
    for f, sw_i in enumerate(face_sw):
        if not is_em[f]:
            by_area[int(sw_i)] += areas[f]
    keep = [i for i, _ in by_area.most_common(max_colours)]
    dk = d[:, keep]
    face_sw = np.array(keep)[dk.argmin(1)]
    face_sw[is_em] = em_choice[is_em]

    # Adjacency through shared edges.
    edge_faces = defaultdict(list)
    for p in me.polygons:
        for ek in p.edge_keys:
            edge_faces[ek].append(p.index)
    nbrs = defaultdict(set)
    for fs in edge_faces.values():
        for a in fs:
            for b in fs:
                if a != b:
                    nbrs[a].add(b)

    # Clean the region borders: a face joins the majority of itself + its neighbours (3 passes).
    for _ in range(5):
        new = face_sw.copy()
        for f in range(len(face_sw)):
            if emissive[face_sw[f]]:
                continue  # accents stay put and don't vote
            votes = Counter([face_sw[f]] + [face_sw[n] for n in nbrs[f] if not emissive[face_sw[n]]])
            top, cnt = votes.most_common(1)[0]
            if cnt * 2 > sum(votes.values()):
                new[f] = top
        face_sw = new

    limit = max(3, int(min_island * len(me.polygons)))
    for _ in range(6):
        seen = np.zeros(len(face_sw), bool)
        changed = 0
        for f0 in range(len(face_sw)):
            if seen[f0]:
                continue
            comp, stack = [], [f0]
            seen[f0] = True
            while stack:
                f = stack.pop()
                comp.append(f)
                for n in nbrs[f]:
                    if not seen[n] and face_sw[n] == face_sw[f0]:
                        seen[n] = True
                        stack.append(n)
            # Small glowing islands (eyes, lamps) are the point of the accent: keep them unless they're specks.
            keep = 1 if emissive[face_sw[f0]] else limit  # accents (eyes, lamps) are never merged away
            if len(comp) >= keep:
                continue
            border = Counter(face_sw[n] for f in comp for n in nbrs[f] if face_sw[n] != face_sw[f0])
            if border:
                face_sw[comp] = border.most_common(1)[0][0]
                changed += 1
        if not changed:
            break

    # Even out colour edges (M6 B3, user: "too jagged and noisy"; the Bloater's blister had a spiky outline): a face
    # whose neighbours mostly share another colour takes it, which shaves spikes and fills notches along every colour
    # border. Small glowing islands (eyes, lamps; < 40 faces) are left exactly as they are.
    protect = np.zeros(len(face_sw), bool)
    seen = np.zeros(len(face_sw), bool)
    for f0 in range(len(face_sw)):
        if seen[f0] or not emissive[face_sw[f0]]:
            continue
        comp, stack = [], [f0]
        seen[f0] = True
        while stack:
            f = stack.pop()
            comp.append(f)
            for n in nbrs[f]:
                if not seen[n] and face_sw[n] == face_sw[f0]:
                    seen[n] = True
                    stack.append(n)
        if len(comp) < 40:
            protect[comp] = True
    for _ in range(4):
        new = face_sw.copy()
        for f in range(len(face_sw)):
            if protect[f]:
                continue
            others = Counter(face_sw[n] for n in nbrs[f] if face_sw[n] != face_sw[f] and not protect[n])
            if others:
                top, cnt = others.most_common(1)[0]
                if cnt * 2 > len(nbrs[f]) or (cnt >= 2 and len(nbrs[f]) <= 3):
                    new[f] = top
        if np.array_equal(new, face_sw):
            break
        face_sw = new

    # pal_master.png: one swatch per cell, rows of `columns`; v runs bottom-up in Blender.
    rows = -(-len(swatches) // cols)
    PW, PH = cols * sw_px, rows * sw_px
    pimg = bpy.data.images.new("pal_master", PW, PH, alpha=False)
    buf = np.ones((PH, PW, 4), np.float32)
    centre = {}
    for i, s in enumerate(swatches):
        r, c = divmod(i, cols)
        y0 = PH - (r + 1) * sw_px
        buf[y0:y0 + sw_px, c * sw_px:(c + 1) * sw_px, :3] = pal_rgb[i]
        centre[i] = ((c + 0.5) * sw_px / PW, (y0 + 0.5 * sw_px) / PH)
    pimg.pixels[:] = buf.reshape(-1)
    pimg.pack()
    for p in me.polygons:
        u, v = centre[int(face_sw[p.index])]
        for li in p.loop_indices:
            uv[li].uv = (u, v)

    def make_mat(name, glow):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        bsdf = nt.nodes["Principled BSDF"]
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = pimg
        tex.interpolation = "Closest"
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        bsdf.inputs["Roughness"].default_value = 1.0
        bsdf.inputs["Metallic"].default_value = 0.0
        if glow:
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.0
        return m

    me.materials.clear()
    me.materials.append(make_mat("pal_master", False))
    me.materials.append(make_mat("pal_master_glow", True))
    for p in me.polygons:
        p.material_index = 1 if emissive[face_sw[p.index]] else 0
    if glow_raise > 0:
        # Glow raised off the surface (M6 B3, user: the Lunger's "eye bar protrude out a bit rather than just be a
        # surface texture"): the glowing faces are extruded outward along their normals by glow_raise x the model's
        # size, and the new side walls glow too, so an eye bar or visor reads as a raised part with its own outline.
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        region = [f for f in bm.faces if f.material_index == 1]
        if region:
            dist = glow_raise * max(obj.dimensions)
            uvl = bm.loops.layers.uv.active
            glow_uv = region[0].loops[0][uvl].uv.copy()
            # Clean band: the glow faces follow the mesh's triangles, so their outline is ragged. Fit a slab to them
            # (its normal is the direction they spread least in), cut the mesh along the slab's two faces near the
            # glow, and make every face inside the slab and near the old glow the new band: straight, even edges.
            pts = np.array([list(f.calc_center_median()) for f in region])
            wts = np.array([f.calc_area() for f in region])
            c = (pts * wts[:, None]).sum(0) / wts.sum()
            cov = ((pts - c).T * wts) @ (pts - c) / wts.sum()
            evals, evecs = np.linalg.eigh(cov)
            n = evecs[:, 0]
            # Which way the glow faces (area-weighted mean normal): band faces must face within ~60 degrees of it, so
            # the band stays on the front of the head and doesn't run onto side parts such as ears (M6 B3, user:
            # "Lunger eye protrusion shouldn't be on ears").
            facing = sum((f.normal * f.calc_area() for f in region), region[0].normal * 0)
            facing = facing.normalized() if facing.length > 0 else None
            half = max(float(np.percentile(np.abs((pts - c) @ n), 85)), 0.004 * max(obj.dimensions))
            lo, hi = pts.min(0), pts.max(0)
            pad = 0.25 * (hi - lo) + 2 * half
            near = [f for f in bm.faces if np.all(np.abs(np.array(list(f.calc_center_median())) - (lo + hi) / 2) <= (hi - lo) / 2 + pad)]
            from mathutils import Vector
            for sgn in (1, -1):
                geom = list({e for f in near if f.is_valid for e in f.edges} | {v for f in near if f.is_valid for v in f.verts} | {f for f in near if f.is_valid})
                bmesh.ops.bisect_plane(bm, geom=geom, plane_co=Vector(c + sgn * half * n), plane_no=Vector(n))
                near = [f for f in bm.faces if np.all(np.abs(np.array(list(f.calc_center_median())) - (lo + hi) / 2) <= (hi - lo) / 2 + pad)]
            from mathutils.kdtree import KDTree
            kd = KDTree(len(pts))
            for i, q in enumerate(pts):
                kd.insert(Vector(q), i)
            kd.balance()
            reach = 2.5 * half + 0.03 * max(obj.dimensions)
            band = set()
            for f in near:
                m = np.array(list(f.calc_center_median()))
                if abs((m - c) @ n) <= half and kd.find(Vector(m))[2] <= reach and (facing is None or f.normal.dot(facing) >= 0.5):
                    band.add(f)
            # Keep the band's main piece(s): stray bits cut off from it (a speck on an ear) go back to the body.
            comps, left_ = [], set(band)
            while left_:
                stack = [left_.pop()]
                comp = set(stack)
                while stack:
                    f = stack.pop()
                    for e in f.edges:
                        for g in e.link_faces:
                            if g in left_:
                                left_.discard(g)
                                comp.add(g)
                                stack.append(g)
                comps.append(comp)
            big = max(sum(f.calc_area() for f in comp) for comp in comps)
            band = set().union(*[comp for comp in comps if sum(f.calc_area() for f in comp) >= 0.25 * big])
            # Old glow faces outside the band take a neighbouring body colour.
            for _ in range(10):
                left = [f for f in bm.faces if f.material_index == 1 and f not in band]
                if not left:
                    break
                for f in left:
                    body = [g for e in f.edges for g in e.link_faces if g.material_index == 0 and g not in band]
                    if body:
                        f.material_index = 0
                        for lp in f.loops:
                            lp[uvl].uv = body[0].loops[0][uvl].uv
            for f in band:
                f.material_index = 1
                for lp in f.loops:
                    lp[uvl].uv = glow_uv
            region = list(band)
            key = lambda co: (round(co.x, 6), round(co.y, 6), round(co.z, 6))
            normals = {}  # outward direction per band vertex, keyed by position (extrusion makes new verts there)
            for f in region:
                for v in f.verts:
                    normals[key(v.co)] = normals.get(key(v.co), f.normal * 0) + f.normal
            res = bmesh.ops.extrude_face_region(bm, geom=region)
            for v in [g for g in res["geom"] if isinstance(g, bmesh.types.BMVert)]:
                nv = normals.get(key(v.co))
                if nv is not None and nv.length > 0:
                    v.co += nv.normalized() * dist
                for f in v.link_faces:
                    f.material_index = 1
                    for lp in f.loops:
                        lp[uvl].uv = glow_uv
            bmesh.ops.triangulate(bm, faces=bm.faces)
            bm.to_mesh(me)
            stats["glow_raise_m"] = round(dist, 4)
            stats["glow_band_faces"] = len(region)
        bm.free()
    used = Counter(int(i) for i in face_sw)
    stats["swatches"] = {swatches[i]["id"]: round(c / len(face_sw), 4) for i, c in used.most_common()}
    stats["min_island_faces"] = limit

bpy.ops.object.select_all(action="SELECT")
bpy.ops.export_scene.gltf(filepath=dst, export_format="GLB", use_selection=True)
with open(report, "w") as f:
    json.dump(stats, f, indent=1)
print(json.dumps(stats))
