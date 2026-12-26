// The menu scene's light on its walls and floor: a glow that is brightest at one edge (the lamp) and fades away from it
// and toward both sides. One additive quad per lamp, no real light: the cheapest way to light a room.
shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;

uniform vec3 tint : source_color = vec3(1.0);
uniform float strength = 0.3;
uniform float spread = 0.35; // how much wider the glow gets away from the lamp

void fragment() {
	float down = clamp(UV.y, 0.0, 1.0); // edge samples can land just outside
	float half_width = mix(0.5 - spread * 0.5, 0.5, sqrt(down));
	float side = 1.0 - smoothstep(half_width * 0.55, half_width, abs(UV.x - 0.5));
	ALBEDO = tint;
	ALPHA = strength * side * (1.0 - down) * (1.0 - down);
}
