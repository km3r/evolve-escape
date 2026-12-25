// Gallery colour views (design-system §12: X cycles normal / deuteranopia / protanopia / tritanopia / greyscale), live
// over the whole screen. The matrix comes from Evolve.Ui.Kit.CvdFilter (Machado 2009, linear sRGB), the same maths the
// ui-matrix applies to its screenshots.
shader_type canvas_item;

uniform sampler2D screen_tex : hint_screen_texture, filter_nearest;
uniform mat3 cvd = mat3(1.0);

vec3 to_linear(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(vec3(0.04045), c)); }
vec3 to_srgb(vec3 l) { return mix(l * 12.92, 1.055 * pow(l, vec3(1.0 / 2.4)) - 0.055, step(vec3(0.0031308), l)); }

void fragment() {
	vec3 c = texture(screen_tex, SCREEN_UV).rgb;
	COLOR = vec4(to_srgb(clamp(cvd * to_linear(c), 0.0, 1.0)), 1.0);
}
