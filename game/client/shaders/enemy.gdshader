// Crowd enemies: one MultiMesh instance each, animated in the vertex shader (art style guide §14–15).
// Per-instance data (greybox layout; the final layout belongs to tech-architect):
//   INSTANCE_CUSTOM.r  animation time 0..1, driven by the CPU so freeze and haste can stop or speed it later
//   INSTANCE_CUSTOM.g  integer bitfield: clip, elite trait (0-6), shielded, marked, variant (unused in M0)
//   INSTANCE_CUSTOM.b  hit flash 0..1
//   INSTANCE_CUSTOM.a  dissolve / wind-up glow (unused in M0)
//   COLOR              N1 Issue 24 (interactions.md §16.3 R1): four status channels, never averaged, each its own region and
//                      motion: r rise (thermal, feet up), g frost (cryo, top faces; 1.0 = frozen: the ice shell), b strobe
//                      (shock, silhouette edge at 8 Hz), a spots (toxic, darkened body with blotches). Value = stacks / max.
shader_type spatial;
render_mode cull_back, diffuse_toon, specular_disabled;

#include "res://shaders/enemy_motion.gdshaderinc"

// Enemy body: L* 35-55, low saturation (style guide §3, layer 3).
uniform vec3 base_color : source_color = vec3(0.40, 0.38, 0.42);
// The reserved hostile accent (style guide §5): emissive "eyes".
uniform vec3 accent_color : source_color = vec3(1.0, 0.176, 0.333);
uniform float stride_amount = 0.22;
// Elite trait overlay colors by bitfield value (0 = none).
uniform vec3 elite_colors[8];
// The element colour of each status channel (rise, frost, strobe, spots), from presentation/elements/*.json + the element colours.
uniform vec3 look_colors[4];

varying float v_flash;
varying flat int v_elite;
varying vec4 v_status;
varying vec3 v_local;

float e_hash(vec3 p) { return fract(sin(dot(p, vec3(12.9898, 78.233, 37.719))) * 43758.5453); }
float e_noise(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = mix(mix(e_hash(i), e_hash(i + vec3(1, 0, 0)), f.x), mix(e_hash(i + vec3(0, 1, 0)), e_hash(i + vec3(1, 1, 0)), f.x), f.y);
	float b = mix(mix(e_hash(i + vec3(0, 0, 1)), e_hash(i + vec3(1, 0, 1)), f.x), mix(e_hash(i + vec3(0, 1, 1)), e_hash(i + vec3(1, 1, 1)), f.x), f.y);
	return mix(a, b, f.z);
}

void vertex() {
	v_local = VERTEX;
	VERTEX = enemy_stride(VERTEX, INSTANCE_CUSTOM.r, stride_amount);

	v_flash = INSTANCE_CUSTOM.b;
	v_elite = int(INSTANCE_CUSTOM.g + 0.5) & 7;
	v_status = COLOR;
}

uniform bool steady_status = false; // flash reduction (ui-ux §20.7.2): no status strobe

void fragment() {
	vec3 col = base_color;

	// Statuses (§16.3 R1): four layers, bottom to top, each on its own region and motion so 2-3 at once stay apart.
	vec4 st = clamp(v_status, vec4(0.0), vec4(1.0));
	vec3 emission = vec3(0.0);
	if (st.a > 0.0) {
		// Toxic: darkened body, slow pulsing acid blotches.
		float spot = smoothstep(0.6, 0.7, e_noise(v_local * 9.0));
		float pulse = steady_status ? 0.8 : 0.55 + 0.45 * sin(TIME * 2.4 + e_noise(v_local * 1.5) * 6.0);
		col = mix(col, vec3(0.07, 0.10, 0.04), 0.35 + 0.4 * st.a);
		col = mix(col, look_colors[3], spot * pulse * (0.5 + 0.5 * st.a));
		emission += look_colors[3] * spot * pulse * 0.35 * st.a;
	}
	if (st.r > 0.0) {
		// Thermal: flame tongues climbing from the feet, taller with stacks.
		float hh = v_local.y + 0.5;
		float tongue = steady_status ? 1.0 : 0.75 + 0.25 * sin(v_local.x * 9.0 + TIME * 7.0) * sin(v_local.z * 7.0 - TIME * 5.0);
		float g = 1.0 - smoothstep((0.25 + 0.45 * st.r) * tongue * 0.6, (0.25 + 0.45 * st.r) * tongue, hh);
		col = mix(col, look_colors[0], g * 0.85);
		emission += look_colors[0] * g * 0.8;
	}
	float up = clamp(normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz).y, 0.0, 1.0);
	if (st.g >= 0.999) {
		// Frozen: the pale ice shell, full body.
		col = mix(col, vec3(0.82, 0.95, 1.0), 0.8);
		emission += vec3(0.82, 0.95, 1.0) * 0.35;
	} else if (st.g > 0.0) {
		// Cryo: frost drifts on the upward faces, a few glints.
		float patch = smoothstep(0.55, 0.65, e_noise(v_local * 10.0) + 0.2 * (st.g - 0.5));
		float frost = smoothstep(0.35, 0.8, up) * patch;
		col = mix(col, vec3(0.88, 0.97, 1.0), frost * (0.55 + 0.4 * st.g));
		emission += look_colors[1] * frost * 0.4 * st.g;
	}
	if (st.b > 0.0) {
		// Shock: an 8 Hz strobe on the silhouette edge (steady with flash reduction).
		float on = steady_status ? 0.6 : step(0.5, fract(TIME * 8.0));
		float edge = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 1.5);
		float a = (0.15 + 0.6 * on) * edge * (0.5 + 0.5 * st.b);
		col = mix(col, mix(look_colors[2], vec3(1.0), 0.3 * on), a);
		emission += look_colors[2] * a;
	}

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
