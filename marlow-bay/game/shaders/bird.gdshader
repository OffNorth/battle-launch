shader_type spatial;
render_mode cull_disabled;
#include "res://game/shaders/color.gdshaderinc"
// Oiseaux : COLOR.a = distance à l'axe du corps ; INSTANCE_CUSTOM = phase, ampleur du battement, cadence.
varying vec3 tone;
void vertex() {
	float a = COLOR.a * 0.75, beat = sin(TIME * INSTANCE_CUSTOM.z + INSTANCE_CUSTOM.x) * INSTANCE_CUSTOM.y, fold = 1.0 - step(INSTANCE_CUSTOM.y, 0.001) * 0.82;
	VERTEX.x *= fold; VERTEX.y += beat * a * a * 1.6 + a * 0.10 * fold; tone = COLOR.rgb;
}
void fragment() { ALBEDO = to_srgb(tone); ROUGHNESS = 0.9; SPECULAR = 0.1; BACKLIGHT = tone * 0.55; }
