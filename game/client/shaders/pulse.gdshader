// A pulse on the floor (WorldView.AddFlash): a soft wave from the middle out to its true radius over `t` 0..1. The front is
// brightest and melts away behind it; the whole thing breaks up unevenly as it fades. No drawn ring.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec4 tint : source_color = vec4(1.0);
uniform float t = 0.0;
uniform float gain = 1.0;
uniform float seed = 0.0;
uniform float sides = 0.0; // a many-sided wave (Overload's six); 0 = round

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
	vec2 q = (UV - 0.5) * 2.0;
	float r = length(q);
	if (sides > 0.0) {
		float step_ = 6.2831853 / sides, a = mod(atan(q.y, q.x), step_) - step_ * 0.5;
		r *= cos(a) / cos(step_ * 0.5);
	}
	if (r > 1.0) discard;
	float n = noise(q * 3.5 + seed) * 0.65 + noise(q * 8.0 - seed) * 0.35;
	float front = mix(0.25, 0.97, 1.0 - (1.0 - t) * (1.0 - t)), behind = front - r + (n - 0.5) * 0.12;
	float wave = smoothstep(-0.04, 0.05, behind) * (1.0 - smoothstep(0.02, 0.38, behind));
	float haze = smoothstep(0.0, 0.1, behind) * 0.16;
	float gone = 1.0 - smoothstep(n * 0.5, n * 0.5 + 0.5, t);
	ALBEDO = mix(tint.rgb, vec3(1.0), wave * 0.25 * (1.0 - t));
	ALPHA = tint.a * gain * max(wave, haze) * gone * (1.0 - smoothstep(0.93, 1.0, r));
}
