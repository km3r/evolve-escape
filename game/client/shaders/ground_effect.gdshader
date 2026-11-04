// Ground effects and the friendly-vs-hostile edge rule (art style guide §4). Draw on a flat quad (PlaneMesh) whose
// size is `quad_size` units; the shape is a circle filling the quad.
//   Hostile (anything that can hurt a player): a hard bright edge >= 3 px at max zoom with a dark outer rim,
//     translucent hostile-red fill with diagonal hazard stripes crawling inward. Drawn on top of everything.
//   Friendly (player-made areas): a soft feathered blobby edge, no line, <= 35% opacity element tint, slow swirl outward.
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform bool hostile = false;
uniform vec3 tint : source_color = vec3(0.61, 0.88, 0.23);
uniform float quad_size = 5.0;
// 0.12 u is >= 3 px at max zoom (28 px per unit at 800p).
uniform float edge_width = 0.12;
uniform float rim_width = 0.08;

const vec3 HOSTILE = vec3(1.0, 0.176, 0.333);
const vec3 HOSTILE_HOT = vec3(1.0, 0.85, 0.88);
const vec3 HOSTILE_RIM = vec3(0.10, 0.04, 0.063);

void fragment() {
	vec2 p = (UV - 0.5) * quad_size;           // units from the centre
	float r = length(p);
	float outer = quad_size * 0.5;

	if (hostile) {
		float rim_out = outer;
		float rim_in = rim_out - rim_width;
		float edge_in = rim_in - edge_width;
		if (r > rim_out) discard;
		if (r > rim_in) {
			ALBEDO = HOSTILE_RIM;
			ALPHA = 1.0;
		} else if (r > edge_in) {
			ALBEDO = HOSTILE_HOT;
			ALPHA = 1.0;
		} else {
			// Diagonal stripes crawling inward.
			float stripe = step(0.5, fract((p.x + p.y) * 0.9 + r * 0.25 + TIME * 0.35));
			ALBEDO = HOSTILE;
			ALPHA = mix(0.18, 0.38, stripe);
		}
	} else {
		// Blobby outline that drifts, and a soft feathered falloff with no line.
		float a = atan(p.y, p.x);
		float wobble = 0.06 * outer * sin(a * 3.0 + TIME * 0.5) + 0.04 * outer * sin(a * 5.0 - TIME * 0.3);
		float edge = outer * 0.88 + wobble;
		float soft = 1.0 - smoothstep(edge - outer * 0.35, edge, r);
		float swirl = 0.85 + 0.15 * sin(r * 3.0 - TIME * 1.2 + a * 2.0);
		ALBEDO = tint;
		ALPHA = clamp(soft * 0.35 * swirl, 0.0, 0.35);
		if (ALPHA <= 0.001) discard;
	}
}
