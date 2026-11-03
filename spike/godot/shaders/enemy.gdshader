// Procedural walk cycle for instanced enemies. Every enemy is one MultiMesh instance;
// the animation runs entirely in the vertex shader, so CPU cost doesn't grow with enemy count.
// INSTANCE_CUSTOM.r = walk phase offset (0..1), INSTANCE_CUSTOM.g = damage tint (0..1).
shader_type spatial;
render_mode cull_back, diffuse_lambert, specular_disabled;

uniform vec3 base_color : source_color = vec3(0.86, 0.27, 0.22);
uniform vec3 hurt_color : source_color = vec3(1.0, 0.95, 0.8);
uniform float stride_speed = 10.0;
uniform float stride_amount = 0.22;

varying float v_hurt;

void vertex() {
	float phase = INSTANCE_CUSTOM.r * 6.2831853 + TIME * stride_speed;
	float s = sin(phase);

	// Capsule spans y = -0.5..0.5. The lower part acts as legs: swing forward/back,
	// opposite on the left and right side.
	float leg = clamp((-0.05 - VERTEX.y) / 0.45, 0.0, 1.0);
	float side = VERTEX.x >= 0.0 ? 1.0 : -1.0;
	VERTEX.z += s * side * stride_amount * leg;

	// Body bob and side-to-side waddle.
	VERTEX.y += abs(s) * 0.06;
	VERTEX.x += s * 0.1 * (1.0 - leg) * (VERTEX.y + 0.5);

	v_hurt = INSTANCE_CUSTOM.g;
}

void fragment() {
	ALBEDO = mix(base_color, hurt_color, v_hurt);
}
