// A soft round glow on the floor (M6 B5 r2 reactions: Frostbite's bloom, Combust's blast core seen from above).
// Friendly-style: a feathered edge, no line (style guide §4). The client scales the quad and sets colour and alpha.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec4 tint : source_color = vec4(1.0);
uniform float feather = 0.5;
// 0 = a disc; above 0 a soft ring from `inner` (of the radius) out to the edge (the heal pickup's shared radius, M6 B5 r3).
uniform float inner = 0.0;

void fragment() {
	float r = length((UV - 0.5) * 2.0);
	if (r > 1.0) discard;
	ALBEDO = tint.rgb;
	float a = 1.0 - smoothstep(1.0 - feather, 1.0, r);
	if (inner > 0.0) a *= smoothstep(inner - feather, inner, r);
	ALPHA = tint.a * a;
}
