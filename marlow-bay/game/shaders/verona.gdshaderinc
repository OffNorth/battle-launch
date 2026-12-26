#include "res://game/shaders/color.gdshaderinc"
#include "res://game/shaders/street.gdshaderinc"
// Little Verona. CUSTOM0.x = couche + 128 × genre (0 façade, 1 uni, 2 lampe, 3 grille, 4 métal) + 1024 × numéro d'immeuble, écrit par tools/assets/verona.py.
global uniform float night;
global uniform float wet;
uniform sampler2DArray tex_color : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray tex_lit : filter_linear_mipmap, repeat_enable;
uniform sampler2DArray tex_who : filter_nearest, repeat_enable;
uniform float rich = 1.0;
// Clarté du dehors quand on regarde la rue depuis une salle.
uniform float dim = 1.0;
// Sols et toits du modèle : leurs photos sont trop claires en plein soleil.
uniform float shade = 0.5;
varying flat float v_code;
varying vec3 v_world;
varying vec3 v_nor;
void vertex() { v_code = floor(CUSTOM0.x + 0.5); v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; v_nor = mat3(MODEL_MATRIX) * NORMAL; }
float hash(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
void fragment() {
	float who = floor(v_code / 1024.0), rest = v_code - who * 1024.0, kind = floor(rest / 128.0), layer = rest - kind * 128.0; vec4 t = texture(tex_color, vec3(UV, layer));
#ifdef NET
	if (t.g > 0.42) discard;
#endif
	vec3 c = to_lin(t.rgb), e = vec3(0.0), n = normalize(v_nor); float rough = 0.85, metal = 0.0;
	if (kind < 0.5) {
		c *= 0.86 + 0.26 * hash(vec2(who, 3.0)); vec2 m = texture(tex_lit, vec3(UV, layer)).rg; float id = floor(textureLod(tex_who, vec3(UV, layer), 0.0).r * 7.083), pane = step(0.5, id), on = step(0.55, hash(vec2(id, who))), tone = hash(vec2(who, id + 40.0));
		e = (mix(vec3(1.0, 0.62, 0.3), vec3(0.95, 0.85, 0.7), tone) * (0.1 + min(c, vec3(0.45)) * 1.1) * on * pane + c * (m.g * 1.9)) * night; rough = mix(0.88, 0.3, pane);
	} else if (kind > 1.5 && kind < 2.5) { e = c * 1.6; c *= 0.4; }
	else if (kind > 3.5) { metal = 0.55; rough = 0.42; }
	float flat_up = smoothstep(0.7, 0.95, n.y) * wet * step(kind, 1.5); c *= (1.0 - 0.35 * flat_up) * mix(1.0, shade, smoothstep(0.7, 0.95, n.y)); rough = mix(rough, 0.25, flat_up);
	vec3 lamp = vec3(0.0), gloss = vec3(0.0); if (rich > 0.5 && night > 0.02) lamp = street_light(v_world, n, normalize(CAMERA_POSITION_WORLD - v_world), rough, night, gloss);
	ALBEDO = to_srgb(min(c, vec3(0.9)) * dim); ROUGHNESS = rough; METALLIC = metal; SPECULAR = 0.35; EMISSION = to_srgb(e + c * lamp + gloss * 0.4);
}
