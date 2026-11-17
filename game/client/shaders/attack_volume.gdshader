// Attack volumes (M6 B5 r4; vfx-language.md §1 and §4 "with models"): the hit has height. Drawn on a unit box (or an
// open cylinder for the slam's shock wall) that the client scales to the true hit area, so its base always sits on it.
//   wall = false: a bar (beam, lunge, charge while it hurts): a white core over the middle half of the width with a
//                 wavy electric edge (a width change, not a brightness strobe), a hostile-red sheath with hot pulses
//                 running along it in the attack's direction, a dark rim at the sides, a little brighter at the top
//   wall = true:  the slam's shock wall: white-hot at the base, hostile red toward the top, hot bands rising; `fade` runs it out
//   ram = true:   a charge's plow (F1, playtest 2026-11-16): an open arc band at the body's hit radius (UV.x along the arc,
//                 0.5 = dead ahead; UV.y up), white-hot at the ground edge, hot streaks sliding off to the sides, fading
//                 toward the arc's ends
// F1: the bar's ends taper to a point over `tip` metres, so a turning beam is a blade, not a rotating rectangle.
// User B5 r4: "solid red too boring, need a little character while not being complex". Unshaded, no outline, fog-free.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 hostile : source_color = vec3(1.0, 0.176, 0.333);
uniform vec3 hot : source_color = vec3(1.0, 0.56, 0.65);
uniform vec3 rim_color : source_color = vec3(0.10, 0.04, 0.063);
uniform bool wall = false;
uniform bool ram = false;
uniform float tip = 0.7;
uniform float fade = 0.0;
uniform bool reduce_flash = false;
// Pulses: spacing (m) and speed (m/s) along the bar.
uniform float pulse_spacing = 1.2;
uniform float pulse_speed = 6.0;

varying float v_x;
varying float v_up;
varying float v_along;
varying float v_len;

void vertex() {
	v_x = VERTEX.x;                                   // -0.5..0.5 across (abs() in the fragment: a box has only corner vertices)
	v_up = ram ? UV.y : VERTEX.y + 0.5;               // 0 at the floor, 1 at the top
	v_len = length(MODEL_MATRIX[2].xyz);
	v_along = VERTEX.z * v_len;                       // metres along the bar from its middle, + = the attack's direction
}

float pulse(float p) { return smoothstep(0.0, 0.12, p) * (1.0 - smoothstep(0.12, 0.45, p)); }

void fragment() {
	vec3 white = reduce_flash ? hot : vec3(1.0);
	if (ram) {
		float c = abs(UV.x - 0.5) * 2.0;
		float streak = pulse(fract(c * 3.0 + v_up * 0.5 - TIME * 4.0));
		vec3 col = mix(white, hostile, smoothstep(0.0, 0.5, v_up));
		col = mix(col, hot, streak * 0.75 * smoothstep(0.12, 0.4, v_up));
		col = mix(col, rim_color, smoothstep(0.86, 0.95, v_up));
		ALBEDO = col;
		ALPHA = 0.92 * (1.0 - smoothstep(0.55, 1.0, c)) * (1.0 - 0.35 * v_up) * (1.0 - fade);
	} else if (wall) {
		float band = pulse(fract(v_up * 2.5 - TIME * 5.0));
		vec3 col = mix(white, hostile, smoothstep(0.0, 0.7, v_up));
		col = mix(col, hot, band * 0.7 * smoothstep(0.2, 0.5, v_up));
		col = mix(col, rim_color, smoothstep(0.9, 0.97, v_up));
		ALBEDO = col;
		ALPHA = 0.9 * (1.0 - fade) * (1.0 - 0.45 * v_up);
	} else {
		float across = abs(v_x) * 2.0;
		// Pointed ends: the half-width shrinks to nothing over the last `tip` metres.
		float end = smoothstep(v_len * 0.5 - tip, v_len * 0.5, abs(v_along));
		if (across > 1.0 - end) discard;
		float edge = 0.5 + 0.04 * sin(TIME * 12.0 * 6.2831853) + 0.06 * sin(v_along * 9.0 - TIME * 22.0);
		float core = 1.0 - smoothstep(edge - 0.04, edge + 0.04, across);
		float band = pulse(fract(v_along / pulse_spacing - TIME * pulse_speed / pulse_spacing));
		vec3 sheath = mix(hostile, hot, band * 0.85);
		sheath = mix(sheath, hot, 0.25 * smoothstep(0.6, 1.0, v_up));
		vec3 col = mix(sheath, white, core);
		col = mix(col, rim_color, smoothstep(0.9, 0.96, across));
		ALBEDO = col;
		ALPHA = mix(0.85, 0.95, core);
	}
}
