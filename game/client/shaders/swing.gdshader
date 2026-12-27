// The air a heavy swing drags with it (WorldView.Swing.cs): a flat arc over the swing's true reach. UV.x runs along the
// swing (0 = where it starts), UV.y from the hand out to the reach. `head` = where the hammer is now; behind it the arc
// thins out in torn streaks. No line at the rim: it fades into the floor.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 tint : source_color = vec3(0.85, 0.88, 0.95);
uniform float head = 0.5;
uniform float gain = 1.0;
uniform float seed = 0.0;

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

void fragment() {
	float behind = head - UV.x;
	if (behind < 0.0) discard;
	float streak = noise(vec2(UV.y * 16.0 + seed, UV.x * 2.5 + seed)) * 0.65 + noise(vec2(UV.y * 41.0 - seed, UV.x * 4.0)) * 0.35;
	float tail = smoothstep(0.0, 0.05, behind) * exp(-behind * 2.6);
	float rim = 0.86 + 0.1 * noise(vec2(UV.x * 9.0 + seed, seed));
	float reach = smoothstep(0.02, 0.6, UV.y) * (1.0 - smoothstep(rim - 0.16, rim + 0.04, UV.y));
	float ends = smoothstep(0.0, 0.12, UV.x) * (1.0 - smoothstep(0.9, 1.0, UV.x));
	ALBEDO = mix(tint, vec3(1.0), 0.55 * smoothstep(0.5, 0.9, UV.y) * tail);
	ALPHA = clamp(tail * reach * ends * mix(0.25, 1.0, smoothstep(0.3, 0.75, streak)) * gain, 0.0, 0.85);
}
