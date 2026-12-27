shader_type spatial;
// The far wall of the lift shaft: rough concrete in lifts of 3 m, stained under each joint, with two steel guide rails.
// It slides down as the lift climbs. The landing's opening is cut out of it.
render_mode diffuse_toon, specular_disabled;

uniform float scroll = 0.0;
uniform vec3 base_color : source_color = vec3(0.2, 0.2, 0.195);
uniform vec3 joint_color : source_color = vec3(0.11, 0.11, 0.11);
uniform vec3 opening = vec3(0.0, 100.0, 100.0); // half width, bottom, top (world metres)

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

float hash21(vec2 p) {
	p = fract(p * vec2(0.1031, 0.1030));
	p += dot(p, p.yx + 33.33);
	return fract((p.x + p.y) * p.x * 97.31);
}

float vnoise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash21(i), hash21(i + vec2(1.0, 0.0)), f.x), mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
	if (abs(world_pos.x) < opening.x && world_pos.y > opening.y && world_pos.y < opening.z) discard;
	float y = world_pos.y + scroll, x = world_pos.x;
	float px = max(fwidth(y), 0.001);
	vec2 cell = vec2(floor(x / 6.0), floor(y / 3.0));
	float up = fract(y / 3.0) * 3.0, across = fract(x / 6.0) * 6.0;
	vec3 col = base_color * (0.92 + 0.16 * hash21(cell + 50.0));
	float drip = smoothstep(0.45, 0.8, vnoise(vec2(x * 1.6, cell.y * 7.0))) * smoothstep(0.4, 3.0, up);
	col = mix(col, joint_color, drip * 0.5); // damp runs down from the joint above
	col = mix(col, joint_color, 1.0 - smoothstep(0.09, 0.09 + px, up));
	col = mix(col, joint_color, (1.0 - smoothstep(0.05, 0.05 + px, across)) * 0.8);
	ALBEDO = col;
	ROUGHNESS = 1.0;
}
