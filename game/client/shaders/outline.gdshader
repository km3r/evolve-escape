shader_type spatial;
// Cartoon outline (style guide, 2026-11-04 minimalist toon direction): an inverted hull drawn as the next pass of a
// model's own materials. Width is in world units, so it stays the same whatever the node's scale.
render_mode unshaded, cull_front, specular_disabled;

uniform vec3 color : source_color = vec3(0.078, 0.071, 0.102); // #14121A (style guide §2)
uniform float width = 0.035;

void vertex() {
	float s = max(length(MODEL_MATRIX[0].xyz), 1e-4);
	VERTEX += NORMAL * width / s;
}

void fragment() {
	ALBEDO = color;
}
