shader_type spatial;
// Material overlay for elite model enemies (M6 B3, style guide §8: "a trait shown by a shader overlay only"). It
// replaces the plain hostile rim (hostile_rim.gdshader) on elites (the notched hostile ground ring stays) and adds the trait's look. The
// style comes from presentation data (presentation/elites/<trait>.json "overlay"), the colour from the trait's data,
// so a new trait reuses a style without code.
//   style 1 "plates":  dark plated bands with a bright plate edge + a metallic rim in the trait colour (armored)
//   style 2 "streaks": speed streaks flowing back over the body + a rim in the trait colour (hasted)
//   style 3 "pulse":   a hot core glow pulsing in the trait colour, faster as the enemy nears death (explosive)
render_mode unshaded, blend_mix, cull_back, depth_draw_never;

// M6 B5: the element status look draws under the trait overlay.
#include "res://shaders/status_look.gdshaderinc"

uniform vec3 accent_color : source_color = vec3(1.0, 0.176, 0.333);
uniform vec3 trait_color : source_color = vec3(1.0);
uniform int style = 0;
// 0 at full health, 1 near death (the client sets it per enemy).
instance uniform float urgency = 0.0;

varying vec3 world_pos;
varying vec3 local_pos;

void vertex() {
	VERTEX = status_vertex(VERTEX, NORMAL);
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	local_pos = VERTEX;
}

void fragment() {
	// F12: the smooth body-shape normal, not the facet's (status_look.gdshaderinc).
	vec3 local = world_pos - NODE_POSITION_WORLD;
	vec3 own = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	vec3 sn = shape_normal(local, own);
	float facing = clamp(dot(normalize((VIEW_MATRIX * vec4(sn, 0.0)).xyz), VIEW), 0.0, 1.0);
	float rim = pow(1.0 - facing, 6.0); // F12: as hostile_rim (smooth normal: tighter, lighter)
	// Inner and concave faces (a grille floor, an armpit) sit inside the smooth shape facing away from it: no rim there.
	rim *= smoothstep(0.15, 0.55, dot(own, sn));
	vec3 col = accent_color;
	float a = rim * 0.5;
	if (style == 1) {
		float f = fract(world_pos.y / 0.3);
		float band = step(0.45, f);
		float lip = step(0.45, f) * step(f, 0.53); // a bright plate edge along the top of each band
		float edge = pow(1.0 - facing, 1.6);
		col = mix(vec3(0.1, 0.11, 0.14), trait_color * 1.4, max(lip, edge * (1.0 - band)));
		a = max(max(edge * 0.95, band * 0.75), lip);
	} else if (style == 2) {
		float line = step(0.72, fract(world_pos.y / 0.11));
		float dash = step(0.55, fract(local_pos.z * 5.0 + TIME * 3.5));
		float streak = line * dash;
		float edge = pow(1.0 - facing, 2.5);
		col = mix(accent_color, trait_color, max(streak, step(a, edge * 0.7)));
		a = max(max(a, edge * 0.7), streak * 0.85);
	} else if (style == 3) {
		float hz = 1.2 + 4.0 * clamp(urgency, 0.0, 1.0);
		float p = 0.5 + 0.5 * sin(TIME * hz * 6.2831853);
		float core = pow(facing, 2.0);
		col = mix(accent_color, mix(trait_color, vec3(1.0, 0.95, 0.85), p * 0.5), core);
		a = max(a, core * (0.2 + 0.5 * p));
	}
	vec4 o = status_over(vec4(col, clamp(a, 0.0, 1.0)), status_layer(local.y, sn.y, local, facing));
	ALBEDO = o.rgb;
	ALPHA = o.a;
}
