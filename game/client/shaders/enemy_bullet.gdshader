// Enemy bullets (M6 B5; style guide §6–7): camera-facing quads (the client turns each one to the camera and stretches it
// along its flight for a pill), a white-hot centre, a hostile red body and a dark rim of `rim_pixels` screen pixels.
// Unshaded and fog-free, so fog and power cuts never dim them. Only enemies use these shapes.
// Per instance: INSTANCE_CUSTOM.r = length / width (1 = orb, more = pill), .g = 1 for the heavy large orb.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 hostile : source_color = vec3(1.0, 0.176, 0.333);
uniform vec3 rim_color : source_color = vec3(0.10, 0.04, 0.063);
uniform float core = 0.45;
uniform float rim_pixels = 2.0;
// The rim never takes more than this share of the radius (B5 lock: at max zoom a 3.5 px rim ate the red body).
uniform float rim_cap = 0.25;

varying float v_aspect;
varying float v_large;

void vertex() {
	v_aspect = max(1.0, INSTANCE_CUSTOM.r);
	v_large = INSTANCE_CUSTOM.g;
}

void fragment() {
	// Capsule distance in units of the half-width: x along the flight (the quad's local X), y across.
	vec2 p = (UV - 0.5) * 2.0;
	p.x *= v_aspect;
	float half_len = v_aspect - 1.0;
	vec2 q = vec2(max(abs(p.x) - half_len, 0.0), p.y);
	float d = length(q); // 0 at the spine, 1 at the edge
	float px = max(fwidth(d), 1e-4);
	float rim = min(rim_pixels * px, rim_cap);
	if (d > 1.0) discard;
	vec3 col = hostile;
	// White-hot centre with a soft step into the red body.
	col = mix(vec3(1.0), col, smoothstep(core - px, core + px * 1.5, d));
	// The heavy orb: a thin hot ring inside the body.
	if (v_large > 0.5) col = mix(col, vec3(1.0, 0.75, 0.8), (1.0 - smoothstep(0.0, px * 1.5, abs(d - 0.72))) * 0.8);
	col = mix(col, rim_color, smoothstep(1.0 - rim - px, 1.0 - rim, d));
	ALBEDO = col;
	ALPHA = 1.0 - smoothstep(1.0 - px, 1.0, d);
}
