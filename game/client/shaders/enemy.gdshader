// Crowd enemies: one MultiMesh instance each, animated in the vertex shader (art style guide §14–15).
// Per-instance data (greybox layout; the final layout belongs to tech-architect):
//   INSTANCE_CUSTOM.r  animation time 0..1, driven by the CPU so freeze and haste can stop or speed it later
//   INSTANCE_CUSTOM.g  integer bitfield: clip, elite trait (0-6), shielded, marked, variant (unused in M0)
//   INSTANCE_CUSTOM.b  hit flash 0..1
//   INSTANCE_CUSTOM.a  dissolve / wind-up glow (unused in M0)
//   COLOR.rgb          status tint: the element colors of the enemy's statuses, mixed by stacks
//   COLOR.a            status strength 0..1
shader_type spatial;
render_mode cull_back, diffuse_toon, specular_disabled;

// Enemy body: L* 35-55, low saturation (style guide §3, layer 3).
uniform vec3 base_color : source_color = vec3(0.40, 0.38, 0.42);
// The reserved hostile accent (style guide §5): emissive "eyes".
uniform vec3 accent_color : source_color = vec3(1.0, 0.176, 0.333);
uniform float stride_amount = 0.22;
// Elite trait overlay colors by bitfield value (0 = none).
uniform vec3 elite_colors[8];

varying float v_flash;
varying flat int v_elite;
varying vec4 v_status;
varying vec3 v_local;

void vertex() {
	v_local = VERTEX;
	float phase = INSTANCE_CUSTOM.r * 6.2831853;
	float s = sin(phase);

	// Capsule spans y = -0.5..0.5; the lower part swings like legs, opposite on each side.
	float leg = clamp((-0.05 - VERTEX.y) / 0.45, 0.0, 1.0);
	float side = VERTEX.x >= 0.0 ? 1.0 : -1.0;
	VERTEX.z += s * side * stride_amount * leg;
	VERTEX.y += abs(s) * 0.06;
	VERTEX.x += s * 0.1 * (1.0 - leg) * (VERTEX.y + 0.5);

	v_flash = INSTANCE_CUSTOM.b;
	v_elite = int(INSTANCE_CUSTOM.g + 0.5) & 7;
	v_status = COLOR;
}

void fragment() {
	vec3 col = base_color;

	// Status: a glow climbing from the feet, flickering (Thermal's look, style guide §5; greybox for every element).
	float strength = clamp(v_status.a, 0.0, 1.0);
	float climb = smoothstep(0.55, -0.5, v_local.y - strength * 0.6);
	float flicker = 0.75 + 0.25 * sin(TIME * 17.0 + v_local.y * 11.0 + v_local.x * 5.0);
	float s = strength * climb * flicker;
	col = mix(col, v_status.rgb, s * 0.8);
	vec3 emission = v_status.rgb * s * 0.7;

	// Hostile accent: two eye spots high on the front (+Z is forward).
	float eyes = step(0.18, v_local.y) * step(0.24, v_local.z) * step(0.06, abs(v_local.x)) * step(abs(v_local.x), 0.2);
	emission += accent_color * eyes * 1.5;
	col = mix(col, accent_color, eyes);

	// Elite trait overlay (greybox): bands of the trait color over the body, pulsing slowly.
	if (v_elite > 0) {
		vec3 ec = elite_colors[v_elite];
		float band = step(0.5, fract(v_local.y * 4.0 + TIME * 0.6));
		col = mix(col, ec, 0.45 * band);
		emission += ec * (0.25 + 0.15 * sin(TIME * 6.0));
	}

	// Hit flash: white for ~2 frames.
	col = mix(col, vec3(1.0), v_flash);
	emission += vec3(v_flash * 0.6);

	ALBEDO = col;
	EMISSION = emission;
}
