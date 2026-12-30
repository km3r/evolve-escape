shader_type spatial;
// Cartoon outline (style guide, 2026-11-04 minimalist toon direction): an inverted hull drawn as the next pass of a
// model's own materials. Width is in world units, so it stays the same whatever the node's scale.
render_mode unshaded, cull_front, specular_disabled;

uniform vec3 color : source_color = vec3(0.078, 0.071, 0.102); // #14121A (style guide §2)
uniform float width = 0.05;
// Pushes the hull away from the camera (world units), so it shows at the silhouette but hides behind the model's own
// front surfaces where parts overlap (arms over the torso, a running leg): without it the hull pokes through as black
// scribbles inside the body (M6 B0 r4, user: "still glitchy").
uniform float depth_push = 0.12;
// The same for a UI picture (Portraits.PictureLayers), seen up close and still: the hull goes behind the whole figure, or it
// shows as dark slivers in every fold (user 2026-12-30).
uniform float picture_push = 2.0;

void vertex() {
	float s = max(length(MODEL_MATRIX[0].xyz), 1e-4);
	VERTEX += NORMAL * width / s;
	vec4 view = MODELVIEW_MATRIX * vec4(VERTEX, 1.0);
	view.z -= (CAMERA_VISIBLE_LAYERS & (1u << 19u)) == 0u ? picture_push : depth_push;
	POSITION = PROJECTION_MATRIX * view;
}

void fragment() {
	ALBEDO = color;
}
