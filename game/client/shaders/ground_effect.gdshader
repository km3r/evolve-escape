// Ground effects and the friendly-vs-hostile edge rule (art style guide §4). Draw on a flat quad (PlaneMesh) sized
// 2 * half_size units. The shape is a circle (radius = half_size.x) or, with `rectangle`, the full quad.
//   Hostile (anything that can hurt a player): filled to the true edge in two flat tones of hostile red whose facets shift
//     slowly, inside the models' dark line (facets.gdshaderinc, user 2026-12-30). No stripes; only the live floor has them. Drawn on top of everything.
//   Friendly (player-made areas): a soft feathered blobby edge, no line, <= 35% opacity element tint, slow swirl.
//   style 1 (hostile, the Lockdown AI live floor; user 2026-11-17 "the area effect that lingered wasn't clear"): an
//     electrified floor. Stronger stripes (0.30-0.55, vfx-language.md section 1 "Live floor"), white-hot arcs crackling
//     along it, a 10-frame strike as it goes live (`strike`). Its end is announced, not guessed: `ending` (0 -> 1 over
//     the last 0.5 s) blinks the whole floor at 2.5 Hz (dims with flash reduction), and `fade` (0 -> 1) is the
//     power-down after it dies: the arcs stop at once and the stripes drain in 12 frames.
//   style 2 (door warning, lockdown-ai.md "Rise"): amber/black hazard stripes on the rail (|across| < `core_half`), and
//     amber arrows on the floor either side pointing away from it (a rising door pushes bodies off the line).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://shaders/facets.gdshaderinc"

uniform bool hostile = false;
uniform bool rectangle = false;
uniform vec3 tint : source_color = vec3(0.61, 0.88, 0.23);
uniform vec2 half_size = vec2(2.5, 2.5);
// 0.12 u is >= 3 px at max zoom (28 px per unit at 800p).
uniform float edge_width = 0.12;
uniform float rim_width = 0.08; // the door rail's band only
uniform int style = 0;
uniform float strike = 0.0;
uniform float ending = 0.0;
uniform float fade = 0.0;
uniform float strength = 1.0; // friendly only: a trail's clouds overlap, so each is fainter
uniform float core_half = 0.37;
uniform bool reduce_flash = false;

const vec3 HOSTILE_RIM = vec3(0.10, 0.04, 0.063); // the door rail
const vec3 AMBER = vec3(1.0, 0.78, 0.15);

