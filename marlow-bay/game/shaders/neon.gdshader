shader_type spatial;
#include "res://game/shaders/color.gdshaderinc"
#include "res://game/shaders/street.gdshaderinc"
render_mode cull_disabled;
// Quartier néon. CUSTOM0 = teinte (racine carrée, 3 octets), lueur reçue des enseignes voisines (de même, calculée d'avance par tools/assets/neon.py), et code : couche + 8 × genre (0 façade, 1 affiche, 2 mur nu où l'on dessine des fenêtres, 3 uni, 4 tube, 5 sol).
global uniform float night;
global uniform float wet;
uniform sampler2DArray tex_color : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform float rich = 1.0;
varying flat float v_code;
varying vec3 v_ink;
varying vec3 v_glow;
varying vec3 v_world;
varying vec3 v_nor;

vec3 three(float v) { float b = floor(v / 65536.0); v -= b * 65536.0; float g = floor(v / 256.0); return vec3(v - g * 256.0, g, b) / 255.0; }
void vertex() { v_code = floor(CUSTOM0.z + 0.5); v_ink = three(CUSTOM0.x); v_ink *= v_ink; v_glow = three(CUSTOM0.y); v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; v_nor = NORMAL; }
float hash(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
void fragment() {
	float kind = floor(v_code / 8.0), layer = v_code - kind * 8.0; vec3 c = v_ink, e = vec3(0.0), n = normalize(v_nor); float rough = 0.75, metal = 0.0; vec2 side = vec2(-n.z, n.x);
	vec2 m = vec2(dot(v_world.xz, side), v_world.y - 3.0); // mètres le long du mur, et en hauteur
	if (kind < 0.5 || kind > 4.5) c = to_lin(texture(tex_color, vec3(UV, layer)).rgb);
	if (kind < 0.5) {
		vec2 cell = floor(m / vec2(3.1, 3.5)); float on = step(0.66, hash(cell + layer * 17.0)), warm = hash(cell.yx + 5.0), top = smoothstep(5.0, 7.5, m.y), lum = dot(c, vec3(0.3, 0.6, 0.1));
		float hi = max(c.r, max(c.g, c.b)), shop = smoothstep(0.15, 0.45, (hi - min(c.r, min(c.g, c.b))) / max(hi, 0.01)); e = c * mix(vec3(2.2 * shop), mix(vec3(1.5, 1.0, 0.55), vec3(0.7, 1.0, 1.35), step(0.6, warm)) * on * smoothstep(0.02, 0.12, lum) * 2.2, top) * night; rough = layer > 0.5 ? 0.35 : 0.7;
	} else if (kind < 1.5) { // affiche : toujours lisible, même vue par l'arrière (on la retourne dans son emplacement de la planche)
		vec2 u = UV, ux = dFdx(UV), uy = dFdy(UV), sx = dFdx(SCREEN_UV), sy = dFdy(SCREEN_UV); float w = u.y < 0.375 ? 0.5 : u.y < 0.625 || u.x > 0.75 ? 0.25 : 0.125; if ((ux.x * uy.y - uy.x * ux.y) * (sx.x * sy.y - sy.x * sx.y) < 0.0) u.x = (2.0 * floor(u.x / w) + 1.0) * w - u.x;
		vec3 t = to_lin(textureGrad(tex_color, vec3(u, layer), ux, uy).rgb); c = t * 0.25; e = t * mix(0.55, 1.7, night) * (1.0 + 0.05 * sin(TIME * 2.6 + floor(UV.x * 4.0) * 2.1 + floor(UV.y * 8.0))); rough = 0.4; }
	else if (kind < 2.5) {
		vec2 q = m / vec2(2.8, 3.5), cell = floor(q), f = fract(q), w = max(fwidth(q), vec2(0.001)); vec2 a = clamp((f - vec2(0.14, 0.28)) / w + 0.5, 0.0, 1.0) * clamp((vec2(0.86, 0.84) - f) / w + 0.5, 0.0, 1.0); float pane = mix(a.x * a.y, 0.4, clamp(max(w.x, w.y) * 1.3 - 0.4, 0.0, 1.0)) * step(4.0, m.y), on = step(0.62, hash(cell));
		c = mix(c * 1.5 + 0.012, vec3(0.03, 0.045, 0.06), pane); rough = mix(0.8, 0.18, pane); e = mix(vec3(1.0, 0.68, 0.36), vec3(0.45, 0.72, 1.0), step(0.6, hash(cell.yx + 9.0))) * on * pane * (0.35 + 0.65 * hash(cell + 3.0)) * night;
	} else if (kind > 3.5 && kind < 4.5) { e = v_ink * mix(0.9, 3.2, night); c = v_ink * 0.3; }
	else if (kind > 4.5) { rough = mix(0.8, 0.22, wet); c *= mix(1.0, 0.6, wet); }
	ALBEDO = to_srgb(min(c, vec3(0.9))); ROUGHNESS = rough; METALLIC = metal; SPECULAR = 0.4;
	vec3 lamp = vec3(0.0), gloss = vec3(0.0); if (rich > 0.5 && night > 0.02) lamp = street_light(v_world, n, normalize(CAMERA_POSITION_WORLD - v_world), rough, night, gloss);
	EMISSION = to_srgb(e + (v_glow * v_glow * (c * 1.1 + 0.012 + 0.05 * wet * step(4.5, kind)) + c * lamp) * night + gloss * 0.5);
}
