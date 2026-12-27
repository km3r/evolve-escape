shader_type spatial;
// The dark round an arena (docs/art/warehouse-look.md): what stands outside the walls fades away with distance instead of
// ending in a hard edge. One sheet above everything out there, with a hole where the play area is.
render_mode unshaded, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 color : source_color = vec3(0.04);
uniform vec2 half_size = vec2(18.0, 12.0);
uniform float north = 3.0;  // clear strip past each side, metres: the far wall is tall, so it gets more
uniform float side = 1.2;
uniform float south = 1.2;
uniform float reach = 7.0;  // fully dark this much further out
uniform float least = 0.25; // how dark it already is where it starts
uniform float lift = 1.732; // the sheet hangs above the floor: how far that moves it on screen, in metres of floor

varying vec2 ground;

void vertex() {
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	ground = vec2(w.x, w.z - lift);
}

void fragment() {
	float dx = abs(ground.x) - half_size.x - side;
	float dz = ground.y < 0.0 ? -ground.y - half_size.y - north : ground.y - half_size.y - south;
	float d = length(max(vec2(dx, dz), 0.0));
	ALBEDO = color;
	ALPHA = d <= 0.0 ? 0.0 : mix(least, 1.0, smoothstep(0.0, reach, d));
}
