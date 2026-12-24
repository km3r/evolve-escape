// Enemy telegraphs vs attacks (docs/art/vfx-language.md, C11 2026-11-13: "an outline on the floor warns; solid white-hot
// light hurts"). Always drawn on top. The quad's local +Z (UV.y up) is the telegraph's forward direction.
//   shape 0 = line: quad t_length x t_width, starting at the quad's back edge
//   shape 1 = circle, 2 = arc (half-angle `t_width`), 3 = fan (`count` rays over +-`t_width`): quad 2R x 2R around the origin
//   mode 0 = warning (dark rim, bright edge, faint fill that firms up toward impact, a progress front; the last frames
//            brighten the EDGE only), 1 = active (the hit is happening: solid white-hot core), 2 = strike (the hit just
//            landed: white flash fading to hostile; circles: a shock ring running out), 3 = fizzle (cancelled before impact: a grey edge fading out).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, depth_test_disabled, shadows_disabled, fog_disabled;

uniform int shape = 0;
uniform int mode = 0;
uniform float t_length = 5.0;
uniform float t_width = 1.0;
uniform int count = 3;
uniform float progress = 0.0;
uniform float final_beat = 0.0;
uniform float t01 = 0.0;
uniform float edge_alpha = 1.0;
uniform float rim_width = 0.07;
// Fan rays: half-width, and a fade once firing starts (M1 playtest C6: only thin turning rays stay during the volleys).
uniform float ray_half = 0.12;
uniform float faded = 0.0;
uniform bool reduce_flash = false;
// Flash reduction caps a big strike's brightness (ui-ux §20.7.2 area rule): the strike's alpha is scaled by this.
uniform float strike_gain = 1.0;
// The lighter inner line inside the dark rim (ui-ux §20.7.5 fix 2): kept for the telegraph's whole life, so the hostile
// shape reads where the red fill vanishes (protanopia).
uniform float inner_line = 0.05;
// Expanding ring (purge ring, Warden ring; lockdown-boss pass 2026-11-16): the ring's radius now (-1 = not a ring). The
// circle then shows only its outer edge (how far the ring will travel), a faint fill, and the 1 u band where the ring is:
// a hot outline while it charges at its start radius, solid white-hot while it travels.
uniform float ring_r = -1.0;
// A sweep's sector (shape 2; playtest 2026-11-17 G4 "indicators for sweep attacks should indicate direction"):
// `sweep_turn` = how far each beam turns (radians, + = toward +a; 0 = not a sweep), `sweep_from` = where the first beam
// starts (radians from forward, same sense as `a`), `sweep_beams` = beams spread evenly (2 = twin). The wind-up then fills
// from each start edge in the direction the beam will travel (not outward from the centre), chevrons crawl that way, and
// each start edge is drawn hot: you see where the beam begins and where it goes.
uniform float sweep_from = 0.0;
uniform float sweep_turn = 0.0;
uniform int sweep_beams = 1;
// The sweep's sector fading out as the beams start (r2): alpha × (1 - t01).
uniform bool fading = false;
uniform float ring_half = 0.5;

// Sweep direction arrows (G4): one ring of separate filled arrowheads at 60% of the radius, 3 u apart along the arc, each
// 1.4 u wide and 1 u long, pointing the way the beam turns and crawling that way. `rel` = radians turned from the start;
// distance along is measured on the ring itself (rel * ring radius), so the arrows don't shear as the angle grows.
float sweep_arrows(float rel, float r, float reach_r) {
	float rc = reach_r * 0.6, acr = r - rc, along = rel * rc;
	if (abs(acr) > 0.75) return 0.0;
	float u = (fract(along / 3.0 - TIME * 0.45) - 0.5) * 3.0; // metres from the cell's middle, along the turn
	float tip = 0.5 - abs(acr) * 1.4 - u;                     // > 0 behind the arrow's slanted front edges
	float back = u + 0.5;                                      // > 0 ahead of its flat back
	return smoothstep(0.0, 0.06, tip) * smoothstep(0.0, 0.06, back);
}

const vec3 C_HOSTILE = vec3(1.0, 0.176, 0.333);
const vec3 C_HOT = vec3(1.0, 0.88, 0.9);
const vec3 C_RIM = vec3(0.10, 0.04, 0.063);
const vec3 C_FIZZLE = vec3(0.54, 0.54, 0.565);

