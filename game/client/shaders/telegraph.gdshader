// Enemy telegraphs vs attacks (docs/art/vfx-language.md, C11 2026-11-13: "an outline on the floor warns; solid white-hot
// light hurts"). Always drawn on top. The quad's local +Z (UV.y up) is the telegraph's forward direction.
//   shape 0 = line: quad t_length x t_width, starting at the quad's back edge
//   shape 1 = circle, 2 = arc (half-angle `t_width`), 3 = fan (`count` rays over +-`t_width`): quad 2R x 2R around the origin
//   mode 0 = warning (dark rim, bright edge, faint fill that firms up toward impact, a progress front; the last frames
//            brighten the EDGE only), 1 = active (the hit is happening: solid white-hot core), 2 = strike (the hit just
//            landed: white flash fading to hostile), 3 = fizzle (cancelled before impact: a grey edge fading out).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;

uniform int shape = 0;
uniform int mode = 0;
uniform float t_length = 5.0;
uniform float t_width = 1.0;
uniform int count = 3;
uniform float progress = 0.0;
uniform float final_beat = 0.0;
uniform float t01 = 0.0;
uniform float edge_alpha = 1.0;
uniform float rim_width = 0.07;
// Fan rays: half-width, and a fade once firing starts (M1 playtest C6: only thin turning rays stay during the volleys).
uniform float ray_half = 0.12;
uniform float faded = 0.0;
uniform bool reduce_flash = false;
// Flash reduction caps a big strike's brightness (ui-ux §20.7.2 area rule): the strike's alpha is scaled by this.
uniform float strike_gain = 1.0;
// The lighter inner line inside the dark rim (ui-ux §20.7.5 fix 2): kept for the telegraph's whole life, so the hostile
// shape reads where the red fill vanishes (protanopia).
uniform float inner_line = 0.05;
// Expanding ring (purge ring, Warden ring; lockdown-boss pass 2026-11-16): the ring's radius now (-1 = not a ring). The
// circle then shows only its outer edge (how far the ring will travel), a faint fill, and the 1 u band where the ring is:
// a hot outline while it charges at its start radius, solid white-hot while it travels.
uniform float ring_r = -1.0;
uniform float ring_half = 0.5;

const vec3 C_HOSTILE = vec3(1.0, 0.176, 0.333);
const vec3 C_HOT = vec3(1.0, 0.88, 0.9);
const vec3 C_RIM = vec3(0.10, 0.04, 0.063);
const vec3 C_FIZZLE = vec3(0.54, 0.54, 0.565);

void fragment() {
	float d;       // signed distance to the outline (negative inside), units
	float along;   // how far "in" this point is (line: along it; round shapes: radius)
	float reach;   // the progress front's position in the same units
	float across = 1.0; // line: |across| / half-width (the active core is the middle of the beam)
	if (shape == 0) {
		vec2 p = vec2((UV.x - 0.5) * t_width, UV.y * t_length);
		vec2 q = abs(p - vec2(0.0, t_length * 0.5)) - vec2(t_width * 0.5, t_length * 0.5);
		d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
		along = p.y;
		reach = progress * t_length;
		across = abs(p.x) / max(0.001, t_width * 0.5);
	} else {
		vec2 p = (UV - 0.5) * 2.0 * t_length;
		float r = length(p);
		float a = atan(p.x, p.y); // 0 = forward
		if (shape == 1) {
			d = r - t_length;
		} else if (shape == 2) {
			d = max(r - t_length, (abs(a) - t_width) * r);
		} else {
			float best = 1e3;
			for (int i = 0; i < 9; i++) {
				if (i >= count) break;
				float ra = count > 1 ? mix(-t_width, t_width, float(i) / float(count - 1)) : 0.0;
				best = min(best, abs(a - ra) * r);
			}
			d = max(r - t_length, best - ray_half);
		}
		along = r;
		reach = progress * t_length;
	}
	if (d > 0.0) discard;
	vec3 white = reduce_flash ? vec3(1.0, 0.56, 0.65) : vec3(1.0);
	float edge = mix(0.12, 0.18, final_beat);
	vec3 col;
	float alpha;
	if (shape == 1 && ring_r >= 0.0 && mode <= 1) {
		float band = abs(along - ring_r) - ring_half; // < 0 inside the ring band
		if (band < 0.0) {
			if (band > -rim_width) { col = C_RIM; alpha = 1.0; }
			else if (mode == 1) { col = white; alpha = 0.95; }
			else { col = mix(C_HOT, white, final_beat); alpha = 0.55 + 0.4 * progress; }
		} else if (d > -rim_width) { col = C_RIM; alpha = edge_alpha * 0.8; }
		else if (d > -rim_width - inner_line) { col = C_HOT; alpha = 0.6; }
		else { col = C_HOSTILE; alpha = along < ring_r ? 0.0 : 0.06; } // behind the ring is safe again
		ALBEDO = col;
		ALPHA = alpha;
	} else if (mode == 3) {
		// Fizzle: the edge only, grey, fading.
		if (d < -rim_width - edge) discard;
		col = C_FIZZLE;
		alpha = 1.0 - t01;
	} else if (mode == 2) {
		// Strike: white-hot for the first fifth, then cooling to hostile and fading.
		float k = clamp((t01 - 0.2) / 0.3, 0.0, 1.0);
		col = t01 < 0.2 ? white : mix(white, C_HOSTILE, k);
		alpha = (t01 < 0.2 ? 0.95 : 0.75 * (1.0 - (t01 - 0.2) / 0.8)) * strike_gain;
		if (t01 < 0.2 && d > -rim_width) col = C_RIM;
		else if (d > -rim_width - inner_line) { col = C_HOT; }
	} else if (mode == 1) {
		// Active: the hit is happening. Lines get a white core down the middle; round shapes a solid hot fill.
		if (d > -rim_width) { col = C_RIM; alpha = 1.0; }
		else if (d > -rim_width - inner_line) { col = C_HOT; alpha = 1.0; }
		else if (shape == 0) { col = across < 0.5 ? white : C_HOSTILE; alpha = across < 0.5 ? 0.95 : 0.85; }
		else { col = mix(C_HOSTILE, white, 0.6); alpha = 0.85; }
	} else {
		// Warning: outline first; the fill is faint, firmer where the progress has reached; a thin front shows the charge.
		if (d > -rim_width) { col = C_RIM; alpha = edge_alpha; }
		else if (d > -rim_width - edge) { col = mix(C_HOT, white, final_beat); alpha = d > -rim_width - inner_line ? max(edge_alpha, 0.8) : edge_alpha; }
		else {
			col = C_HOSTILE;
			alpha = along <= reach ? 0.28 : 0.08;
			if (progress > 0.0 && progress < 1.0 && abs(along - reach) < 0.04) { col = C_HOT; alpha = 0.8; }
		}
	}
	ALBEDO = col;
	ALPHA = alpha * mix(1.0, 0.5, faded);
}
