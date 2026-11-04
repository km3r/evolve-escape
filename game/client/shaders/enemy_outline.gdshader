shader_type spatial;
// Crowd outline (style guide §2, revised 2026-11-04): the next pass of the crowd material, an inverted hull that walks
// with the body. Width is in world units, so it's the same at every enemy size.
render_mode unshaded, cull_front, specular_disabled;

#include "res://shaders/enemy_motion.gdshaderinc"

uniform vec3 color : source_color = vec3(0.078, 0.071, 0.102);
uniform float width = 0.035;
uniform float stride_amount = 0.22;

void vertex() {
	vec3 n = NORMAL;
	VERTEX = enemy_stride(VERTEX, INSTANCE_CUSTOM.r, stride_amount);
	float s = max(length(MODEL_MATRIX[0].xyz), 1e-4);
	VERTEX += n * width / s;
}

void fragment() {
	ALBEDO = color;
}
