shader_type spatial;
// Material overlay for model enemies (Issue 24): a rim in the reserved hostile accent (style guide §5), so a model
// enemy reads as hostile like the crowd shader's eyes do. Additive; the model keeps its own materials underneath.
render_mode unshaded, blend_add, cull_back, depth_draw_never;

uniform vec3 accent_color : source_color = vec3(1.0, 0.176, 0.333);
uniform float strength = 0.5;
uniform float power = 4.0;

void fragment() {
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), power);
	ALBEDO = accent_color * rim * strength;
}
