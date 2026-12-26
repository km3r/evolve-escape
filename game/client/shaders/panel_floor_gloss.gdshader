// panel_floor.gdshader for the main menu's low camera: the same panels with a soft sheen, so the lamps, fire and shots
// near the floor leave a streak on it. Not used in play, where the floor stays the quietest layer (style guide §3).
shader_type spatial;
render_mode diffuse_toon, specular_schlick_ggx;

uniform vec3 base_color : source_color = vec3(0.2, 0.23, 0.24);
uniform vec3 seam_color : source_color = vec3(0.16, 0.18, 0.19);
uniform float panel = 2.0;
uniform float checker = 0.03;
uniform float seam_width = 0.035;
uniform float gloss = 0.5;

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
	ALBEDO = mix(base_color * (1.0 + checker * check), seam_color, seam);
	ROUGHNESS = mix(1.0, 0.32 + 0.08 * check, gloss * (1.0 - seam)); // panels differ a little, seams stay dull
	SPECULAR = 0.5 * gloss;
}
