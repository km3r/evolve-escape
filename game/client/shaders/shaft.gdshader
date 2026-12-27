shader_type spatial;
// What is fixed to the shaft's walls round the deck (docs/design/content/biomes/long-lift.md: dark, slow): ledges and lamps
// in one MultiMesh, sliding down past the lift. Each wraps from the bottom back to its top, where it fades in.
// INSTANCE_CUSTOM.x = where it starts in the loop (0-1), .y = its top in metres, .z = 1 for a lamp.
render_mode diffuse_toon, specular_disabled;

uniform float scroll = 0.0; // metres climbed
uniform float loop_height = 18.0;
uniform vec3 color : source_color = vec3(0.34, 0.335, 0.32);
uniform vec3 lamp_color : source_color = vec3(0.91, 0.83, 0.66);

varying float seen;
varying float lamp;

void vertex() {
	float down = mod(scroll + INSTANCE_CUSTOM.x * loop_height, loop_height);
	mat4 m = MODEL_MATRIX;
	m[3].y += INSTANCE_CUSTOM.y - down;
	MODELVIEW_MATRIX = VIEW_MATRIX * m;
	seen = smoothstep(0.0, 1.2, down) * (1.0 - smoothstep(loop_height * 0.7, loop_height, down));
	lamp = INSTANCE_CUSTOM.z;
}

void fragment() {
	ALBEDO = mix(color, vec3(0.0), lamp) * seen;
	EMISSION = lamp_color * lamp * seen * 0.8;
	ROUGHNESS = 1.0;
}
