// Lockdown AI doors (lockdown-ai.md "Door rules"; user 2026-11-17: "update the wall model, not obvious what is
// happening"). Drawn on a unit box that the client scales to the door's true rectangle (0.5 u thick) and height.
//   mode 0 = field:  a closed door: a cage of laser bars between the steel posts (WorldView.Doors.cs). It blocks bodies;
//                    every shot passes, so it is see-through: upright hot bars every 0.4 u (from the steep camera, upright
//                    strokes are what read as height; strands along the wall read as floor stripes) over a faint red
//                    sheet, a hot top rail (what the 60 degree camera reads first), a white-hot base where it leaves the
//                    rail, scan bands climbing. `flash` whitens it as it slams up; `dropping` blinks it at 2.5 Hz (the
//                    spec's drop flicker) with bands running down; `fade` runs it out.
//   mode 1 = ghost:  a door about to rise: every other bar in amber, a front climbing up them; no sheet.
//   mode 2 = rail:   the floor track a door rises from: dark steel with lights along it (`light`, `light_on`), kept
//                    for the whole wave once a door has used it, so players learn where the lines are.
//   mode 3 = spill:  red light thrown on the floor both sides of a closed door (a plane `spill` u wider each side), so a
//                    door seen almost end-on from the camera (the vertical line) still reads as a lit wall. Soft, no
//                    edge and no stripes: it isn't a hazard (style guide section 4).
shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled, fog_disabled;

uniform int mode = 0;
uniform bool along_x = true;
uniform vec3 hostile : source_color = vec3(1.0, 0.176, 0.333);
uniform vec3 hot : source_color = vec3(1.0, 0.85, 0.88);
uniform vec3 amber : source_color = vec3(1.0, 0.78, 0.15);
uniform vec3 steel : source_color = vec3(0.13, 0.13, 0.15);
uniform vec3 light : source_color = vec3(1.0, 0.176, 0.333);
uniform float light_on = 0.4;
uniform float flash = 0.0;
uniform bool dropping = false;
uniform float fade = 0.0;
uniform bool reduce_flash = false;
uniform vec2 half_size = vec2(1.0, 0.25); // spill: the door's half extents (world x, z)
uniform float spill = 1.1;

varying float v_up;     // 0 at the floor, 1 at the top
varying float v_along;  // world metres along the door
varying float v_across; // -0.5..0.5 across the thickness
varying float v_top;    // 1 on the top face
varying vec2 v_rel;     // spill: world x/z from the door's centre

void vertex() {
	v_up = VERTEX.y + 0.5;
	vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_along = along_x ? world.x : world.z;
	v_across = along_x ? VERTEX.z : VERTEX.x;
	v_top = step(0.5, NORMAL.y);
	v_rel = world.xz - MODEL_MATRIX[3].xz;
}

float band(float p) { return smoothstep(0.0, 0.1, p) * (1.0 - smoothstep(0.1, 0.4, p)); }

// An upright laser bar every `pitch` metres along the wall: a hot core with a soft glow, 0..1.
float bars(float along, float pitch) {
	float d = abs(fract(along / pitch) - 0.5) * pitch; // metres from the nearest bar
	return clamp((1.0 - smoothstep(0.025, 0.045, d)) + 0.4 * (1.0 - smoothstep(0.045, 0.12, d)), 0.0, 1.0);
}

void fragment() {
	if (mode == 3) {
		vec2 q = abs(v_rel) - half_size;
		float d = length(max(q, 0.0));
		float k = 1.0 - smoothstep(0.0, spill, d);
		ALBEDO = hostile;
		ALPHA = 0.42 * k * k * (1.0 - fade);
	} else if (mode == 2) {
		// Rail: steel with a light every 0.5 m on its top; the long edges darker.
		float dot_ = 1.0 - smoothstep(0.08, 0.12, length(vec2((fract(v_along * 2.0) - 0.5) * 0.5, v_across * 0.5)));
		vec3 col = mix(steel, steel * 0.5, smoothstep(0.35, 0.5, abs(v_across)));
		col = mix(col, light, dot_ * v_top * light_on);
		ALBEDO = col;
		ALPHA = 1.0;
	} else if (mode == 1) {
		// Ghost: every other bar of the cage that is coming, amber, a front climbing up them, pulsing at 2.5 Hz.
		if (v_top > 0.5) discard;
		float pulse = reduce_flash ? 0.85 : 0.55 + 0.45 * step(0.5, fract(TIME * 2.5));
		float b = bars(v_along, 0.8);
		float climb = 1.0 - smoothstep(0.0, 0.25, v_up - fract(TIME * 1.2));
		float s = b * max(0.35, climb) * (1.0 - smoothstep(0.85, 1.0, v_up));
		if (s < 0.05) discard;
		ALBEDO = mix(amber, vec3(1.0), 0.55 * b); // paler than the amber stripes under it
		ALPHA = s * 0.9 * pulse * (1.0 - fade);
	} else {
		float dir = dropping ? 1.0 : -1.0;
		float scan = band(fract(v_up * 2.0 + dir * TIME * 0.9));
		vec3 col = hostile;
		float a = 0.16;
		col = mix(col, hot, scan * 0.5);
		a += scan * 0.16;
		// The bars, with a shimmer running up them.
		float s = bars(v_along, 0.4) * (0.8 + 0.2 * sin(v_up * 12.0 + dir * TIME * 10.0));
		col = mix(col, hot, s);
		a = max(a, s * 0.9);
		// White-hot base where it leaves the rail, hot top edge.
		float base = 1.0 - smoothstep(0.0, 0.18, v_up);
		col = mix(col, vec3(1.0), base * 0.8);
		a = max(a, base * 0.85);
		float top = smoothstep(0.88, 0.95, v_up);
		col = mix(col, hot, top);
		a = max(a, top * 0.95);
		if (v_top > 0.5) {
			// Seen from above: a red emitter strip with a hot core line and energy dashes running along it, dark rims on
			// its long edges (the hostile edge rule).
			float ac = abs(v_across);
			float dash = step(0.55, fract(v_along * 1.5 - TIME * 1.2));
			float core = 1.0 - smoothstep(0.08, 0.14, ac);
			col = mix(hostile, hot, max(core, dash * 0.55 * (1.0 - smoothstep(0.2, 0.3, ac))));
			col = mix(col, vec3(0.10, 0.04, 0.063), smoothstep(0.36, 0.42, ac));
			a = 0.95;
		}
		if (dropping) a *= reduce_flash ? 0.7 : 0.45 + 0.55 * step(0.5, fract(TIME * 2.5));
		col = mix(col, reduce_flash ? hot : vec3(1.0), flash);
		a = mix(a, 1.0, flash * 0.8);
		ALBEDO = col;
		ALPHA = a * (1.0 - fade);
	}
}
