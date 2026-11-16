// Thermal shock (M6 B5 r2; style guide §9: "crack decal + falling plates"): cracks snap out from the centre in the first
// 30% of the life, glow hot (colour a) with cold rims (colour b), then cool to a dark scar and fade.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 hot : source_color = vec3(1.0, 0.48, 0.1);
uniform vec3 cold : source_color = vec3(0.62, 0.91, 1.0);
uniform float t = 0.0;
uniform float seed = 0.0;
uniform float gain = 1.0;

float h(float n) { return fract(sin(n * 12.9898 + seed * 78.233) * 43758.5453); }

void fragment() {
	vec2 p = (UV - 0.5) * 2.0;
	float r = length(p);
	if (r > 1.0) discard;
	float a = atan(p.y, p.x);
	float reach = smoothstep(0.0, 0.3, t);
	float crack = 0.0, rim = 0.0;
	for (int i = 0; i < 7; i++) {
		float fi = float(i);
		// Jagged: the crack turns at fixed steps along its length (a stepped offset, not a wave).
		float stepk = floor(r * 7.0);
		float ai = fi * 6.2831853 / 7.0 + (h(fi) - 0.5) * 0.7 + (h(fi * 13.0 + stepk) - 0.5) * 0.5 / max(r, 0.15) * 0.25;
		float d = abs(mod(a - ai + 3.14159265, 6.2831853) - 3.14159265) * r;
		float len = 0.55 + 0.45 * h(fi + 9.0);
		float on = step(r, len * reach);
		crack = max(crack, on * (1.0 - smoothstep(0.02, 0.045, d)));
		rim = max(rim, on * (1.0 - smoothstep(0.045, 0.09, d)));
	}
	float glow = 1.0 - smoothstep(0.3, 0.75, t);
	vec3 col = mix(vec3(0.12, 0.1, 0.1), mix(cold, hot, crack), glow);
	col = mix(col, vec3(1.0), crack * glow * (1.0 - r) * 0.6);
	float fade = 1.0 - smoothstep(0.6, 1.0, t);
	ALBEDO = col;
	ALPHA = max(crack, rim * 0.8) * fade * gain;
}
