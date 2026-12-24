shader_type spatial;
#include "res://game/shaders/color.gdshaderinc"
// Toutes les surfaces solides du jeu. Couleur, matière, brillance et métal viennent des sommets : un seul matériau, donc peu d'appels de dessin.
// COLOR = teinte (rgb) + occlusion (a) ; CUSTOM0.x = couche + 32 × lueur + 64 × rugosité + 8192 × métal ; UV = mètres / côté du carreau.
global uniform float wet;
global uniform float night;
uniform sampler2DArray tex_color : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray tex_relief : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float ground = 0.0; // 1 : décor de la ville, posé sur un sol plat (salissure et ombre de contact au pied)
varying flat float v_layer;
varying vec3 v_glow;
varying vec3 v_world;
varying vec3 v_up;

void vertex() {
	float m = CUSTOM0.x, me = floor(m / 8192.0); m -= me * 8192.0; float ro = floor(m / 64.0); m -= ro * 64.0; float gl = step(31.5, m); v_layer = m - gl * 32.0; v_glow = vec3(gl, ro / 63.5, me / 15.0);
	COLOR.rgb = mix(COLOR.rgb / 12.92, pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4)), step(0.04045, COLOR.rgb));
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_up = (MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz;
}

vec3 bump(vec3 n, vec3 p, vec2 uv, vec2 t) {
	vec3 a = dFdx(p), b = dFdy(p); vec2 u = dFdx(uv), v = dFdy(uv);
	vec3 bp = cross(b, n), ap = cross(n, a);
	vec3 tx = bp * u.x + ap * v.x, ty = bp * u.y + ap * v.y;
	float k = inversesqrt(max(max(dot(tx, tx), dot(ty, ty)), 1e-20));
	// v descend dans l'image alors que la normale scannée monte : d'où le signe.
	return normalize(n * sqrt(max(1.0 - dot(t, t), 0.04)) + (tx * t.x - ty * t.y) * k);
}

void fragment() {
	vec3 c = to_lin(texture(tex_color, vec3(UV, v_layer)).rgb) * 4.0;
	vec3 r = texture(tex_relief, vec3(UV, v_layer)).rgb;
	// Grandes taches douces : casse la répétition du carreau.
	float macro = lin1(texture(tex_color, vec3(v_world.xz * 0.037 + v_world.y * vec2(0.021, 0.029), 4.0)).g) * 4.0;
	float up = clamp(normalize(v_up).y, 0.0, 1.0), glow = v_glow.x, rough = r.b * v_glow.y, metal = v_glow.z;
	vec3 tint = COLOR.rgb;
	if (v_layer == 1.0 && metal > 0.9) { // peinture routière usée par les pneus
		float worn = lin1(texture(tex_color, vec3(v_world.xz * 0.19, 20.0)).g) * 1.7 + macro * 0.75 + c.g * 0.5;
		float keep = smoothstep(0.95, 1.75, worn) * 0.93;
		tint = mix(vec3(0.052, 0.055, 0.058), tint * 0.82, keep); c = mix(c, vec3(0.45 + 0.55 * c.g), keep); r.xy = mix(r.xy, vec2(0.5), keep * 0.4); metal = 0.0; rough = mix(rough, 0.6, keep);
	}
	vec3 col = tint * c * mix(0.85, macro * 0.85, 0.35 * (1.0 - metal)); // 0,85 : les teintes de la palette sont plus claires que de vraies peintures
	vec2 t = r.xy * 2.0 - 1.0;
	float ao = COLOR.a;
	// Pied des murs et du mobilier : poussière et ombre de contact.
	float low = ground * (1.0 - smoothstep(0.1, 1.1, v_world.y + macro * 0.25)) * (1.0 - up);
	col *= 1.0 - low * 0.35; ao *= 1.0 - low * 0.35;
	// Pluie : surfaces plus sombres et brillantes, flaques dans les creux.
	float porous = wet * (1.0 - metal);
	float pool = smoothstep(0.92, 1.12, macro) * smoothstep(0.985, 1.0, up) * wet;
	col *= mix(1.0, 0.58, porous * smoothstep(0.1, 0.7, rough) * (0.35 + 0.65 * up));
	rough = mix(rough, rough * 0.45, wet * (0.3 + 0.7 * up)); rough = mix(rough, 0.04, pool); t *= 1.0 - pool * 0.95;
	NORMAL = bump(normalize(NORMAL), VERTEX, UV, t);
	ALBEDO = to_srgb(min(col, vec3(0.92)));
	ROUGHNESS = clamp(rough, 0.045, 1.0);
	METALLIC = metal;
	SPECULAR = 0.5;
	AO = ao; AO_LIGHT_AFFECT = 0.25;
	EMISSION = to_srgb(tint * glow * mix(0.35, 3.2, night));
}
