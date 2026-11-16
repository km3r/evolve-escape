shader_type spatial;
// Arena floor from a kit's floor data (M6 B4; style guide §3 layer 6: large-scale panel pattern only, no
// high-frequency texture): square panels in world space with thin seams, every other panel a little lighter.
render_mode diffuse_toon, specular_disabled;

uniform vec3 base_color : source_color = vec3(0.2, 0.23, 0.24);
uniform vec3 seam_color : source_color = vec3(0.16, 0.18, 0.19);
uniform float panel = 2.0;
uniform float checker = 0.03;
uniform float seam_width = 0.035;

varying vec3 world_pos;

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 p = world_pos.xz / panel;
	vec2 f = fract(p);
	vec2 cell = floor(p);
	float w = seam_width / panel;
	float seam = 1.0 - step(w, f.x) * step(w, f.y);
	float check = mod(cell.x + cell.y, 2.0);
	vec3 col = base_color * (1.0 + checker * check);
	ALBEDO = mix(col, seam_color, seam);
	ROUGHNESS = 1.0;
}
