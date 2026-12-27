// Biome 2 timed floor hazards on a flat quad of 2 * half_size units (docs/design/content/biomes/overgrown-labs.md,
// "Colourblind check": stripes = hurts now, cracks = about to go, black with a rim = no floor; shape alone is enough).
//   mode 0  spore warning: the true edge as a soft patchy glow, and a swelling haze that reaches it when the cloud comes up
//   mode 1  cracks: spread from the middle over `progress`, hot at the tips, the true edge as a soft patchy glow
//   mode 2  pit: near black, a lit far wall for depth, and a pale broken rim just inside the true edge that falls off into the dark (Q-198: no hard outline)
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform int mode = 0;
uniform bool rectangle = false;
uniform vec2 half_size = vec2(2.5, 3.0);
uniform float progress = 0.0;
uniform float seed = 0.0;

const vec3 HOSTILE = vec3(1.0, 0.176, 0.333);
const vec3 HOSTILE_HOT = vec3(1.0, 0.85, 0.88);
const vec3 DARK = vec3(0.006, 0.006, 0.009);
const vec3 PALE = vec3(0.86, 0.83, 0.76);

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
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
	float grain = noise(p * 1.7 + seed + TIME * 0.25) * 0.6 + noise(p * 4.3 - TIME * 0.3) * 0.4;
	float glow = smoothstep(0.0, 0.2, -d) * (1.0 - smoothstep(0.12, 0.62, -d + (grain - 0.5) * 0.5)) * mix(0.55, 1.0, grain);
	if (mode == 0) {
		float inner = length(p) / half_size.x;
		float haze = (1.0 - smoothstep(progress - 0.2, progress + 0.02, inner + (grain - 0.5) * 0.2)) * step(0.001, progress) * (0.10 + 0.2 * inner * (0.5 + grain)) * smoothstep(0.0, 0.1, -d);
		ALBEDO = mix(HOSTILE, HOSTILE_HOT, glow * 0.8);
		ALPHA = max(haze, glow * (0.6 + 0.4 * progress));
	} else if (mode == 1) {
		float c = plates(p * 0.75 + seed);
		float reach = rectangle ? max(abs(p.x) / half_size.x, abs(p.y) / half_size.y) : length(p) / half_size.x;
		float front = progress * 1.25 - reach;
		float wide = 0.02 + 0.075 * clamp(front, 0.0, 1.0);
		float plate = clamp(front * 4.0, 0.0, 1.0) * 0.30 * progress;
		if (front > 0.0 && c < wide) { ALBEDO = DARK; ALPHA = 0.95; }
		else if (front > 0.0 && c < wide + 0.035) { ALBEDO = mix(PALE, HOSTILE_HOT, step(front, 0.18)); ALPHA = 0.9; }
		else { ALBEDO = vec3(0.0); ALPHA = plate; } // the plates sink into shadow
		float edge = glow * (0.55 + 0.45 * progress);
		ALBEDO = mix(ALBEDO, mix(HOSTILE, HOSTILE_HOT, 0.8), edge);
		ALPHA = max(ALPHA, edge);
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