void fragment() {
	float d;       // signed distance to the outline (negative inside), units
	float along;   // how far "in" this point is (line: along it; round shapes: radius)
	float reach;   // the progress front's position in the same units
	float across = 1.0; // line: |across| / half-width (the active core is the middle of the beam)
	float chev = 0.0;   // sweep: direction chevrons (0..1)
	float start = 0.0;  // sweep: on a beam's start edge (0..1)
	if (shape == 0) {
		vec2 p = vec2((UV.x - 0.5) * t_width, UV.y * t_length);
		vec2 q = abs(p - vec2(0.0, t_length * 0.5)) - vec2(t_width * 0.5, t_length * 0.5);
		d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
		along = p.y;
		reach = progress * t_length;
		across = abs(p.x) / max(0.001, t_width * 0.5);
	} else {
		vec2 p = (UV - 0.5) * 2.0 * t_length;
		float r = length(p);
		float a = atan(p.x, p.y); // 0 = forward
		if (shape == 1) {
			d = r - t_length;
		} else if (shape == 2) {
			// A full circle (a twin sweep's sector) is a circle: no seam drawn behind (sweeps r2, "an extra division").
			d = t_width >= 3.14159 ? r - t_length : max(r - t_length, (abs(a) - t_width) * r);
		} else {
			float best = 1e3;
			for (int i = 0; i < 9; i++) {
				if (i >= count) break;
				float ra = count > 1 ? mix(-t_width, t_width, float(i) / float(count - 1)) : 0.0;
				best = min(best, abs(a - ra) * r);
			}
			d = max(r - t_length, best - ray_half);
		}
		along = r;
		reach = progress * t_length;
		if (shape == 2 && sweep_turn != 0.0) {
			// Angle travelled from the nearest beam's start, in the beam's direction: 0 at its start edge.
			float dir = sign(sweep_turn), span = 6.2831853 / float(max(sweep_beams, 1));
			float rel = mod((a - sweep_from) * dir, span);
			along = rel * r;                         // metres travelled at this radius
			reach = progress * abs(sweep_turn) * r;
			chev = sweep_arrows(rel, r, t_length);
			start = 1.0 - smoothstep(0.05, 0.11, along);
		}
	}
	if (d > 0.0) discard;
	vec3 white = reduce_flash ? vec3(1.0, 0.56, 0.65) : vec3(1.0);
	float edge = mix(0.12, 0.18, final_beat);
	vec3 col;
	float alpha;
	if (shape == 1 && ring_r >= 0.0 && mode <= 1) {
		float band = abs(along - ring_r) - ring_half; // < 0 inside the ring band
		if (band < 0.0) {
			if (band > -rim_width) { col = C_RIM; alpha = 1.0; }
			else if (mode == 1) { col = white; alpha = 0.95; }
			else { col = mix(C_HOT, white, final_beat); alpha = 0.55 + 0.4 * progress; }
		} else if (d > -rim_width) { col = C_RIM; alpha = edge_alpha * 0.8; }
		else if (d > -rim_width - inner_line) { col = C_HOT; alpha = 0.6; }
		else { col = C_HOSTILE; alpha = along < ring_r ? 0.0 : 0.06; } // behind the ring is safe again
		ALBEDO = col;
		ALPHA = alpha;
	} else if (mode == 3) {
		// Fizzle: the edge only, grey, fading.
		if (d < -rim_width - edge) discard;
		col = C_FIZZLE;
		alpha = 1.0 - t01;
	} else if (mode == 2) {
		// Strike: white-hot for the first fifth, then cooling to hostile and fading.
		float k = clamp((t01 - 0.2) / 0.3, 0.0, 1.0);
		col = t01 < 0.2 ? white : mix(white, C_HOSTILE, k);
		alpha = (t01 < 0.2 ? 0.95 : 0.75 * (1.0 - (t01 - 0.2) / 0.8)) * strike_gain;
		if (t01 < 0.2 && d > -rim_width) col = C_RIM;
		else if (d > -rim_width - inner_line) { col = C_HOT; }
		if (shape == 1) {
			// A slam or burst (enemies.md "Telegraph vs hit"): a shock ring runs out to the edge over a thin hot fill, so
			// whoever stands in it stays visible. It used to fill the whole circle white.
			float front = t_length * clamp(t01 / 0.55, 0.0, 1.0), band = abs(along - front);
			float ring = 1.0 - smoothstep(0.18, 0.4, band);
			float gone = 1.0 - smoothstep(0.55, 1.0, t01);
			col = mix(C_HOSTILE, white, ring);
			alpha = max(ring * 0.95, along < front ? 0.32 : 0.12) * gone * strike_gain;
			if (d > -rim_width - inner_line) { col = d > -rim_width ? C_RIM : C_HOT; alpha = max(alpha, 0.8 * gone); }
		}
	} else if (mode == 1) {
		// Active: the hit is happening. Lines get a white core down the middle; round shapes a solid hot fill.
		if (d > -rim_width) { col = C_RIM; alpha = 1.0; }
		else if (d > -rim_width - inner_line) { col = C_HOT; alpha = 1.0; }
		else if (shape == 0) { col = across < 0.5 ? white : C_HOSTILE; alpha = across < 0.5 ? 0.95 : 0.85; }
		else { col = mix(C_HOSTILE, white, 0.6); alpha = 0.85; }
	} else {
		// Warning: outline first; the fill is faint, firmer where the progress has reached; a thin front shows the charge.
		if (d > -rim_width) { col = C_RIM; alpha = edge_alpha; }
		else if (d > -rim_width - edge) { col = mix(C_HOT, white, final_beat); alpha = d > -rim_width - inner_line ? max(edge_alpha, 0.8) : edge_alpha; }
		else {
			col = C_HOSTILE;
			alpha = along <= reach ? 0.28 : 0.08;
			if (progress > 0.0 && progress < 1.0 && abs(along - reach) < 0.04) { col = C_HOT; alpha = 0.8; }
			if (sweep_turn != 0.0 && shape == 2) {
				// A sweep: the fill flows in behind a soft front (no hot line), so the only straight lines are the beams' start edges.
				col = C_HOSTILE;
				alpha = mix(0.08, 0.28, 1.0 - smoothstep(reach - 1.5, reach, along));
			}
			if (chev > 0.0) { col = mix(col, white, 0.6 * chev); alpha = max(alpha, 0.85 * chev); }
			if (start > 0.0) { col = mix(col, white, start); alpha = max(alpha, 0.9 * start); }
		}
	}
	ALBEDO = col;
	ALPHA = alpha * mix(1.0, 0.5, faded) * (fading ? 1.0 - t01 : 1.0);
}
