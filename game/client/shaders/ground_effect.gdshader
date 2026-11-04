// Ground effects and the friendly-vs-hostile edge rule (art style guide §4). Draw on a flat quad (PlaneMesh) sized
// 2 * half_size units. The shape is a circle (radius = half_size.x) or, with `rectangle`, the full quad.
//   Hostile (anything that can hurt a player): a hard bright edge >= 3 px at max zoom with a dark outer rim,
//     translucent hostile-red fill with diagonal hazard stripes crawling inward. Drawn on top of everything.
//   Friendly (player-made areas): a soft feathered blobby edge, no line, <= 35% opacity element tint, slow swirl.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform bool hostile = false;
uniform bool rectangle = false;
uniform vec3 tint : source_color = vec3(0.61, 0.88, 0.23);
uniform vec2 half_size = vec2(2.5, 2.5);
// 0.12 u is >= 3 px at max zoom (28 px per unit at 800p).
uniform float edge_width = 0.12;
uniform float rim_width = 0.08;

const vec3 HOSTILE = vec3(1.0, 0.176, 0.333);
const vec3 HOSTILE_HOT = vec3(1.0, 0.85, 0.88);
const vec3 HOSTILE_RIM = vec3(0.10, 0.04, 0.063);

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
	if (hostile) {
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
