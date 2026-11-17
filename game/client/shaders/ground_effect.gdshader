// Ground effects and the friendly-vs-hostile edge rule (art style guide §4). Draw on a flat quad (PlaneMesh) sized
// 2 * half_size units. The shape is a circle (radius = half_size.x) or, with `rectangle`, the full quad.
//   Hostile (anything that can hurt a player): a hard bright edge >= 3 px at max zoom with a dark outer rim,
//     translucent hostile-red fill with diagonal hazard stripes crawling inward. Drawn on top of everything.
//   Friendly (player-made areas): a soft feathered blobby edge, no line, <= 35% opacity element tint, slow swirl.
//   style 1 (hostile, the Lockdown AI live floor; user 2026-11-17 "the area effect that lingered wasn't clear"): an
//     electrified floor. Stronger stripes (0.30-0.55, vfx-language.md section 1 "Live floor"), white-hot arcs crackling
//     along it, a 10-frame strike as it goes live (`strike`), and the hot edge burns down like a fuse with the time it
//     has left (`left01`), so the edge that's gone shows how soon the floor dies.
//   style 2 (door warning, lockdown-ai.md "Rise"): amber and black chevrons crawling along a door that is about to rise.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform bool hostile = false;
uniform bool rectangle = false;
uniform vec3 tint : source_color = vec3(0.61, 0.88, 0.23);
uniform vec2 half_size = vec2(2.5, 2.5);
// 0.12 u is >= 3 px at max zoom (28 px per unit at 800p).
uniform float edge_width = 0.12;
uniform float rim_width = 0.08;
uniform int style = 0;
uniform float left01 = 1.0;
uniform float strike = 0.0;
uniform bool reduce_flash = false;

const vec3 HOSTILE = vec3(1.0, 0.176, 0.333);
const vec3 HOSTILE_HOT = vec3(1.0, 0.85, 0.88);
const vec3 HOSTILE_RIM = vec3(0.10, 0.04, 0.063);
const vec3 AMBER = vec3(1.0, 0.78, 0.15);

float hash(float n) { return fract(sin(n) * 43758.5453); }
float noise(float x) { float i = floor(x); float f = fract(x); f = f * f * (3.0 - 2.0 * f); return mix(hash(i), hash(i + 1.0), f) * 2.0 - 1.0; }

// Clockwise position around a rectangle's outline, 0..1, from its -x,+y corner.
float perimeter01(vec2 p, vec2 h) {
	float dx = h.x - abs(p.x), dy = h.y - abs(p.y), s;
	if (dy < dx) s = p.y > 0.0 ? p.x + h.x : 2.0 * h.x + 2.0 * h.y + (h.x - p.x);
	else s = p.x > 0.0 ? 2.0 * h.x + (h.y - p.y) : 4.0 * h.x + 2.0 * h.y + (p.y + h.y);
	return s / (4.0 * (h.x + h.y));
}

// A crackling arc along the x axis at height y0 (units), white-hot core with a glow.
float arc(vec2 q, float y0, float amp, float seed) {
	float y = y0 + amp * (noise(q.x * 1.3 + seed) + 0.5 * noise(q.x * 3.7 - seed * 1.7));
	float d = abs(q.y - y);
	return (1.0 - smoothstep(0.025, 0.05, d)) + 0.35 * (1.0 - smoothstep(0.05, 0.2, d));
}

// Signed distance to the shape's outline in units (negative inside).
float shape_distance(vec2 p) {
	if (rectangle) {
		vec2 q = abs(p) - half_size;
		return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
	}
	return length(p) - half_size.x;
}

void fragment() {
	vec2 p = (UV - 0.5) * half_size * 2.0; // units from the centre
	float d = shape_distance(p);
	if (style == 2) {
		// Door warning: amber/black chevrons pointing along the door, crawling, with a hard amber edge.
		if (d > 0.0) discard;
		bool lx = half_size.x >= half_size.y;
		float along = lx ? p.x : p.y, across = lx ? p.y : p.x;
		float chev = step(0.5, fract(along * 0.8 + abs(across) * 0.8 - TIME * 1.2));
		if (d > -rim_width) { ALBEDO = HOSTILE_RIM; ALPHA = 1.0; }
		else if (d > -rim_width - edge_width) { ALBEDO = AMBER; ALPHA = 1.0; }
		else { ALBEDO = mix(vec3(0.08, 0.07, 0.05), AMBER, chev); ALPHA = mix(0.55, 0.8, chev); }
	} else if (hostile && style == 1) {
		if (d > 0.0) discard;
		bool lx = half_size.x >= half_size.y;
		vec2 q = lx ? p : p.yx;
		float hw = lx ? half_size.y : half_size.x;
		if (d > -rim_width) {
			ALBEDO = HOSTILE_RIM;
			ALPHA = 1.0;
		} else if (d > -rim_width - edge_width * 1.5) {
			// The fuse: the hot edge is left only on the share of the outline that matches the time left.
			float at = rectangle ? perimeter01(p, half_size) : fract(atan(p.x, p.y) / 6.2831853 + 1.0);
			bool lit = at < left01;
			float tip = 1.0 - smoothstep(0.0, 0.012, abs(at - left01));
			ALBEDO = lit ? mix(HOSTILE_HOT, vec3(1.0), tip) : HOSTILE * 0.55;
			ALPHA = lit ? 1.0 : 0.8;
		} else {
			float stripe = step(0.5, fract((p.x + p.y) * 0.9 - d * 0.25 + TIME * 0.35));
			// Arcs re-strike at 8 Hz (thin lines, far under 10% of the screen); flash reduction lets them drift instead.
			float seed = reduce_flash ? TIME * 0.6 : floor(TIME * 8.0) * 7.31;
			float e = arc(q, hw * 0.35, hw * 0.3, seed) + arc(q, -hw * 0.35, hw * 0.3, seed + 3.7);
			e = clamp(e, 0.0, 1.0);
			vec3 col = mix(HOSTILE, HOSTILE_HOT, e);
			// The strike lights the floor, never hides who stands on it: white at most 0.7 over the stripes.
			col = mix(col, vec3(1.0), strike * 0.8);
			ALBEDO = col;
			ALPHA = max(max(mix(0.30, 0.55, stripe), e * 0.95), strike * 0.7);
		}
	} else if (hostile) {
		if (d > 0.0) discard;
		if (d > -rim_width) {
			ALBEDO = HOSTILE_RIM;
			ALPHA = 1.0;
		} else if (d > -rim_width - edge_width) {
			ALBEDO = HOSTILE_HOT;
			ALPHA = 1.0;
		} else {
			// Diagonal stripes crawling inward.
			float stripe = step(0.5, fract((p.x + p.y) * 0.9 - d * 0.25 + TIME * 0.35));
			ALBEDO = HOSTILE;
			ALPHA = mix(0.18, 0.38, stripe);
		}
	} else {
		// A blobby outline that drifts, and a soft feathered falloff with no line.
		float a = atan(p.y, p.x);
		float scale = min(half_size.x, half_size.y);
		float wobble = 0.06 * scale * sin(a * 3.0 + TIME * 0.5) + 0.04 * scale * sin(a * 5.0 - TIME * 0.3);
		float edge = -0.12 * scale + wobble;
		float soft = 1.0 - smoothstep(edge - 0.35 * scale, edge, d);
		float swirl = 0.85 + 0.15 * sin(length(p) * 3.0 - TIME * 1.2 + a * 2.0);
		ALBEDO = tint;
		ALPHA = clamp(soft * 0.35 * swirl, 0.0, 0.35);
		if (ALPHA <= 0.001) discard;
	}
}
