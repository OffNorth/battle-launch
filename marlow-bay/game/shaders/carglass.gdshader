shader_type spatial;
render_mode cull_disabled, depth_draw_never, shadows_disabled;
#include "res://game/shaders/color.gdshaderinc"
#include "res://game/shaders/street.gdshaderinc"
#include "res://game/shaders/car.gdshaderinc"
// Vitres teintées : on devine l'intérieur de face, la rue s'y reflète de biais. Teinte et opacité viennent des sommets.
global uniform float night;
varying vec3 v_world;
void vertex() { v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	vec3 n = normalize(NORMAL); if (dot(n, VIEW) < 0.0) n = -n; /* le moteur retourne déjà la normale des faces vues de dos */ float nv = clamp(dot(n, VIEW), 0.0, 1.0), f = 0.05 + 0.95 * pow(1.0 - nv, 5.0);
	vec3 wv = normalize(CAMERA_POSITION_WORLD - v_world), wn = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz); vec4 t = city(reflect(-wv, wn), v_world, 0.04, night); float a = FRONT_FACING ? clamp(COLOR.a + f * 0.9, 0.0, 1.0) : 0.07 + 0.3 * f; /* depuis l'habitacle, le verre est presque clair */
	NORMAL = n; ALBEDO = to_srgb(vec3(0.010, 0.015, 0.016)); ROUGHNESS = 0.05; METALLIC = 0.0; SPECULAR = 0.56 * (1.0 - 0.95 * t.w); EMISSION = to_srgb(t.rgb * t.w * f * 1.2 / max(a, 0.2)); ALPHA = a;
}
