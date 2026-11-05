// Enemy telegraphs (style guide §4 and §7): a hard bright edge at full strength from frame 0, a dark outer rim, a
// hostile-red fill that grows toward impact, and a white flash on the last 6 frames. Always drawn on top.
// The quad's local +Z (UV.y up) is the telegraph's forward direction.
//   shape 0 = line: quad t_length x t_width, starting at the quad's back edge
//   shape 1 = circle, 2 = arc (half-angle `t_width`), 3 = fan (`count` rays over +-`t_width`): quad 2R x 2R around the origin
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;

uniform int shape = 0;
uniform float t_length = 5.0;
uniform float t_width = 1.0;
uniform int count = 3;
uniform float progress = 0.0;
uniform float flash = 0.0;
uniform float edge_width = 0.12;
uniform float rim_width = 0.07;
// Fan rays: half-width, and a fade once firing starts (M1 playtest C6: only thin turning rays stay during the volleys).
uniform float ray_half = 0.12;
uniform float faded = 0.0;
// A tracking laser builds toward the shot; locked = full width, hot (M1 playtest C7).
uniform float glow = 0.0;

const vec3 C_HOSTILE = vec3(1.0, 0.176, 0.333);
const vec3 C_HOT = vec3(1.0, 0.88, 0.9);
const vec3 C_RIM = vec3(0.10, 0.04, 0.063);

void fragment() {
	float d;      // signed distance to the outline (negative inside), units
	float fill;   // 1 where the progress fill has reached
	if (shape == 0) {
		vec2 p = vec2((UV.x - 0.5) * t_width, UV.y * t_length); // p.y = distance along the line from its start
		vec2 q = abs(p - vec2(0.0, t_length * 0.5)) - vec2(t_width * 0.5, t_length * 0.5);
		d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
		fill = step(p.y, progress * t_length);
	} else {
		vec2 p = (UV - 0.5) * 2.0 * t_length;
		float r = length(p);
		float a = atan(p.x, p.y); // 0 = forward
		if (shape == 1) {
			d = r - t_length;
		} else if (shape == 2) {
			d = max(r - t_length, (abs(a) - t_width) * r); // inside the radius and within the half-angle
		} else {
			float best = 1e3;
			for (int i = 0; i < 9; i++) {
				if (i >= count) break;
				float ra = count > 1 ? mix(-t_width, t_width, float(i) / float(count - 1)) : 0.0;
				best = min(best, abs(a - ra) * r);
			}
			d = max(r - t_length, best - ray_half);
		}
		fill = step(r, progress * t_length);
	}
	if (d > 0.0) discard;
	vec3 col;
	float alpha;
	if (d > -rim_width) {
		col = C_RIM; alpha = 1.0;
	} else if (d > -rim_width - edge_width) {
		col = C_HOT; alpha = 1.0;
	} else {
		col = C_HOSTILE;
		alpha = mix(0.12, 0.45, fill);
	}
	col = mix(col, C_HOT, glow * 0.6);
	alpha = mix(alpha, 1.0, glow * 0.6);
	ALBEDO = mix(col, vec3(1.0), flash * 0.85);
	ALPHA = max(alpha, flash * 0.7) * mix(1.0, 0.5, faded);
}
