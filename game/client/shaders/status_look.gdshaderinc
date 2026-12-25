// Element status looks on model enemies (M6 B5; style guide §5 element table, §10: statuses are shader states with a
// motion cue, no icons on crowds). Shared by the model overlays (hostile_rim, elite_overlay). The client sets, per enemy,
// the strongest status's element colour and strength and that element's look (presentation/elements/*.json "statusLook").
//   look 1 "rise"   (thermal): an orange glow climbing from the feet, flickering
//   look 2 "frost"  (cryo):    frost on the upward faces, a few sparkles (a full freeze uses the pale ice shell instead)
//   look 3 "strobe" (shock):   a yellow strobe at 8 Hz and a small jitter (steady with flash reduction)
//   look 4 "spots"  (toxic):   the body darkened, green spots pulsing slowly
instance uniform vec4 status_color = vec4(0.0);
instance uniform float status_look = 0.0;
// The enemy's height in metres (the client sets it from the model), so a look scales with the body.
instance uniform float status_height = 1.0;
// The body as an upright ellipsoid around the node (F12; the client sets it from the model's bounds, in metres):
// x = centre height, y = horizontal radius, z = vertical radius. Zero = unset (a capsule from status_height).
// y < 0 = the model has true smooth normals (sculpt.py, hero.py): use those, so a long or many-limbed body is edged right.
instance uniform vec3 status_body = vec3(0.0);
uniform bool steady_status = false;

float st_hash(vec3 p) { return fract(sin(dot(p, vec3(12.9898, 78.233, 37.719))) * 43758.5453); }

// Smooth value noise (0..1), continuous across faces, so patterns cross polygon edges without a seam.
float st_noise(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = mix(mix(st_hash(i), st_hash(i + vec3(1, 0, 0)), f.x), mix(st_hash(i + vec3(0, 1, 0)), st_hash(i + vec3(1, 1, 0)), f.x), f.y);
	float b = mix(mix(st_hash(i + vec3(0, 0, 1)), st_hash(i + vec3(1, 0, 1)), f.x), mix(st_hash(i + vec3(0, 1, 1)), st_hash(i + vec3(1, 1, 1)), f.x), f.y);
	return mix(a, b, f.z);
}

// Playtest 2026-11-16 F12: the overlays lit whole polygons ("individual jagged polygons"), because a low-poly model's
// normals are per face. They use this smooth stand-in instead: the direction from the body's core (an upright capsule
// from the node origin, status_height tall) to the point, interpolated per vertex, so a rim or a frost cap follows the
// body's shape, not its facets. `local` = world position minus the node's origin. With `status_body` set, the core is
// that ellipsoid instead (a wide, low crawler would otherwise be all edge).
vec3 shape_normal(vec3 local, vec3 own) {
	if (status_body.y < 0.0) return own;
	if (status_body.y > 0.0) {
		vec3 d = vec3(local.x, local.y - status_body.x, local.z);
		vec3 n = d / vec3(status_body.y * status_body.y, status_body.z * status_body.z, status_body.y * status_body.y);
		float ln = length(n);
		return ln > 1e-6 ? n / ln : vec3(0.0, 1.0, 0.0);
	}
	float h = max(0.2, status_height);
	float r = 0.3 * h;
	vec3 n = vec3(local.x, local.y - clamp(local.y, r, max(r, h - r)), local.z);
	float l = length(n);
	return l > 1e-4 ? n / l : vec3(0.0, 1.0, 0.0);
}

// Vertex: the shock jitter (the overlay shell buzzes around the body). F12: pushed out from the body's axis by position,
// not along the face normal, so the faces of a flat-shaded model move together instead of splitting apart.
vec3 status_vertex(vec3 v, vec3 n) {
	if (int(status_look + 0.5) == 3 && status_color.a > 0.0 && !steady_status) {
		float k = floor(TIME * 8.0);
		vec3 out_dir = vec3(v.x, 0.0, v.z);
		float l = length(out_dir);
		out_dir = l > 1e-4 ? out_dir / l : vec3(0.0, 1.0, 0.0);
		v += out_dir * 0.03 * status_color.a * (st_hash(vec3(k, floor(v.y * 3.0), 1.0)) - 0.3);
	}
	return v;
}

