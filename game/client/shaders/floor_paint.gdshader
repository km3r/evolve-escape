shader_type spatial;
// Old paint on the warehouse floor (docs/art/warehouse-look.md): lane lines, bay numbers. Worn through by world-space noise,
// so no two marks fade alike. Decoration, never information: low contrast, no hazard stripes, under everything else.
render_mode unshaded, depth_draw_never, shadows_disabled, cull_disabled;

uniform vec3 tint : source_color = vec3(0.6, 0.57, 0.5);
uniform float strength = 0.22;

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
	float n = vnoise(world_pos.xz * 0.7 + 50.0) * 0.6 + vnoise(world_pos.xz * 2.6 + 9.0) * 0.4;
	ALBEDO = tint;
	ALPHA = strength * smoothstep(0.24, 0.5, n);
}
