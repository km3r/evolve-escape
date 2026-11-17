// A sweeping beam's afterimage on the floor (F1, playtest 2026-11-16; vfx-language.md §4: hostile, fog-free, under the
// attack itself): the arc it just crossed, brightest at the beam and fading behind it, with a hot rim where the beam's tip
// passed. World space around the node (the beam's origin): `beam_angle` (sim radians, x right, y up = world -z), `trail` =
// the swept angle behind the beam (signed: + when the beam turns counter-clockwise), `radius` = the beam's reach.
// `fade` (0 → 1) runs it out when the attack ends. An afterimage only: never as bright as the hit itself.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 hostile : source_color = vec3(1.0, 0.176, 0.333);
uniform vec3 hot : source_color = vec3(1.0, 0.56, 0.65);
uniform float beam_angle = 0.0;
uniform float trail = 0.6;
uniform float radius = 12.0;
uniform float fade = 0.0;

varying vec3 wp;

void vertex() {
	wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 d = vec2(wp.x - NODE_POSITION_WORLD.x, -(wp.z - NODE_POSITION_WORLD.z));
	float r = length(d);
	float da = atan(d.y, d.x) - beam_angle;
	da = mod(da + 3.14159265, 6.2831853) - 3.14159265;
	float behind = -sign(trail) * da;            // radians behind the beam
	float span = max(abs(trail), 1e-3);
	if (behind < 0.0 || behind > span || r > radius) discard;
	float k = 1.0 - behind / span;
	float edge = smoothstep(radius - 0.5, radius - 0.15, r) * (1.0 - smoothstep(radius - 0.15, radius, r));
	float body = smoothstep(0.6, 2.0, r) * (1.0 - smoothstep(radius - 0.6, radius, r));
	ALBEDO = mix(hostile, hot, k * 0.7 + edge * 0.3);
	ALPHA = (pow(k, 1.6) * 0.38 * body + edge * pow(k, 0.7) * 0.75) * (1.0 - fade);
}
