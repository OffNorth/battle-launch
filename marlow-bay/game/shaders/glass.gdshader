shader_type spatial;
render_mode cull_disabled, depth_draw_never, shadows_disabled;
#include "res://game/shaders/color.gdshaderinc"
// Vitrages transparents (abribus) : presque invisibles de face, miroirs de biais.
void fragment() {
	float f = pow(1.0 - abs(dot(normalize(NORMAL), VIEW)), 4.0);
	ALBEDO = to_srgb(vec3(0.03, 0.045, 0.045)); ROUGHNESS = 0.05; SPECULAR = 0.6; METALLIC = 0.0; ALPHA = 0.16 + 0.62 * f;
}
