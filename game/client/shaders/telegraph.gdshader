// Enemy telegraphs vs attacks (docs/art/vfx-language.md, C11 2026-11-13: "an outline on the floor warns; solid white-hot
// light hurts"). Cut like the rest of the game (user 2026-12-30: "just rounding is not right, needs to feel part of the art
// style more"): flat colours, straight facets and the models' dark line, no blur and no grain. The floor is split into
// low-poly triangles. The warning is a hostile band along the true edge whose inner side is cut in facets, and the
// triangles inside light up as it charges; a hit is solid, and breaks up triangle by triangle. It lies on the floor: bodies
// and props stand on it and hide what is behind them; it still draws over every other floor effect (render priority).
// A line's corners are cut and a circle is a polygon, both a few centimetres inside the area that hurts. The quad's local
// +Z (UV.y up) is the telegraph's forward direction.
//   shape 0 = line: quad t_length x t_width, starting at the quad's back edge
//   shape 1 = circle, 2 = arc (half-angle `t_width`), 3 = fan (`count` rays over +-`t_width`): quad 2R x 2R around the origin
//   mode 0 = warning (a flat band at the edge, a faint fill whose facets light up toward impact; the last frames
//            brighten the EDGE only), 1 = active (the hit is happening: solid white-hot core), 2 = strike (the hit just
//            landed: white flash fading to hostile; circles: a shock ring running out), 3 = fizzle (cancelled before impact: a grey edge fading out).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

#include "res://shaders/facets.gdshaderinc"

uniform int shape = 0;
uniform int mode = 0;
uniform float t_length = 5.0;
uniform float t_width = 1.0;
uniform int count = 3;
uniform float progress = 0.0;
uniform float final_beat = 0.0;
uniform float t01 = 0.0;
uniform float edge_alpha = 1.0;
// Fan rays: half-width, and a fade once firing starts (M1 playtest C6: only thin turning rays stay during the volleys).
uniform float ray_half = 0.12;
uniform float faded = 0.0;
uniform bool reduce_flash = false;
// Flash reduction caps a big strike's brightness (ui-ux §20.7.2 area rule): the strike's alpha is scaled by this.
uniform float strike_gain = 1.0;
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
	return clamp(tip / 0.05, 0.0, 1.0) * clamp(back / 0.05, 0.0, 1.0);
}

// Towards the camera by this much (metres): low floor relief (vent rims, plates) never cuts into it, a body still does. The
// camera is orthographic, so this moves nothing on screen.
const float LIFT = 0.12;

void vertex() {
	VERTEX += normalize((inverse(MODEL_MATRIX) * vec4(INV_VIEW_MATRIX[2].xyz, 0.0)).xyz) * LIFT;
}