// Fragment: the status layer as colour + alpha, to put under the hostile rim. `h` = height above the enemy's feet (m),
// `up` = how much the body faces up there (shape_normal's y), `wp` = position relative to the node (body space),
// `facing` = the smooth shape normal toward the camera.
vec4 status_layer(float h, float up, vec3 wp, float facing) {
	float s = clamp(status_color.a, 0.0, 1.0);
	int look = int(status_look + 0.5);
	if (s <= 0.0 || look == 0) return vec4(0.0);
	vec3 c = status_color.rgb;
	if (look == 1) {
		// Flame tongues climbing from the feet: up to 35-85% of the body with strength, a ragged flickering top.
		float hh = h / max(0.2, status_height);
		float tongue = 0.75 + 0.25 * sin(wp.x * 9.0 + TIME * 7.0) * sin(wp.z * 7.0 - TIME * 5.0);
		float top = (0.35 + 0.5 * s) * (steady_status ? 1.0 : tongue);
		float g = 1.0 - smoothstep(top * 0.6, top, hh);
		return vec4(mix(c, vec3(1.0, 0.85, 0.4), 0.35 * (1.0 - hh / max(top, 0.01))), g * (0.45 + 0.4 * s));
	} else if (look == 2) {
		// Frost settling on the top of the body in soft drifts (a full freeze is the pale ice shell instead), a few
		// sparkles. `wp` is body space here, so the frost rides with the enemy.
		float patch = smoothstep(0.63, 0.71, st_noise(wp * 9.0) + 0.15 * (s - 0.5));
		float frost = smoothstep(0.2, 0.75, up) * patch;
		vec3 sc = floor(wp * 9.0);
		float tw = step(0.92, st_hash(sc)) * (0.5 + 0.5 * sin(TIME * 5.0 + st_hash(sc + 3.0) * 30.0)) * smoothstep(0.1, 0.4, up)
			* (1.0 - smoothstep(0.18, 0.3, length(fract(wp * 9.0) - 0.5)));
		vec3 col = mix(vec3(0.85, 0.96, 1.0), vec3(1.0), tw);
		return vec4(col, max(frost * (0.45 + 0.4 * s), tw * s));
	} else if (look == 3) {
		// A yellow strobe at 8 Hz plus white crackle lines that jump each strobe step.
		float on = steady_status ? 0.6 : step(0.5, fract(TIME * 8.0));
		float edge = pow(1.0 - facing, 1.5);
		float k = steady_status ? 0.0 : floor(TIME * 8.0);
		float crack = 1.0 - smoothstep(0.0, 0.06, abs(sin(wp.x * 11.0 + wp.z * 7.0 + 3.0 * sin(wp.y * 13.0 + k * 1.7) + k)));
		vec3 col = mix(mix(c, vec3(1.0), 0.3 * on), vec3(1.0), crack);
		return vec4(col, max((0.06 + 0.45 * on) * s * (0.5 + 0.5 * edge), crack * 0.9 * s));
	} else if (look == 4) {
		// Darkened body, soft acid blotches pulsing slowly (noise in body space: no cell edges, no facet cuts).
		float n = st_noise(wp * 8.0);
		float spot = smoothstep(0.62, 0.7, n);
		float pulse = 0.55 + 0.45 * sin(TIME * 2.4 + st_noise(wp * 1.3) * 6.0);
		vec3 dark = vec3(0.07, 0.10, 0.04);
		vec3 col = mix(dark, mix(c, vec3(0.9, 1.0, 0.6), 0.25 * pulse), spot);
		return vec4(col, mix(0.4 * s, 0.95, spot * pulse * s));
	}
	return vec4(0.0);
}

// Put `top` (premultiplied-free colour + alpha) over `under`.
vec4 status_over(vec4 top, vec4 under) {
	float a = top.a + under.a * (1.0 - top.a);
	if (a <= 1e-4) return vec4(0.0);
	return vec4((top.rgb * top.a + under.rgb * under.a * (1.0 - top.a)) / a, a);
}
