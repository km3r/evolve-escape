// Biome 2 timed floor hazards on a flat quad of 2 * half_size units (docs/design/content/biomes/overgrown-labs.md,
// "Colourblind check": stripes = hurts now, cracks = about to go, black with a rim = no floor; shape alone is enough).
//   mode 0  spore warning: the true edge as a flat band cut in facets, and facets lighting up outward until the cloud comes up
//   mode 1  cracks: spread from the middle over `progress`, hot at the tips, inside the same band
//   mode 2  pit: near black, a lit far wall for depth, and a pale broken rim just inside the true edge that falls off into the dark (Q-198: no hard outline)
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://shaders/facets.gdshaderinc"

uniform int mode = 0;
uniform bool rectangle = false;
uniform vec2 half_size = vec2(2.5, 3.0);
uniform float progress = 0.0;
uniform float seed = 0.0;

const vec3 HOSTILE_HOT = vec3(1.0, 0.85, 0.88);
const vec3 DARK = vec3(0.006, 0.006, 0.009);
const vec3 PALE = vec3(0.86, 0.83, 0.76);

vec2 hash2(vec2 p) { return fract(sin(vec2(dot(p, vec2(127.1, 311.7)), dot(p, vec2(269.5, 183.3)))) * 43758.5453); }

float shape_distance(vec2 p) {
	if (rectangle) {
		vec2 q = abs(p) - half_size;
		return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
	}
	return length(p) - half_size.x;
}

// Distance to the nearest cell border: straight-sided plates, so the lines between them read as cracks.
float plates(vec2 x) {
	vec2 n = floor(x), f = fract(x), mg = vec2(0.0), mr = vec2(0.0);
	float md = 8.0;
	for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) {
		vec2 g = vec2(float(i), float(j)), r = g + hash2(n + g) - f;
		float d = dot(r, r);
		if (d < md) { md = d; mr = r; mg = g; }
	}
	md = 8.0;
	for (int j = -2; j <= 2; j++) for (int i = -2; i <= 2; i++) {
		vec2 g = mg + vec2(float(i), float(j)), r = g + hash2(n + g) - f;
		if (dot(mr - r, mr - r) > 0.00001) md = min(md, dot(0.5 * (mr + r), normalize(r - mr)));
	}
	return md;
}

void fragment() {
	vec2 p = (UV - 0.5) * half_size * 2.0;
	float d = shape_distance(p);
	if (d > 0.0) discard;
	float along = rectangle ? p.x + p.y : atan(p.y, p.x) * half_size.x;
	vec2 facet = vec2(facets(p + seed, 0.62).x, facets(p + seed, 0.9).y);
	float band = 1.0 - past(-d - 0.13 - 0.24 * facet.x), rim = 1.0 - past(-d - 0.05);
	vec3 edge_col = mix(C_HOSTILE, C_RIM, rim * 0.85);
	if (mode == 0) {
		float filled = step(0.001, progress) * past(progress - length(p) / half_size.x - (facet.x - 0.5) * 0.3);
		ALBEDO = mix(C_HOSTILE, edge_col, band);
		ALPHA = max(mix(0.09, 0.19 + 0.035 * floor(facet.y * 3.0), filled), band * 0.9);
	} else if (mode == 1) {
		float c = plates(p * 0.75 + seed);
		float reach = rectangle ? max(abs(p.x) / half_size.x, abs(p.y) / half_size.y) : length(p) / half_size.x;
		float front = progress * 1.25 - reach;
		float wide = 0.02 + 0.075 * clamp(front, 0.0, 1.0);
		float plate = clamp(front * 4.0, 0.0, 1.0) * 0.30 * progress;
		if (front > 0.0 && c < wide) { ALBEDO = DARK; ALPHA = 0.95; }
		else if (front > 0.0 && c < wide + 0.035) { ALBEDO = mix(PALE, HOSTILE_HOT, step(front, 0.18)); ALPHA = 0.9; }
		else { ALBEDO = vec3(0.0); ALPHA = plate; } // the plates sink into shadow
		ALBEDO = mix(ALBEDO, edge_col, band);
		ALPHA = max(ALPHA, band * (0.7 + 0.3 * progress));
	} else {
		float jag = 0.10 + 0.16 * plates(p * 1.6 + seed) + 0.05 * step(0.5, fract(along * 0.9));
		if (d > -0.05) { ALBEDO = DARK; ALPHA = 1.0; }
		else if (d > -0.05 - jag) { ALBEDO = mix(PALE * 0.42, DARK, smoothstep(0.35, 1.0, (-d - 0.05) / jag)); ALPHA = 1.0; } // broken edge: pale, then it drops away
		else {
			// The camera looks north, so the far (north) wall of the hole catches light, fading into the dark.
			float wall = 1.0 - smoothstep(0.0, 1.5, p.y + half_size.y - jag);
			ALBEDO = DARK + vec3(0.10, 0.10, 0.125) * wall * (0.7 + 0.3 * step(0.5, fract(p.x * 0.7 + seed)));
			ALPHA = 1.0;
		}
	}
}
