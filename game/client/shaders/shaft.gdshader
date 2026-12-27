shader_type spatial;
// The lift shaft round the deck (docs/design/content/biomes/long-lift.md: near-black, slow, no moving stripes). One
// MultiMesh of beams and brackets slides down past the deck; each one wraps from the bottom back to its top, where it
// fades in. INSTANCE_CUSTOM.x = where it starts in the loop (0-1), .y = its top in metres. The depth fog darkens it.
render_mode diffuse_toon, specular_disabled;

uniform float scroll = 0.0; // metres climbed
uniform float loop_height = 18.0;
uniform vec3 color : source_color = vec3(0.12, 0.124, 0.128);

varying float seen;

void vertex() {
	float down = mod(scroll + INSTANCE_CUSTOM.x * loop_height, loop_height);
	mat4 m = MODEL_MATRIX;
	m[3].y += INSTANCE_CUSTOM.y - down;
	MODELVIEW_MATRIX = VIEW_MATRIX * m;
	seen = smoothstep(0.0, 2.5, down) * (1.0 - smoothstep(loop_height * 0.75, loop_height, down));
}

void fragment() {
	ALBEDO = color * seen;
	ROUGHNESS = 1.0;
}
