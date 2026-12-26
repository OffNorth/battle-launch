shader_type spatial;
render_mode cull_disabled;
#include "res://game/shaders/color.gdshaderinc"
#include "res://game/shaders/street.gdshaderinc"
#include "res://game/shaders/season.gdshaderinc"
// Feuillages : palmes, ramures, haies, herbe, fleurs. Les feuilles laissent passer un peu de soleil et bougent avec le vent.
// COLOR = teinte / 2 (rgb) + occlusion (a) ; CUSTOM0.x = souplesse (0-255) + 256 × décalage (0-255).
global uniform float wet;
global uniform float night;
uniform sampler2D atlas : source_color, filter_linear_mipmap, repeat_disable;
varying float v_shade;
varying vec3 v_world;

void vertex() {
	float m = CUSTOM0.x, ph = floor(m / 256.0), sw = (m - ph * 256.0) / 255.0; ph *= 0.0246;
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; float gust = 0.55 + 0.45 * sin(TIME * 0.43 + w.x * 0.021 + w.z * 0.017) + wet * 0.9;
	// Balancement lent de toute la branche, puis frémissement rapide des bouts.
	float a = TIME * (1.1 + 0.5 * wet) + ph + w.x * 0.11 + w.z * 0.07, b = TIME * 3.7 + ph * 5.0 + w.y * 1.3;
	VERTEX += sw * gust * (vec3(sin(a), 0.35 * sin(a * 1.7 + 1.0), cos(a * 0.8 + ph)) * 0.16 + vec3(0.8, 0.0, 0.45) * 0.10 + sw * vec3(sin(b), cos(b * 1.13), sin(b * 0.9 + 2.0)) * 0.035);
	COLOR.rgb = (COLOR.rgb * (COLOR.rgb * (COLOR.rgb * 0.305306011 + 0.682171111) + 0.012522878)) * 2.1; v_shade = COLOR.a; v_world = w;
}

void fragment() {
	vec4 t = texture(atlas, UV); vec2 d = fwidth(UV) * 2048.0;
	// La découpe s'amincit dans les images réduites : on la renforce avec la distance pour garder des arbres pleins.
	float a = t.a * (1.0 + clamp(log2(max(max(d.x, d.y), 1.0)), 0.0, 5.0) * 0.28); if (a < 0.45) discard;
	vec3 c = to_lin(t.rgb) * COLOR.rgb * (0.55 + 0.45 * v_shade); vec3 n = normalize(NORMAL);
	// Automne : les feuillus (milieu de la planche) virent au jaune, à l'orange ou au rouge d'un arbre à l'autre. Neige : elle tient sur le dessus des branches.
	float broad = step(0.25, UV.y) * step(UV.y, 0.75), hue = 0.5 + 0.5 * sin(v_world.x * 0.31 + sin(v_world.z * 0.23) * 2.0), l = dot(c, vec3(0.3, 0.6, 0.1)); c = mix(c, l * mix(vec3(2.6, 1.25, 0.22), vec3(2.5, 0.62, 0.14), hue), autumn * broad * 0.88);
	float snow = snow_at(v_world.y, 0.35 + 0.65 * smoothstep(0.35, 0.95, v_shade) * smoothstep(-0.2, 0.5, (INV_VIEW_MATRIX * vec4(n, 0.0)).y), 1.0); c = mix(c, vec3(0.29, 0.32, 0.36), snow * 0.85);
	NORMAL = n; ALBEDO = to_srgb(min(c * (1.0 - 0.25 * wet), vec3(0.9))); BACKLIGHT = c * vec3(0.55, 0.62, 0.22) * v_shade; ROUGHNESS = mix(0.62, 0.3, wet); SPECULAR = 0.28; AO = 0.25 + 0.75 * v_shade; AO_LIGHT_AFFECT = 0.45;
	vec3 gloss, lamp = street_light(v_world, vec3(0.0, 1.0, 0.0), vec3(0.0, 1.0, 0.0), 0.8, night, gloss); EMISSION = to_srgb(c * lamp * (0.4 + 0.6 * v_shade));
}
