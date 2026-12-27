// Soft camera-facing puffs for weapon streams and swings (WorldView.Streams.cs): one quad each in a MultiMesh.
// INSTANCE_CUSTOM: x = age 0..1, y = seed 0..1, z = kind (0 flame, 1 droplet, 2 dust, 3 mist). COLOR = tint, a = strength.
//   flame: a ragged blob that starts near white, burns through yellow and the weapon's own colour, and ends as thin smoke
//   droplet: a round wet drop with a lit top; dust and mist: a torn soft cloud that thins as it grows
// No outline and no hard edge anywhere: these are gases and liquids (playtest 2026-12-26).
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

varying flat vec4 v_puff;

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
float cloud(vec2 p) { return noise(p) * 0.6 + noise(p * 2.3 + 7.1) * 0.4; }

void vertex() {
	v_puff = INSTANCE_CUSTOM;
	float s = length(MODEL_MATRIX[0].xyz);
	MODELVIEW_MATRIX = VIEW_MATRIX * mat4(INV_VIEW_MATRIX[0] * s, INV_VIEW_MATRIX[1] * s, INV_VIEW_MATRIX[2] * s, MODEL_MATRIX[3]);
}

void fragment() {
	float age = v_puff.x, seed = v_puff.y;
	int kind = int(v_puff.z + 0.5);
	vec2 q = UV * 2.0 - 1.0;
	float r = length(q);
	if (r > 1.0) discard;
	if (kind == 1) {
		float body = 1.0 - smoothstep(0.62, 0.92, r);
		float lit = 1.0 - smoothstep(0.1, 0.5, length(q - vec2(-0.2, -0.3)));
		ALBEDO = mix(COLOR.rgb * (0.75 + 0.25 * (1.0 - r)), vec3(1.0), lit * 0.55);
		ALPHA = body * COLOR.a * (1.0 - smoothstep(0.8, 1.0, age));
	} else {
		float a = seed * 6.2831853 + age * (seed - 0.5) * 3.0; // each puff turns slowly its own way
		vec2 t = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * q;
		float n = cloud(t * 1.7 + seed * 37.0 + age * 0.8);
		float body = 1.0 - smoothstep(0.25, 0.95, r + (0.5 - n) * 0.8);
		body *= 1.0 - smoothstep(0.8, 1.0, r);
		if (kind == 0) {
			float heat = body * (1.25 - 1.1 * age) + (n - 0.5) * 0.35;
			vec3 ember = COLOR.rgb * vec3(0.62, 0.36, 0.3);
			vec3 col = mix(ember, COLOR.rgb, smoothstep(0.1, 0.42, heat));
			col = mix(col, mix(COLOR.rgb, vec3(1.0, 0.78, 0.25), 0.7), smoothstep(0.45, 0.85, heat));
			col = mix(col, vec3(1.0, 0.95, 0.72), smoothstep(0.95, 1.2, heat));
			float smoke = smoothstep(0.72, 1.0, age);
			ALBEDO = mix(col, vec3(0.16, 0.15, 0.16), smoke * 0.7);
			ALPHA = body * COLOR.a * smoothstep(0.0, 0.08, age) * (1.0 - smoothstep(0.55, 1.0, age));
		} else {
			ALBEDO = COLOR.rgb * (0.8 + 0.35 * n);
			ALPHA = body * COLOR.a * smoothstep(0.0, 0.12, age) * (1.0 - age) * (1.0 - age * 0.4);
		}
	}
}
