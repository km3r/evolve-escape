shader_type spatial;
// Material overlay for model enemies (Issue 24): a rim in the reserved hostile accent (style guide §5), so a model
// enemy reads as hostile like the crowd shader's eyes do. The model keeps its own materials underneath.
// M6 B5: the element status look (status_look.gdshaderinc) draws under the rim, so the hostile edge always stays on top.
render_mode unshaded, blend_mix, cull_back, depth_draw_never;

#include "res://shaders/status_look.gdshaderinc"

uniform vec3 accent_color : source_color = vec3(1.0, 0.176, 0.333);
uniform float strength = 0.6;
uniform float power = 4.0;

varying vec3 world_pos;

void vertex() {
	VERTEX = status_vertex(VERTEX, NORMAL);
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float rim = pow(1.0 - facing, power);
	float up = (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).y;
	vec4 st = status_layer(world_pos.y - NODE_POSITION_WORLD.y, up, world_pos, facing);
	vec4 o = status_over(vec4(accent_color, rim * strength), st);
	ALBEDO = o.rgb;
	ALPHA = o.a;
}
