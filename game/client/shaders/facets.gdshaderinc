// How danger on the floor is drawn (user 2026-12-30: "needs to feel part of the art style more"; docs/art/vfx-language.md):
// flat colours, edges cut in straight facets, the models' dark line; no blur, no grain. Shared by the attack warnings, the
// enemies' pools, the live floor and the timed hazards.
// Linear values of the palette's colours, so the band is the very red the enemies wear (#FF2D55) and the line is the models'
// outline (#14121A).
const vec3 C_HOSTILE = vec3(1.0, 0.026, 0.091);
const vec3 C_RIM = vec3(0.007, 0.006, 0.010);
const vec3 C_FIZZLE = vec3(0.27, 0.27, 0.29);

float facet_hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

// The floor as low-poly triangles with sides of about `size` metres. x: a height that is linear over each triangle, so any line cut through
// it is made of straight pieces; y: one random value for the whole triangle.
vec2 facets(vec2 p, float size) {
	p /= size;
	vec2 s = p + (p.x + p.y) * 0.3660254, i = floor(s), f = s - i;
	bool low = f.x > f.y;
	vec3 w = low ? vec3(1.0 - f.x, f.x - f.y, f.y) : vec3(1.0 - f.y, f.y - f.x, f.x);
	return vec2(facet_hash(i) * w.x + facet_hash(i + (low ? vec2(1.0, 0.0) : vec2(0.0, 1.0))) * w.y + facet_hash(i + vec2(1.0)) * w.z, facet_hash(i * 2.0 + (low ? vec2(0.37) : vec2(9.71))));
}

// A clean edge one pixel wide: 1 where x > 0.
float past(float x) { return clamp(x / max(fwidth(x), 1e-4) + 0.5, 0.0, 1.0); }
