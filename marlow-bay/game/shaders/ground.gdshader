shader_type spatial;
#include "res://game/shaders/color.gdshaderinc"
#include "res://game/shaders/street.gdshaderinc"
#include "res://game/shaders/season.gdshaderinc"
// Terrain naturel. COLOR = parts de roche, sable, terre et dallage (le reste : herbe) ; CUSTOM0.x = matière du dallage + 32 si campagne.
// Les deux matières les plus présentes se mélangent selon leur relief : le sable entre dans les creux de l'herbe, la roche dépasse.
global uniform float wet;
global uniform float night;
uniform sampler2DArray tex_color : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray tex_relief : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float tile[32];
varying flat float v_layer;
varying vec3 v_world;
varying vec4 v_mix;
void vertex() { v_layer = CUSTOM0.x; v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; v_mix = COLOR; }
vec3 bump(vec3 n, vec3 p, vec2 uv, vec2 t) {
	vec3 a = dFdx(p), b = dFdy(p); vec2 u = dFdx(uv), v = dFdy(uv); vec3 bp = cross(b, n), ap = cross(n, a), tx = bp * u.x + ap * v.x, ty = bp * u.y + ap * v.y;
	return normalize(n * sqrt(max(1.0 - dot(t, t), 0.04)) + (tx * t.x - ty * t.y) * inversesqrt(max(max(dot(tx, tx), dot(ty, ty)), 1e-20)));
}
void fragment() {
	float wild = step(31.5, v_layer), pave = v_layer - 32.0 * wild; vec2 p = v_world.xz;
	float macro = lin1(texture(tex_color, vec3(p * 0.037, 4.0)).g) * 4.0, big = lin1(texture(tex_color, vec3(p * 0.0113, 19.0)).g) * 2.6 + lin1(texture(tex_color, vec3(p.yx * 0.071, 20.0)).g) * 1.4;
	float w[5]; w[0] = max(0.0, 1.0 - v_mix.r - v_mix.g - v_mix.b - v_mix.a); w[1] = v_mix.r; w[2] = v_mix.g; w[3] = v_mix.b; w[4] = v_mix.a;
	int a = 0, b = 1; if (w[1] > w[0]) { a = 1; b = 0; } for (int i = 2; i < 5; i++) { if (w[i] > w[a]) { b = a; a = i; } else if (w[i] > w[b]) b = i; }
	float layer[5]; layer[0] = wild > 0.5 ? 18.0 : 29.0; layer[1] = 20.0; layer[2] = 21.0; layer[3] = 19.0; layer[4] = pave;
	vec3 tint[5]; float parch = smoothstep(0.35, 2.1, big);
	tint[0] = mix(mix(vec3(0.052, 0.092, 0.024), vec3(0.088, 0.122, 0.034), parch), mix(vec3(0.062, 0.092, 0.030), vec3(0.205, 0.172, 0.082), parch), wild); tint[1] = vec3(0.262, 0.238, 0.195); tint[2] = vec3(0.577, 0.451, 0.238); tint[3] = vec3(0.330, 0.220, 0.120); tint[4] = pave == 26.0 ? vec3(0.254, 0.198, 0.144) : vec3(0.292, 0.272, 0.242);
	vec2 ua = p / tile[int(layer[a])], ub = p / tile[int(layer[b])]; vec3 ca = to_lin(texture(tex_color, vec3(ua, layer[a])).rgb) * 4.0, ra = texture(tex_relief, vec3(ua, layer[a])).rgb; vec3 col = tint[a] * ca, re = ra; float soft = a == 4 ? 0.0 : 1.0;
	if (w[b] > 0.02) { vec3 cb = to_lin(texture(tex_color, vec3(ub, layer[b])).rgb) * 4.0, rb = texture(tex_relief, vec3(ub, layer[b])).rgb; float t = smoothstep(-0.22, 0.22, w[b] - w[a] + (cb.g - ca.g) * 0.28 + (macro - 1.0) * 0.25); col = mix(col, tint[b] * cb, t); re = mix(re, rb, t); soft = mix(soft, b == 4 ? 0.0 : 1.0, t); }
	col *= mix(0.85, macro * 0.85, 0.4); vec2 n = (re.xy * 2.0 - 1.0) * 0.9;
	// Bord de mer et de rivière : sol mouillé, plus sombre.
	float damp = (1.0 - smoothstep(-0.95, -0.35, v_world.y)) * (1.0 - wet); col *= 1.0 - damp * 0.42; vec3 up = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
	float rough = mix(re.b, max(re.b, 0.85), soft); rough = mix(rough, 0.35, damp); float pool = smoothstep(0.92, 1.12, macro) * smoothstep(0.985, 1.0, up.y) * wet * (1.0 - soft * 0.6); col *= mix(1.0, 0.6, wet); rough = mix(rough * mix(1.0, 0.6, wet), 0.05, pool); n *= 1.0 - pool;
	col = mix(col, col * vec3(1.35, 0.98, 0.62), autumn * 0.55 * soft * w[0]); float snow = snow_at(v_world.y, up.y, macro); col = mix(col, snow_tone(macro, re.b), snow * (0.9 + 0.1 * smoothstep(0.9, 1.1, macro))); rough = mix(rough, 0.72, snow); n *= 1.0 - 0.45 * snow;
	NORMAL = bump(normalize(NORMAL), VERTEX, p, vec2(n.x, n.y)); ALBEDO = to_srgb(min(col, vec3(0.9))); ROUGHNESS = clamp(rough, 0.05, 1.0); SPECULAR = mix(0.5, 0.18, soft * (1.0 - damp)); METALLIC = 0.0;
	vec3 gloss = vec3(0.0), lamp = vec3(0.0); if (night > 0.02) lamp = street_light(v_world, normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz), normalize(CAMERA_POSITION_WORLD - v_world), ROUGHNESS, night, gloss); EMISSION = to_srgb(col * lamp + gloss);
}
