shader_type spatial;
// Material overlay for model enemies (Issue 24): a rim in the reserved hostile accent (style guide §5), so a model
// enemy reads as hostile like the crowd shader's eyes do. The model keeps its own materials underneath.
// M6 B5: the element status look (status_look.gdshaderinc) draws under the rim, so the hostile edge always stays on top.
render_mode unshaded, blend_mix, cull_back, depth_draw_never;

#include "res://shaders/status_look.gdshaderinc"

uniform vec3 accent_color : source_color = vec3(1.0, 0.176, 0.333);
// F12: the smooth body normal makes a wide band where the facets made specks; a tighter, lighter rim keeps the old weight.
uniform float strength = 0.5;
uniform float power = 6.0;

varying vec3 world_pos;

void vertex() {
	VERTEX = status_vertex(VERTEX, NORMAL);
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	// F12: the smooth body-shape normal, not the facet's (status_look.gdshaderinc).
	vec3 local = world_pos - NODE_POSITION_WORLD;
	vec3 own = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	vec3 sn = shape_normal(local, own);
	float facing = clamp(dot(normalize((VIEW_MATRIX * vec4(sn, 0.0)).xyz), VIEW), 0.0, 1.0);
	float rim = pow(1.0 - facing, power);
	// Inner and concave faces (a grille floor, an armpit) sit inside the smooth shape facing away from it: no rim there.
	rim *= smoothstep(0.15, 0.55, dot(own, sn));
	vec4 st = status_layer(local.y, sn.y, local, facing);
	vec4 o = status_over(vec4(accent_color, rim * strength), st);
	ALBEDO = o.rgb;
	ALPHA = o.a;
}