// A circle as a polygon: how far outside it a point is.
float polygon(vec2 p, float radius) {
	float half_ = PI / clamp(round(radius * 6.0), 14.0, 36.0), a = atan(p.x, p.y);
	return length(p) * cos(mod(a + half_, half_ * 2.0) - half_) - radius * cos(half_);
}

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
		float corner = min(min(t_width, t_length) * 0.3, 0.34); // cut corners
		d = max(max(q.x, q.y), (q.x + q.y + corner) * 0.7071);
		along = p.y;
		reach = progress * t_length;
		across = abs(p.x) / max(0.001, t_width * 0.5);
	} else {
		vec2 p = (UV - 0.5) * 2.0 * t_length;
		float r = length(p);
		float a = atan(p.x, p.y); // 0 = forward
		float outer = polygon(p, t_length);
		if (shape == 1) {
			d = outer;
		} else if (shape == 2) {
			// A full circle (a twin sweep's sector) is a circle: no seam drawn behind (sweeps r2, "an extra division").
			d = t_width >= 3.14159 ? outer : max(outer, (abs(a) - t_width) * r);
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
			start = 1.0 - step(0.2, along);
		}
	}
	vec3 white = reduce_flash ? vec3(1.0, 0.56, 0.65) : vec3(1.0);
	// In metres, so the facets are the same size on every shape.
	vec2 m = shape == 0 ? vec2((UV.x - 0.5) * t_width, UV.y * t_length) : (UV - 0.5) * 2.0 * t_length;
	// A big area has bigger facets, or its fill turns to speckle.
	float big = shape == 0 ? clamp(min(t_width, t_length) * 0.45, 0.62, 1.5) : clamp(t_length * 0.3, 0.62, 2.2);
	vec2 facet = vec2(facets(m, 0.62).x, facets(m, big).y); // the edge is cut fine, the fill coarse
	float in_ = -d;                                                  // metres inside the true edge
	float thin = shape == 0 ? clamp(t_width / 1.2, 0.3, 1.0) : shape == 3 ? 0.35 : 1.0; // a narrow line has a narrow band
	float inside = past(in_);
	float rim = 1.0 - past(in_ - 0.05 * thin);                       // the models' dark line, just inside the true edge
	float band = 1.0 - past(in_ - (0.13 + 0.24 * facet.x) * thin);   // the hostile band; its inner side is cut in facets
	float under = 1.0 - past(in_ - (0.22 + 0.42 * facet.x) * thin);  // a dark facet edge behind it: it holds on light floors
	vec3 col;
	float alpha;
	if (shape == 1 && ring_r >= 0.0 && mode <= 1) {
		// An expanding ring: the band is the hit, flat and full over the metre that hurts, with the dark line on both sides.
		float off = ring_half - abs(along - ring_r), hit = past(off);
		col = C_HOSTILE;
		alpha = max(along < ring_r ? 0.0 : 0.08, band * 0.5 * edge_alpha); // behind the ring is safe again
		vec3 hot = mode == 1 ? mix(C_HOSTILE, white, past(off - 0.1 - 0.12 * facet.x)) : mix(C_HOSTILE, white, 0.35 + 0.65 * final_beat);
		col = mix(col, mix(C_RIM, hot, past(off - 0.05)), hit);
		alpha = max(alpha, hit * (mode == 1 ? 0.95 : 0.45 + 0.4 * progress));
	} else if (mode == 3) {
		// Fizzle: the band goes grey and drops away facet by facet.
		col = mix(C_FIZZLE, C_RIM, rim);
		alpha = band * 0.8 * step(t01, facet.y * 0.8 + 0.2);
	} else if (mode == 2) {
		// Strike: solid white for the first fifth, then hostile, and it breaks up facet by facet.
		float left = step((t01 - 0.2) / 0.8, 0.15 + facet.y * 0.85);
		col = mix(t01 < 0.2 ? white : t01 < 0.45 ? mix(C_HOSTILE, white, 0.4) : C_HOSTILE, C_RIM, rim);
		alpha = (t01 < 0.2 ? 0.92 : 0.75 * left) * strike_gain;
		if (shape == 1) {
			// A slam or burst (enemies.md "Telegraph vs hit"): a shock ring rolls out to the edge over a flat hot haze, so
			// whoever stands in it stays visible.
			float front = t_length * clamp(t01 / 0.55, 0.0, 1.0), behind = front - along;
			float ring = past(behind + 0.15) * (1.0 - past(behind - 0.35 - 0.5 * facet.x));
			col = mix(C_HOSTILE, white, ring);
			alpha = max(ring * 0.95, (behind > 0.0 ? 0.24 + 0.16 * facet.y : 0.1) * step(t01, 0.45 + facet.y * 0.55)) * (1.0 - smoothstep(0.7, 1.0, t01)) * strike_gain;
		}
	} else if (mode == 1) {
		// Active: the hit is happening. Lines get a white core down the middle, its sides cut anew twelve times a second.
		float live = facets(m + floor(TIME * (reduce_flash ? 3.0 : 12.0)) * vec2(3.7, 1.3), 0.62).x;
		float core = shape == 0 ? past(0.66 - 0.28 * live - across) : past(in_ - (0.2 + 0.4 * live));
		col = mix(mix(C_HOSTILE, C_RIM, rim), white, core);
		alpha = mix(0.88, 0.95, core);
	} else {
		// Warning: the band is there from the first frame; the facets the charge has reached are a step stronger.
		float jag = (facet.x - 0.5) * (sweep_turn != 0.0 && shape == 2 ? 0.0 : 1.1);
		float filled = progress <= 0.0 ? 0.0 : past(reach - along - jag);
		float lead = progress < 0.999 && !(sweep_turn != 0.0 && shape == 2) ? filled * (1.0 - past(reach - along - jag - 0.3)) : 0.0;
		col = C_HOSTILE;
		alpha = mix(0.08 + 0.02 * step(0.5, facet.y), 0.2 + 0.035 * floor(facet.y * 3.0), filled); // <= 0.28: stacking can't fake a hit
		alpha = max(alpha, lead * 0.42);
		col = mix(col, C_RIM, under * 0.55);
		alpha = max(alpha, under * 0.36);
		vec3 edge = mix(mix(C_HOSTILE, white, 0.9 * final_beat), C_RIM, rim * 0.85);
		col = mix(col, edge, band);
		alpha = max(alpha, band * mix(0.9, 1.0, final_beat) * edge_alpha);
		if (chev > 0.0) { col = mix(col, white, 0.5 * chev); alpha = max(alpha, 0.7 * chev); }
		if (start > 0.0) { col = mix(col, white, start); alpha = max(alpha, 0.8 * start); }
	}
	ALBEDO = col;
	ALPHA = alpha * inside * mix(1.0, 0.5, faded) * (fading ? 1.0 - t01 : 1.0);
}
