// Player projectile cores (M6 B5; style guide §5–6): the element's shape (the mesh) in the element's colour (COLOR.rgb,
// COLOR.a = the "Player VFX opacity"), with the element's motion. Alpha blend, no dark rim (only enemy bullets have one).
// The mesh's front is +Z, along the shot's flight (the instance basis is set from the velocity).
//   motion 0 none (neutral orb)
//   motion 1 flicker (thermal): length and brightness noise ~12 Hz, the tail hotter
//   motion 2 sparkle (cryo): still; a short white glint now and then
//   motion 3 jitter (shock): a small sideways jump 8 times a second and an 8 Hz strobe (steady with flash reduction)
//   motion 4 drip (toxic): a slow wobble
shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, shadows_disabled, fog_disabled;

uniform int motion = 0;
uniform bool reduce_flash = false;

varying float v_glint;
varying float v_bright;
varying float v_tail;

float hash(float n) { return fract(sin(n) * 43758.5453); }

void vertex() {
	float id = float(INSTANCE_ID);
	v_glint = 0.0;
	v_bright = 1.0;
	v_tail = clamp(-VERTEX.z / 0.2, 0.0, 1.0);
	if (motion == 1) {
		float n = hash(floor(TIME * 12.0) + id * 7.31);
		VERTEX.z *= 0.88 + 0.28 * n;
		VERTEX.xy *= 1.0 - 0.08 * n;
		v_bright = 0.85 + 0.3 * n;
	} else if (motion == 2) {
		float k = fract(TIME * 0.9 + hash(id) );
		v_glint = smoothstep(0.0, 0.05, k) * (1.0 - smoothstep(0.05, 0.16, k));
	} else if (motion == 3) {
		float step8 = floor(TIME * 8.0);
		VERTEX.x += (hash(step8 + id * 3.1) - 0.5) * 0.07;
		VERTEX.y += (hash(step8 * 1.7 + id) - 0.5) * 0.04;
		v_bright = reduce_flash ? 1.0 : 0.8 + 0.35 * step(0.5, fract(TIME * 8.0 + hash(id)));
	} else if (motion == 4) {
		float w = sin(TIME * 2.0 * 6.2831853 * 0.5 + id);
		VERTEX *= 1.0 + 0.09 * w;
		VERTEX.y -= 0.02 * (w * 0.5 + 0.5);
	}
}

void fragment() {
	float facing = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	vec3 col = COLOR.rgb * v_bright;
	// A hot centre: the faces turned toward the camera lift toward white (still the element's hue at the edges).
	col = mix(col, vec3(1.0), 0.3 * pow(facing, 3.0));
	if (motion == 1) col = mix(col, vec3(1.0, 0.92, 0.55), 0.35 * v_tail); // the flame's tail burns yellow
	col = mix(col, vec3(1.0), v_glint * 0.85);
	ALBEDO = clamp(col, 0.0, 1.0);
	ALPHA = COLOR.a;
}