float hash(float n) { return fract(sin(n) * 43758.5453); }
// The live floor's stripes, crawling: 0 or 1 with a clean edge.
float bands(vec2 p) {
	float s = abs(fract((p.x + p.y) * 0.9 + TIME * 0.35) - 0.5); // 0 mid-stripe
	return clamp((0.25 - s) / max(fwidth(p.x + p.y) * 0.9, 1e-4) + 0.5, 0.0, 1.0);
}
float noise(float x) { float i = floor(x); float f = fract(x); f = f * f * (3.0 - 2.0 * f); return mix(hash(i), hash(i + 1.0), f) * 2.0 - 1.0; }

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
		// Door warning: hazard stripes on the rail, push arrows either side (pointing away), both crawling.
		if (d > 0.0) discard;
		bool lx = half_size.x >= half_size.y;
		float along = lx ? p.x : p.y, across = lx ? p.y : p.x;
		float ac = abs(across);
		if (ac < core_half) {
			float cd = ac - core_half; // the stripe band's own edge
			float stripe = step(0.5, fract((along + across) * 1.6 - TIME * 0.8));
			if (cd > -rim_width) { ALBEDO = HOSTILE_RIM; ALPHA = 1.0; }
			else { ALBEDO = mix(vec3(0.08, 0.07, 0.05), AMBER, stripe); ALPHA = mix(0.75, 0.95, stripe); }
		} else {
			// Arrows every 1.4 u along the line, pointing away from it, sliding outward and fading with distance.
			float out_ = ac - core_half;                       // 0 at the band's edge
			float span = max(0.01, (lx ? half_size.y : half_size.x) - core_half);
			float u = fract(along / 1.4) - 0.5;                // -0.5..0.5 across one arrow cell
			float v = fract(out_ / span * 1.0 - TIME * 1.1);   // 0..1 outward, sliding
			float head = abs(u) * 1.6 + v * 0.9;               // a chevron pointing outward (its tip is the far end)
			float arrow = step(0.62, head) * (1.0 - step(0.86, head)) * step(abs(u), 0.32);
			if (arrow < 0.5) discard;
			ALBEDO = AMBER;
			ALPHA = 0.85 * (1.0 - smoothstep(0.3, 1.0, out_ / span));
		}
	} else if (hostile && style == 1) {
		float cut = past(-d);
		bool lx = half_size.x >= half_size.y;
		vec2 q = lx ? p : p.yx;
		float hw = lx ? half_size.y : half_size.x;
		{
			float cutx = facets(p, 0.62).x, edge = 1.0 - past(-d - 0.12 - 0.18 * cutx), rim = 1.0 - past(-d - 0.05), stripe = bands(p);
			// Arcs re-strike at 8 Hz (thin lines, far under 10% of the screen); flash reduction lets them drift instead.
			float seed = reduce_flash ? TIME * 0.6 : floor(TIME * 8.0) * 7.31;
			float e = arc(q, hw * 0.35, hw * 0.3, seed) + arc(q, -hw * 0.35, hw * 0.3, seed + 3.7);
			e = clamp(e, 0.0, 1.0) * step(fade, 0.0); // a power-down: the arcs stop at once
			vec3 col = mix(mix(C_HOSTILE, C_RIM, rim), vec3(1.0, 0.8, 0.84), e);
			// The strike lights the floor, never hides who stands on it: white at most 0.7 over the stripes.
			col = mix(col, vec3(1.0), strike * 0.8);
			ALBEDO = col;
			ALPHA = max(max(max(mix(0.24, 0.55, stripe), edge * 0.95), e * 0.95), strike * 0.7) * cut;
		}
		// The end: the last 0.5 s blink (flash reduction: a steady dim instead); then the whole floor drains.
		float off = ending > 0.0 ? (reduce_flash ? 0.45 : 0.35 * step(0.5, fract(TIME * 2.5))) : 0.0;
		ALPHA *= (1.0 - off) * (1.0 - fade);
	} else if (hostile) {
		if (rectangle) d = max(d, (abs(p.x) - half_size.x + abs(p.y) - half_size.y + min(0.34, min(half_size.x, half_size.y) * 0.6)) * 0.7071); // cut corners, as a warning's
		// Two slow layers of facets over each other: where they add up it is thick. The pool heaves in flat, straight-sided patches.
		float thick = past((facets(p + vec2(TIME * 0.22, TIME * 0.09), 1.0).x + facets(p + vec2(5.3 - TIME * 0.13, 2.1 + TIME * 0.17), 0.8).x) * 0.5 - 0.5);
		float rim = 1.0 - past(-d - 0.06), edge = 1.0 - past(-d - 0.1 - 0.22 * facets(p, 0.62).x);
		ALBEDO = mix(mix(mix(C_HOSTILE, C_RIM, 0.45), C_HOSTILE, max(thick, edge)), C_RIM, rim);
		ALPHA = max(max(mix(0.22, 0.36, thick), edge * 0.6), rim * 0.75) * past(-d);
	} else {
		// A blobby outline that drifts, and a soft feathered falloff with no line.
		float a = atan(p.y, p.x);
		float scale = min(half_size.x, half_size.y);
		float wobble = 0.06 * scale * sin(a * 3.0 + TIME * 0.5) + 0.04 * scale * sin(a * 5.0 - TIME * 0.3);
		float edge = -0.12 * scale + wobble;
		float soft = 1.0 - smoothstep(edge - 0.35 * scale, edge, d);
		float swirl = 0.85 + 0.15 * sin(length(p) * 3.0 - TIME * 1.2 + a * 2.0);
		ALBEDO = tint;
		ALPHA = clamp(soft * 0.35 * swirl, 0.0, 0.35) * strength;
		if (ALPHA <= 0.001) discard;
	}
}
