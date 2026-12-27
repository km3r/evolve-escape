// A sweeping beam's afterimage on the floor (F1, playtest 2026-11-16; vfx-language.md §4: hostile, fog-free, under the
// attack itself): the arc it just crossed, brightest at the beam and fading behind it, with a soft swell where the beam's tip
// passed. World space around the node (the beam's origin): `beam_angle` (sim radians, x right, y up = world -z), `trail` =
// the swept angle behind the beam (signed: + when the beam turns counter-clockwise), `radius` = the beam's reach.
// `fade` (0 → 1) runs it out when the attack ends. An afterimage only: never as bright as the hit itself.
// With `sweep_turn` != 0 (playtest 2026-11-17 G3: "full sweep made out of multiple semi/quarter circles instead of one big
// one"), the beam's whole sweep is drawn, so the beams of a twin sweep make one circle between them, not separate wedges:
// behind the beam (swept since `sweep_from`) the afterimage fades over ~70 degrees to a faint fill; ahead of it (still to
// come) a faint fill with chevrons crawling the way it turns (G4); one soft rim over the whole sweep.
shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

uniform vec3 hostile : source_color = vec3(1.0, 0.176, 0.333);
uniform vec3 hot : source_color = vec3(1.0, 0.56, 0.65);
uniform float beam_angle = 0.0;
uniform float trail = 0.6;
uniform float radius = 12.0;
uniform float fade = 0.0;
uniform float sweep_from = 0.0;
uniform float sweep_turn = 0.0;

varying vec3 wp;

// Sweep direction arrows (G4): one ring of separate filled arrowheads at 60% of the radius, 3 u apart along the arc, each
// 1.4 u wide and 1 u long, pointing the way the beam turns and crawling that way. `rel` = radians turned from the start;
// distance along is measured on the ring itself (rel * ring radius), so the arrows don't shear as the angle grows.
float sweep_arrows(float rel, float r, float reach_r) {
	float rc = reach_r * 0.6, acr = r - rc, along = rel * rc;
	if (abs(acr) > 0.75) return 0.0;
	float u = (fract(along / 3.0 - TIME * 0.45) - 0.5) * 3.0; // metres from the cell's middle, along the turn
	float tip = 0.5 - abs(acr) * 1.4 - u;                     // > 0 behind the arrow's slanted front edges
	float back = u + 0.5;                                      // > 0 ahead of its flat back
	return smoothstep(0.0, 0.22, tip) * smoothstep(0.0, 0.22, back);
}

void vertex() {
	wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec2 d = vec2(wp.x - NODE_POSITION_WORLD.x, -(wp.z - NODE_POSITION_WORLD.z));
	float r = length(d);
	float da = atan(d.y, d.x) - beam_angle;
	da = mod(da + 3.14159265, 6.2831853) - 3.14159265;
	float behind = -sign(trail) * da;            // radians behind the beam
	float span = max(abs(trail), 1e-3);
	if (sweep_turn != 0.0) {
		float dir = sign(sweep_turn), total = abs(sweep_turn);
		float rel = mod((atan(d.y, d.x) - sweep_from) * dir, 6.2831853);
		if (rel > total || r > radius) discard; // no overlap: a twin sweep's halves meet without a doubled line
		float prog = mod((beam_angle - sweep_from) * dir, 6.2831853);
		if (prog > total) prog = prog - total < 6.2831853 - prog ? total : 0.0;
		float inner = smoothstep(0.6, 1.6, r);
		float rim = smoothstep(radius - 1.1, radius - 0.2, r) * (1.0 - smoothstep(radius - 0.2, radius, r)); // a soft swell at the reach, no line
		vec3 col = hostile;
		float a;
		if (rel <= prog) {
			float k = clamp(1.0 - (prog - rel) / 1.2, 0.0, 1.0); // swept: the afterimage
			a = max(pow(k, 1.6) * 0.38, 0.07) * inner; // the oldest trail = the fill still ahead: no seam where two beams meet
			col = mix(hostile, hot, k * 0.7);
		} else {
			float chev = sweep_arrows(rel, r, radius);    // still to come: arrows pointing along the turn
			a = max(0.07 * inner, 0.7 * chev);
			col = mix(hostile, hot, chev);
		}
		a = max(a, rim * 0.3) * (1.0 - smoothstep(radius - 0.25, radius, r));
		col = mix(col, hot, rim * 0.3);
		ALBEDO = col;
		ALPHA = a * (1.0 - fade);
	} else {
		if (behind < 0.0 || behind > span || r > radius) discard;
		float k = 1.0 - behind / span;
		float edge = smoothstep(radius - 0.5, radius - 0.15, r) * (1.0 - smoothstep(radius - 0.15, radius, r));
		float body = smoothstep(0.6, 2.0, r) * (1.0 - smoothstep(radius - 0.6, radius, r));
		ALBEDO = mix(hostile, hot, k * 0.7 + edge * 0.3);
		ALPHA = (pow(k, 1.6) * 0.38 * body + edge * pow(k, 0.7) * 0.75) * (1.0 - fade);
	}
}
