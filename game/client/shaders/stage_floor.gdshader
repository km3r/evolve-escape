shader_type spatial;
// The warehouse floors of Biome 3 (docs/art/warehouse-look.md): bare concrete slabs or riveted deck plates, with old lamps
// and a broken skylight lighting parts of it. Ground layer (style guide §3, layer 6): big shapes only, low contrast,
// nothing moves, nothing outlined. The light is painted here, not cast: no real lamp is lit.
render_mode diffuse_toon, specular_disabled;

uniform vec3 base_color : source_color = vec3(0.2, 0.2, 0.2);
uniform vec3 seam_color : source_color = vec3(0.14, 0.14, 0.14);
uniform vec3 stain_color : source_color = vec3(0.2, 0.15, 0.12); // damp concrete, or rust on plates
uniform float panel = 4.0;
uniform bool plates = false; // riveted steel plates instead of concrete slabs
uniform float wear = 0.5;    // cracks and stains, 0-1
uniform vec2 half_size = vec2(18.0, 12.0);
uniform float edge_shade = 0.25; // how much darker the floor gets toward its edges

uniform int grate_count = 0;
uniform vec4 grates[6]; // walkways: centre x, z, width, depth
uniform float power = 1.0;    // the lamps: a stopped lift is a dark lift
uniform float passing = 0.0;  // a shaft lamp going by: a breath of light along the sides

uniform int pool_count = 0;
uniform vec4 pools[8]; // x, z, radius, strength
uniform vec3 pool_color : source_color = vec3(0.9, 0.8, 0.62);
uniform vec4 skylight = vec4(0.0); // centre x, z, width, depth (0 = none)
uniform float skylight_strength = 0.0;
uniform vec3 skylight_color : source_color = vec3(0.75, 0.84, 0.92);

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float hash21(vec2 p) {
	p = fract(p * vec2(0.1031, 0.1030));
	p += dot(p, p.yx + 33.33);
	return fract((p.x + p.y) * p.x * 97.31);
}

float vnoise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x), mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
	vec2 w = world_pos.xz;
	float px = max(length(fwidth(w)), 0.001); // one pixel in metres: lines stay smooth at every zoom
	vec2 size = vec2(panel);
	vec2 p = w / size + 100.0;
	vec2 cell = floor(p), f = (fract(p) - 0.5) * size; // metres from the panel's centre
	vec2 to_seam = size * 0.5 - abs(f);
	float d = min(to_seam.x, to_seam.y);

	float tone = 1.0 + (hash21(cell) - 0.5) * 0.16 + (vnoise(w * 0.35 + 40.0) - 0.5) * 0.16;
	vec3 col = base_color * tone;
	float patch_ = smoothstep(0.56, 0.86, vnoise(w * 0.22 + 7.0) * 0.7 + vnoise(w * 0.9 + 3.0) * 0.3);
	col = mix(col, stain_color, patch_ * wear * 0.55);
	if (plates) {
		// Every other plate is turned a quarter: a low raised rib across it. Rust creeps in from the seams, bolts sit at the corners.
		vec2 r = mod(cell.x + cell.y, 2.0) < 0.5 ? f : f.yx;
		float rib = 1.0 - smoothstep(0.05, 0.05 + px, abs(abs(r.x) - size.x * 0.25));
		col *= 1.0 + 0.07 * rib;
		float creep = (1.0 - smoothstep(0.0, 0.5, d)) * smoothstep(0.4, 0.8, vnoise(w * 0.8 + 21.0));
		col = mix(col, stain_color, creep * wear * 0.8);
		float b = 1.0 - smoothstep(0.07, 0.07 + px, length(to_seam - vec2(0.28)));
		col = mix(col, seam_color, b * 0.7);
	} else {
		// On a few slabs one crack runs across, bent a little and fading out before it reaches the far side.
		float a = hash21(cell + 9.0) * 6.283;
		vec2 along = vec2(cos(a), sin(a));
		float s = dot(f, along), off = dot(f, vec2(-along.y, along.x));
		off += (vnoise(vec2(s * 1.1, a * 9.0)) - 0.5) * 1.3 + (vnoise(vec2(s * 4.5, a * 5.0)) - 0.5) * 0.3;
		float crack = (1.0 - smoothstep(0.018, 0.018 + px, abs(off))) * smoothstep(-2.4, -1.2, s) * (1.0 - smoothstep(0.6, 1.8, s)) * step(0.68, hash21(cell + 31.0));
		col = mix(col, seam_color, crack * wear);
	}
	float seam = 1.0 - smoothstep(0.03, 0.03 + px, d);
	col = mix(col, seam_color, seam * 0.9);

	for (int i = 0; i < grate_count; i++) {
		vec2 g = w - grates[i].xy, half_g = grates[i].zw * 0.5;
		vec2 in_g = half_g - abs(g);
		float inside = min(in_g.x, in_g.y);
		if (inside <= 0.0) continue;
		// Bars across the short way, a stiffener every metre, a pale steel angle round it: big enough to stay calm at full zoom.
		bool wide = half_g.x >= half_g.y;
		float along = wide ? g.x : g.y;
		float bar = smoothstep(0.1, 0.1 + px, abs(fract(along / 0.4) - 0.5) * 0.4);
		float brace = 1.0 - smoothstep(0.05, 0.05 + px, abs(fract(along / 2.0) - 0.5) * 2.0);
		vec3 mesh = mix(base_color * 0.55, base_color * 0.92, bar);
		mesh = mix(mesh, base_color * 1.15, brace);
		mesh = mix(mesh, stain_color, patch_ * wear * 0.4);
		float rim = 1.0 - smoothstep(0.14, 0.14 + px, inside);
		col = mix(mesh, base_color * 1.55, rim);
	}

	// Darker toward the walls, so the middle, where the fight is, stays the clearest.
	vec2 e = abs(w) / half_size;
	float shade = 1.0 - edge_shade * smoothstep(0.55, 1.05, max(e.x, e.y));
	vec3 light = vec3(shade);
	for (int i = 0; i < pool_count; i++) {
		float r = length(w - pools[i].xy) / pools[i].z;
		float k = 1.0 - smoothstep(0.0, 1.0, r);
		light += pool_color * k * k * pools[i].w * power;
	}
	light += pool_color * passing * smoothstep(0.62, 1.0, e.x) * 0.22;
	if (skylight.z > 0.0) {
		// Daylight through the roof window: slanted panes, some of them gone (brighter) or boarded up (dark).
		vec2 q = w - skylight.xy;
		q.x += q.y * 0.35;
		vec2 g = q / skylight.zw + 0.5;
		const vec2 COUNT = vec2(5.0, 3.0);
		vec2 pane = floor(g * COUNT), h = (0.5 - abs(fract(g * COUNT) - 0.5)) * skylight.zw / COUNT;
		float in_window = step(0.0, g.x) * step(g.x, 1.0) * step(0.0, g.y) * step(g.y, 1.0);
		float glass = smoothstep(0.08, 0.34, min(h.x, h.y)); // the bars' shadows are soft: the roof is far up
		float kind = hash21(pane + 3.0);
		light += skylight_color * in_window * glass * skylight_strength * (kind < 0.2 ? 0.12 : kind > 0.7 ? 1.0 : 0.7);
	}
	ALBEDO = col * light;
	ROUGHNESS = 1.0;
}
