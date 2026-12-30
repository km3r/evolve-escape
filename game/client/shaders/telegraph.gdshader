// Enemy telegraphs vs attacks (docs/art/vfx-language.md, C11 2026-11-13: "an outline on the floor warns; solid white-hot
// light hurts"). Soft since playtest 2026-12-26 ("a bit more natural, not the harsh outline"): no drawn lines. The warning
// is heat gathering in the floor: a glow that is brightest along the true edge, frays a little inward and never crosses it,
// a faint dark scorch under that glow so it holds on light floors and in greyscale, and embers filling in as it charges. It lies on the floor: bodies and props stand on
// it and hide what is behind them (user 2026-12-30: "feels like another layer instead of on the floor"); it still draws
// over every other floor effect (render priority). A line's ends are round, not cut square. The quad's local +Z (UV.y up) is the telegraph's forward direction.
//   shape 0 = line: quad t_length x t_width, starting at the quad's back edge
//   shape 1 = circle, 2 = arc (half-angle `t_width`), 3 = fan (`count` rays over +-`t_width`): quad 2R x 2R around the origin
//   mode 0 = warning (a glowing edge, a faint fill that firms up toward impact behind a soft front; the last frames
//            brighten the EDGE only), 1 = active (the hit is happening: solid white-hot core), 2 = strike (the hit just
//            landed: white flash fading to hostile; circles: a shock ring running out), 3 = fizzle (cancelled before impact: a grey edge fading out).
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;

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
	return smoothstep(0.0, 0.22, tip) * smoothstep(0.0, 0.22, back);
}

// Towards the camera by this much (metres): low floor relief (vent rims, plates) never cuts into it, a body still does. The
// camera is orthographic, so this moves nothing on screen.
const float LIFT = 0.12;

void vertex() {
	VERTEX += normalize((inverse(MODEL_MATRIX) * vec4(INV_VIEW_MATRIX[2].xyz, 0.0)).xyz) * LIFT;
}

