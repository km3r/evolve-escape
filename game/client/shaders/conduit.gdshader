// Lockdown AI live-floor feed (playtest 2026-11-17 G1: "attack does not look like it coming from anything"): a floor
// conduit from the core to a live-floor band. Drawn on a unit box the client stretches from the core's rim (z = -0.5)
// to the band (z = +0.5). `progress` is the energy front: behind it the conduit is lit hostile red with hot dashes
// running toward the band, ahead of it a dark track; the front itself is white-hot. `fade` runs it out.
shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 hostile : source_color = vec3(1.0, 0.176, 0.333);
uniform vec3 hot : source_color = vec3(1.0, 0.85, 0.88);
uniform float progress = 0.0;
uniform float fade = 0.0;
uniform float length_m = 6.0;
uniform bool reduce_flash = false;

varying float v_t;
varying float v_x;

void vertex() {
	v_t = VERTEX.z + 0.5;
	v_x = VERTEX.x;
}

void fragment() {
	float lit = 1.0 - step(progress, v_t);
	float dash = step(0.5, fract(v_t * length_m * 1.2 - TIME * (reduce_flash ? 2.0 : 6.0)));
	float front = 1.0 - smoothstep(0.0, 0.6 / max(length_m, 1.0), abs(v_t - progress));
	vec3 col = mix(vec3(0.12, 0.05, 0.08), mix(hostile, hot, dash * 0.7), lit);
	col = mix(col, vec3(1.0), front * step(progress, 0.999));
	float edge = smoothstep(0.38, 0.5, abs(v_x));
	col = mix(col, vec3(0.10, 0.04, 0.063), edge);
	ALBEDO = col;
	ALPHA = mix(0.55, 0.95, max(lit, front)) * (1.0 - fade);
}
