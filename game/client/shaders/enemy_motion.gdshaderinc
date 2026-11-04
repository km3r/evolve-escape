// The crowd walk cycle, shared by the enemy body and its outline pass so both move together.
// Capsule spans y = -0.5..0.5; the lower part swings like legs, opposite on each side.
vec3 enemy_stride(vec3 v, float time01, float stride_amount) {
	float s = sin(time01 * 6.2831853);
	float leg = clamp((-0.05 - v.y) / 0.45, 0.0, 1.0);
	float side = v.x >= 0.0 ? 1.0 : -1.0;
	v.z += s * side * stride_amount * leg;
	v.y += abs(s) * 0.06;
	v.x += s * 0.1 * (1.0 - leg) * (v.y + 0.5);
	return v;
}
