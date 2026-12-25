shader_type spatial;
// The cartoon outline (outline.gdshader) for the main menu's close camera, where things fade out just before they fill the
// lens: the line thins away first ("lens" 0-1, set per mesh), so no dark hull shows through a body that is going clear.
render_mode unshaded, cull_front, specular_disabled;

uniform vec3 color : source_color = vec3(0.078, 0.071, 0.102); // #14121A (style guide §2)
uniform float width = 0.013;
uniform float depth_push = 0.12;
instance uniform float lens = 1.0;

void vertex() {
	float s = max(length(MODEL_MATRIX[0].xyz), 1e-4);
	VERTEX += NORMAL * width * lens / s;
	vec4 view = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	view.z -= depth_push;
	POSITION = lens > 0.01 ? PROJECTION_MATRIX * view : vec4(2.0, 2.0, 2.0, 1.0); // gone: off the screen
}

void fragment() {
	ALBEDO = color;
}
