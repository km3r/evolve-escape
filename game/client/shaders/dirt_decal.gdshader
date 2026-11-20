// Stage dirt (playtest 2026-11-17 G10; docs/art/stage-dirt.md): flat decals for stains, scorch marks, puddles, scuffs,
// chips, edge grime and wall drips. Ground layer (style guide section 3, layer 6): low contrast, soft shapes, nothing
// high-frequency; drawn under every telegraph, hazard, pickup and marker (low render priority, no depth write).
// One material per dirt kind; each instance carries its tint + strength in COLOR and a seed in INSTANCE_CUSTOM.x.
// q is the decal's own 0..1 square: x along the decal, y across (floor: y grows away from a wall for "edge";
// wall: y grows downward from the top).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

// 0 blob (stain), 1 scorch, 2 puddle, 3 scuff, 4 chips, 5 streak (wall drip), 6 edge (grime along a wall base).
uniform int shape = 0;
// The mesh is a PlaneMesh facing +Z (wall) rather than +Y (floor).
uniform bool wall = false;

varying vec4 inst_color;
varying float inst_seed;
varying vec2 q;

void vertex() {
	inst_color = COLOR;
	inst_seed = INSTANCE_CUSTOM.x;
	q = wall ? vec2(VERTEX.x + 0.5, 0.5 - VERTEX.y) : vec2(VERTEX.x + 0.5, VERTEX.z + 0.5);
}

float hash11(float n) {
	return fract(sin(n * 127.1 + 311.7) * 43758.5453);
}

float hash21(vec2 p) {
	return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

// A smooth wobbly radius around a circle: the outline of a blob.
float wobble(vec2 p, float s, float amount) {
	float a = atan(p.y, p.x);
	vec2 d = vec2(cos(a), sin(a));
	return 1.0 - amount + amount * (vnoise(d * 1.7 + vec2(s * 41.0, s * 17.0)) * 1.6 + 0.4 * vnoise(d * 3.9 + vec2(s * 9.0, 5.0)) - 0.35);
}

void fragment() {
	vec2 p = (q - 0.5) * 2.0;
	float s = fract(inst_seed);
	float m = 0.0;
	float shade = 1.0;

	if (shape == 0) {
		// Stain: a soft blob, mottled, a touch darker toward its dried rim.
		float r = length(p);
		float w = wobble(p, s, 0.28);
		float edge = 1.0 - smoothstep(w - 0.45, w, r);
		float rim = smoothstep(0.45, 0.95, r / max(w, 0.2)) * (1.0 - smoothstep(0.9, 1.05, r / max(w, 0.2)));
		m = edge * (0.62 + 0.28 * vnoise(p * 2.6 + vec2(s * 23.0, 3.0)) + 0.35 * rim);
	} else if (shape == 1) {
		// Scorch: a dark core thinning into soot rays.
		float r = length(p);
		float a = atan(p.y, p.x);
		float rays = 0.78 + 0.22 * vnoise(vec2(a * 2.2 + s * 31.0, 1.5));
		float w = wobble(p, s, 0.22) * rays;
		float t = clamp(1.0 - r / max(w, 0.2), 0.0, 1.0);
		m = pow(t, 0.85) * (0.7 + 0.3 * vnoise(p * 3.4 + vec2(s * 13.0, 9.0)));
	} else if (shape == 2) {
		// Puddle: a smooth, evenly filled blob with a crisp wet edge and a faint lighter sheen on one side.
		float r = length(p);
		float w = wobble(p, s, 0.18);
		float edge = 1.0 - smoothstep(w - 0.07, w, r);
		float wet = smoothstep(w - 0.16, w - 0.04, r) * edge;
		m = edge * (0.8 + 0.2 * wet);
		float sheen = smoothstep(0.1, 0.5, dot(normalize(p + vec2(0.001)), vec2(-0.6, -0.8)) * (1.0 - r)) * 0.35;
		shade = 1.0 + sheen * 0.8 - wet * 0.25;
	} else if (shape == 3) {
		// Scuffs: three thin parallel smears along x, uneven lengths, slightly bent.
		for (int i = 0; i < 3; i++) {
			float fi = float(i);
			float yc = (hash11(s * 7.0 + fi * 3.1) - 0.5) * 1.1;
			float len = 0.45 + 0.5 * hash11(s * 13.0 + fi * 5.7);
			float off = 0.08 * sin(p.x * 3.0 + fi * 2.0 + s * 20.0);
			float line = 1.0 - smoothstep(0.03, 0.1, abs(p.y - yc - off));
			float ends = 1.0 - smoothstep(len - 0.35, len, abs(p.x));
			m = max(m, line * ends * (0.7 + 0.3 * vnoise(vec2(p.x * 5.0 + fi * 11.0, s * 17.0))));
		}
	} else if (shape == 4) {
		// Chips: a small hard-edged angular shard with a darker edge.
		float r = length(p);
		float a = atan(p.y, p.x);
		float lobe = hash11(floor((a + 3.1416) / 1.2566) + s * 53.0);
		float w = 0.62 + 0.36 * lobe;
		m = 1.0 - smoothstep(w - 0.06, w, r);
		shade = mix(1.0, 0.62, smoothstep(w * 0.6, w, r));
	} else if (shape == 5) {
		// Wall streak: a drip hanging from the top (q.y = 0), narrowing, ending in a soft drop.
		float v = q.y;
		float wd = mix(0.5, 0.14, pow(v, 0.7)) * (0.85 + 0.15 * vnoise(vec2(v * 6.0, s * 29.0)));
		float side = 1.0 - smoothstep(wd * 0.5, wd, abs(p.x + 0.12 * (vnoise(vec2(v * 3.0, s * 7.0)) - 0.5)));
		float tail = 1.0 - smoothstep(0.55, 1.0, v);
		m = side * tail * (0.45 + 0.55 * (1.0 - v));
	} else {
		// Edge grime: darkest at the wall base (q.y = 0), fading out across the floor; ends and thickness vary.
		float across = pow(1.0 - smoothstep(0.0, 1.0, q.y), 1.4);
		float along = smoothstep(0.0, 0.2, q.x) * (1.0 - smoothstep(0.8, 1.0, q.x));
		m = across * along * (0.55 + 0.45 * vnoise(vec2(q.x * 4.0 + s * 37.0, q.y * 2.0)));
	}

	ALBEDO = inst_color.rgb * shade;
	ALPHA = clamp(m, 0.0, 1.0) * inst_color.a;
}