const vec3 C_HOSTILE = vec3(1.0, 0.176, 0.333);
const vec3 C_HOT = vec3(1.0, 0.88, 0.9);
const vec3 C_RIM = vec3(0.10, 0.04, 0.063);
const vec3 C_FIZZLE = vec3(0.54, 0.54, 0.565);

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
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
		float round_ = min(min(t_width, t_length) * 0.5, 0.6); // round ends; a wide band only softens its corners
		vec2 q = abs(p - vec2(0.0, t_length * 0.5)) - vec2(t_width * 0.5, t_length * 0.5) + round_;
		d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - round_;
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
			start = 1.0 - smoothstep(0.02, 0.3, along);
		}
	}
	if (d > 0.0) discard;
	vec3 white = reduce_flash ? vec3(1.0, 0.56, 0.65) : vec3(1.0);
	// Slow drifting grain in metres, so it looks the same on every size and shape.
	vec2 m = shape == 0 ? vec2(UV.x * t_width, UV.y * t_length) : UV * 2.0 * t_length;
	float grain = noise(m * 1.6 + vec2(TIME * 0.35, -TIME * 0.25)) * 0.6 + noise(m * 4.1 - TIME * 0.5) * 0.4;
	float in_ = -d;                                                  // metres inside the true edge
	float thin = shape == 0 ? clamp(t_width / 1.2, 0.3, 1.0) : 1.0;  // a narrow line has a narrow glow
	float cut = smoothstep(0.0, 0.2 * thin, in_ + 0.05 * grain);     // it starts at the true edge and gathers over 20 cm
	float fray = in_ + (grain - 0.5) * 0.5 * thin;
	float glow = cut * (1.0 - smoothstep(0.12 * thin, 0.62 * thin, fray)); // brightest just inside the edge
	float scorch = cut * (1.0 - smoothstep(0.35 * thin, 1.2 * thin, fray));
	vec3 col;
	float alpha;
	if (shape == 1 && ring_r >= 0.0 && mode <= 1) {
		// An expanding ring: the band is the hit, soft at both sides but full over the metre that hurts.
		float band = 1.0 - smoothstep(ring_half - 0.12, ring_half, abs(along - ring_r) + (grain - 0.5) * 0.1);
		float still = along < ring_r ? 0.0 : 0.07; // behind the ring is safe again
		col = mix(C_HOSTILE, C_HOT, glow);
		alpha = max(still * cut, glow * 0.45 * edge_alpha);
		vec3 hot = mode == 1 ? mix(C_HOT, white, band) : mix(C_HOT, white, final_beat);
		col = mix(col, hot, band);
		alpha = max(alpha, band * (mode == 1 ? 0.95 : 0.45 + 0.4 * progress));
		ALBEDO = col;
		ALPHA = alpha;
	} else if (mode == 3) {
		// Fizzle: the glow goes grey and dies away.
		col = C_FIZZLE;
		alpha = glow * 0.8 * (1.0 - t01);
	} else if (mode == 2) {
		// Strike: white-hot for the first fifth, then cooling to hostile and breaking up as it fades.
		float k = clamp((t01 - 0.2) / 0.3, 0.0, 1.0), soft = smoothstep(0.0, 0.22 * thin, in_);
		float left = 1.0 - smoothstep(grain - 0.35, grain + 0.35, (t01 - 0.2) / 0.8 * 1.3);
		col = mix(white, C_HOSTILE, k);
		alpha = (t01 < 0.2 ? 0.92 : 0.75 * left * (1.0 - t01 * 0.4)) * mix(0.45, 1.0, soft) * cut * strike_gain;
		if (shape == 1) {
			// A slam or burst (enemies.md "Telegraph vs hit"): a shock ring rolls out to the edge over a thin hot haze, so
			// whoever stands in it stays visible.
			float front = t_length * clamp(t01 / 0.55, 0.0, 1.0), band = along - front;
			float ring = (1.0 - smoothstep(0.05, 0.3, band)) * (1.0 - smoothstep(0.1, 0.9, -band + (grain - 0.5) * 0.4));
			float gone = 1.0 - smoothstep(0.5, 1.0, t01);
			col = mix(C_HOSTILE, white, ring);
			alpha = max(ring * 0.95, (along < front ? 0.34 : 0.1) * (0.6 + 0.8 * grain)) * gone * cut * strike_gain;
		}
	} else if (mode == 1) {
		// Active: the hit is happening. Lines get a white core down the middle; round shapes a full hot fill.
		float soft = smoothstep(0.0, 0.14 * thin, in_);
		if (shape == 0) {
			float core = 1.0 - smoothstep(0.38, 0.62, across + (grain - 0.5) * 0.12);
			col = mix(C_HOSTILE, white, core);
			alpha = mix(0.82, 0.95, core) * mix(0.35, 1.0, soft);
		} else { col = mix(C_HOSTILE, white, 0.45 + 0.3 * grain); alpha = 0.85 * mix(0.4, 1.0, soft); }
	} else {
		// Warning: the edge glows from the first frame; the fill is faint, warmer where the charge has reached.
		float filled = 1.0 - smoothstep(reach - 0.7, reach + 0.05, along + (grain - 0.5) * 0.5);
		if (progress <= 0.0) filled = 0.0;
		float lead = filled * smoothstep(reach - 1.0, reach - 0.1, along) * step(progress, 0.999); // the front: a brighter swell, not a line
		if (sweep_turn != 0.0 && shape == 2) { filled = 1.0 - smoothstep(reach - 1.5, reach, along); lead = 0.0; }
		col = mix(C_HOSTILE, C_HOT, lead * 0.45);
		alpha = mix(0.07, 0.2 + 0.12 * grain, filled) + lead * 0.16;
		col = mix(col, C_RIM, scorch * 0.45 * (1.0 - glow));
		alpha = max(alpha, scorch * 0.36);
		col = mix(col, mix(mix(C_HOSTILE, C_HOT, 0.2 + 0.6 * grain), white, final_beat * 0.8), glow);
		alpha = max(alpha, glow * mix(0.82, 1.0, final_beat) * edge_alpha);
		if (chev > 0.0) { col = mix(col, white, 0.5 * chev); alpha = max(alpha, 0.7 * chev); }
		if (start > 0.0) { col = mix(col, white, start); alpha = max(alpha, 0.8 * start); }
		alpha *= cut;
	}
	ALBEDO = col;
	ALPHA = alpha * mix(1.0, 0.5, faded) * (fading ? 1.0 - t01 : 1.0);
}
