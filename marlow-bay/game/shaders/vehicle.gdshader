shader_type spatial;
#include "res://game/shaders/color.gdshaderinc"
#include "res://game/shaders/street.gdshaderinc"
#include "res://game/shaders/car.gdshaderinc"
// Toutes les pièces d'un véhicule, sans texture. La « couche » des sommets donne la famille de matière :
// 0 mat, 1 peinture du véhicule, 2 laque de couleur fixe, 3 métal, 4 vitre opaque (vue lointaine), 5 phare, 6 feu arrière, 7 clignotant, 8 calandre,
// 19 modèle 3D texturé en couleurs, 20 livrée vernie ; 17 modèle 3D peint à la couleur du véhicule, 18 modèle 3D de couleur fixe (UV.x : couche + position ; couche 0 : optiques),
// 9 plaque, 10 tissu et cuir, 11-12 gyrophares, 13 enseigne lumineuse, 14 pneu, 15 girouette d'autobus.
global uniform float wet;
global uniform float night;
// Valeurs propres à chaque véhicule : un matériau par véhicule (les valeurs « par instance » de Godot sont limitées à 64 objets sur certains téléphones).
uniform vec3 paint = vec3(0.5, 0.04, 0.03); // lumière linéaire
uniform vec4 lamps = vec4(0.0);             // freins, clignotant (-1 gauche, 1 droite, 2 les deux), phares, gyrophare
uniform float vinyl = 0.0; uniform vec3 vinyl_tone = vec3(0.8); uniform float finish = 0.0; uniform vec3 size = vec3(1.8, 1.3, 4.4); // préparation : dessin, sa couleur, finition ; largeur, hauteur, longueur
uniform float tag = 0.0;                    // numéro du véhicule : plaque et saleté
uniform sampler2DArray tex_skin : filter_linear_mipmap_anisotropic, repeat_disable; // rouge : nuance, vert : peinture, bleu : chrome
varying flat float v_kind;
varying vec2 v_info;
varying vec3 v_world;
varying vec3 v_local;
varying vec3 v_face;

void vertex() {
	float m = CUSTOM0.x, me = floor(m / 8192.0); m -= me * 8192.0; float ro = floor(m / 64.0); m -= ro * 64.0; v_kind = m - step(31.5, m) * 32.0; v_info = vec2(ro / 63.5, me / 15.0);
	COLOR.rgb = mix(COLOR.rgb / 12.92, pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4)), step(0.04045, COLOR.rgb));
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; v_local = VERTEX; v_face = NORMAL;
}

const int FONT[30] = int[30](31599, 11415, 29671, 29647, 23497, 31183, 31215, 29330, 31727, 31695, 11245, 27566, 31015, 27502, 31143, 31140, 23533, 4719, 23469, 18727, 24557, 31597, 31716, 27565, 31183, 29842, 23402, 23213, 23186, 29351);
vec3 plate(vec2 p) {
	vec3 back = mix(vec3(0.74, 0.76, 0.74), vec3(0.10, 0.27, 0.40), step(0.86, p.y)); vec2 edge = min(p, 1.0 - p); back *= mix(0.25, 1.0, step(0.022, edge.x) * step(0.045, edge.y));
	vec2 q = vec2((p.x - 0.07) / 0.86 * 7.0, (0.76 - p.y) / 0.56 * 5.0); if (q.x < 0.0 || q.x >= 7.0 || q.y < 0.0 || q.y >= 5.0) return back;
	int cell = int(q.x), col = int(fract(q.x) * 4.0), row = int(q.y); if (col > 2) return back; float h = h11(tag * 3.7 + float(cell) * 11.3); int g = cell < 3 ? 10 + int(h * 19.99) : int(h * 9.99);
	return (FONT[g] >> (14 - row * 3 - col) & 1) == 1 ? vec3(0.02, 0.03, 0.05) : back;
}

// Dessins posés sur la laque : part de la couleur du vinyle en ce point.
float digits(vec2 q) { // deux chiffres dans un cadre de 0 à 1
	int num = int(mod(tag, 90.0)) + 10; vec2 c = vec2(q.x * 7.0, (1.0 - q.y) * 5.0); if (c.x < 0.0 || c.x >= 7.0 || c.y < 0.0 || c.y >= 5.0) return 0.0; int g = c.x < 3.0 ? num / 10 : c.x >= 4.0 ? num % 10 : -1; if (g < 0) return 0.0; int col = int(c.x < 3.0 ? c.x : c.x - 4.0); return float(FONT[g] >> (14 - int(c.y) * 3 - col) & 1);
}
vec2 wrap(vec3 p, vec3 n) { // x : part du vinyle, y : chiffres
	float side = step(0.45, abs(n.x)), h = p.y / size.y, d = p.z / size.z;
	if (vinyl == 1.0) return vec2(smoothstep(0.066, 0.072, abs(p.x)) * (1.0 - smoothstep(0.262, 0.268, abs(p.x))) * (1.0 - side), 0.0);
	if (vinyl == 2.0) return vec2(side * max(step(0.34, h) * step(h, 0.45), step(0.47, h) * step(h, 0.49)), 0.0);
	if (vinyl == 3.0) return vec2(1.0 - smoothstep(0.425, 0.432, h), 0.0);
	if (vinyl == 4.0) { float s = d + h * 0.42; return vec2(step(0.16, h) * max(max(step(0.02, s) * step(s, 0.17), step(0.19, s) * step(s, 0.235)), step(0.25, s) * step(s, 0.27)), 0.0); }
	vec2 q = side > 0.5 ? vec2(-(p.z - 0.12) * sign(n.x), p.y - size.y * 0.40) : vec2(p.x, -(p.z - 0.25)); if (side < 0.5 && (n.y < 0.5 || h < 0.8)) return vec2(0.0); float r = length(q); return vec2(1.0 - smoothstep(0.195, 0.20, r), digits(q / vec2(0.24, 0.20) + 0.5));
}

void fragment() {
	vec3 n = normalize(NORMAL), c = COLOR.rgb, glow = vec3(0.0); float nv = clamp(dot(n, VIEW), 0.0, 1.0), rough = v_info.x, metal = v_info.y, ao = COLOR.a, f0 = 0.04, k = v_kind;
	vec3 wn = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz), wv = normalize(CAMERA_POSITION_WORLD - v_world), r = reflect(-wv, wn); float blink = step(0.45, fract(TIME * 1.35));
	bool lens = k >= 5.0 && k <= 7.0 && v_info.x > 0.55; vec3 skin = k > 16.5 || lens ? texture(tex_skin, vec3(fract(UV.x), UV.y, floor(UV.x))).rgb : vec3(1.0); float part = 1.0;
	if (k > 18.5) { c = pow(skin, vec3(2.2)); if (k > 19.5) k = 2.0; else { k = 0.0; if (metal > 0.5) c = c * 0.7 + 0.12; } }
	else if (k > 16.5) { part = smoothstep(0.35, 0.65, skin.g); float sh = pow(skin.r, 2.2); if (part < 0.5) { c = vec3(sh * 0.62); metal = skin.b; rough = mix(0.55, 0.12, skin.b); f0 = 0.04; k = 0.0; if (skin.b > 0.5) c = vec3(0.35 + 0.6 * sh); } else { c *= sh; k -= 16.0; } }
	else if (lens && v_info.x < 0.65) { float l = skin.r; c *= 0.35 + 0.95 * l; part = l; }
	vec3 lit = pow(skin, vec3(2.2)); bool own = lens && v_info.x > 0.65; if (own) c = lit;
	if (k == 1.0 || k == 2.0) { // laque : teinte profonde, vernis, poussière au bas de caisse
		float keep = 1.0; if (k == 1.0) { c *= paint; if (vinyl > 0.5) { vec2 w = wrap(v_local, normalize(v_face)); c = mix(c, vinyl_tone, w.x); float dark = step(0.18, dot(vinyl_tone, vec3(0.3, 0.6, 0.1))); if (vinyl == 5.0) c = mix(c, vec3(0.9 - 0.89 * dark), w.x * w.y); keep = 1.0 - w.x; }
			if (finish == 1.0) { float g = h11(floor(dot(floor(v_local * 420.0), vec3(1.0, 57.0, 113.0)))) * (1.0 - smoothstep(0.3, 1.2, fwidth(v_local.z) * 420.0 + fwidth(v_local.y) * 420.0)); metal = 0.45 * keep; rough = 0.2; c *= 1.0 + (0.35 * g + 0.25) * keep; } else if (finish == 2.0) { c = mix(c, c.gbr * 1.25 + 0.02, pow(1.0 - nv, 1.6) * 0.75 * keep); metal = 0.3 * keep; rough = 0.12; } else if (finish == 3.0) rough = 0.58; }
		c *= mix(0.55, 0.92, nv); f0 = finish == 3.0 && k == 1.0 ? 0.035 : 0.055;
		float d = (1.0 - smoothstep(0.12, 0.85, v_local.y)) * (0.12 + 0.30 * h11(tag + 5.0)) * (1.0 - 0.7 * wet) * step(0.0, v_local.y); c = mix(c, vec3(0.17, 0.15, 0.125), d * 0.6); rough = mix(rough, 0.6, d);
	} else if (k == 16.0) { // carbone verni : armure sergée, visible de près
		vec2 q = (abs(v_face.y) > 0.6 ? v_local.xz : abs(v_face.x) > 0.6 ? v_local.zy : v_local.xy) * 90.0; float w = step(0.5, fract((floor(q.x) + floor(q.y)) * 0.25)), far = smoothstep(0.35, 1.0, fwidth(q.x) + fwidth(q.y)); c = vec3(0.012) + vec3(0.030, 0.032, 0.036) * mix(w, 0.45, far); f0 = 0.035;
	} else if (k == 4.0) { c = vec3(0.012, 0.016, 0.018); rough = 0.06; f0 = 0.05; }
	else if (own) { float v = dot(lit, vec3(0.4, 0.45, 0.15)); if (k == 5.0) glow = vec3(1.0, 0.93, 0.8) * lamps.z * (0.6 + 5.0 * v); else if (k == 6.0) glow = vec3(1.0, 0.045, 0.02) * (lamps.z * 0.5 + lamps.x * 3.2) * (0.35 + 1.3 * smoothstep(0.02, 0.5, lit.r)); else glow = vec3(1.0, 0.36, 0.03) * (lamps.y == 2.0 ? 1.0 : step(0.5, lamps.y * sign(v_local.x))) * blink * 4.0; c = min(lit * 1.5 + 0.015, vec3(0.85)); rough = 0.08; f0 = 0.05; }
	else if (k == 5.0) { glow = c * lamps.z * 6.0; c = v_info.x > 0.55 ? vec3(0.06 + 0.62 * part * part) : mix(c, vec3(0.8), 0.5); rough = 0.08; }
	else if (k == 6.0) { float rib = 0.72 + 0.28 * step(0.3, fract(v_local.x * 34.0)); glow = vec3(1.0, 0.045, 0.02) * (lamps.z * 0.55 + lamps.x * 3.4) * rib; c = vec3(0.24, 0.008, 0.008) * rib; rough = 0.1; f0 = 0.05; }
	else if (k == 7.0) { float on = lamps.y == 2.0 ? 1.0 : step(0.5, lamps.y * sign(v_local.x)); glow = vec3(1.0, 0.36, 0.03) * on * blink * 4.0; c = vec3(0.55, 0.19, 0.02); rough = 0.1; f0 = 0.05; }
	else if (k == 8.0) { float s = abs(fract(v_local.y * 31.0) - 0.5) * 2.0, v = smoothstep(0.86, 0.95, abs(fract(v_local.x * 5.5) - 0.5) * 2.0); c = mix(vec3(0.006), c, max(smoothstep(0.35, 0.65, s), v)); f0 = 0.04 * smoothstep(0.35, 0.65, s); rough = 0.35; }
	else if (k == 9.0) { c = plate(UV); rough = 0.4; glow = c * lamps.z * 0.10; }
	else if (k == 11.0) glow = c * lamps.w * step(0.5, fract(TIME * 3.1)) * 7.0;
	else if (k == 12.0) glow = c * lamps.w * step(fract(TIME * 3.1), 0.5) * 7.0;
	else if (k == 13.0) glow = c * mix(0.3, 2.2, night);
	else if (k == 15.0) { // ligne et destination en diodes
		vec2 q = vec2((0.96 - UV.x) / 0.92 * 13.0, (0.86 - UV.y) / 0.72 * 5.0); c = vec3(0.008); if (q.x >= 0.0 && q.x < 13.0 && q.y >= 0.0 && q.y < 5.0) { int cell = int(q.x), col = int(fract(q.x) * 4.0), row = int(q.y); if (col < 3 && cell != 2 && cell != 3) { float h = h11(tag * 1.9 + float(cell) * 7.7); int g = cell < 2 ? int(h * 9.99) : 10 + int(h * 19.99); if ((FONT[g] >> (14 - row * 3 - col) & 1) == 1) glow = vec3(1.0, 0.42, 0.05) * mix(1.6, 2.4, night); } }
	}
	else if (k == 14.0) { float a = abs(v_local.x); if (UV.y > 0.30 && UV.y < 0.70) { float g = max(smoothstep(0.80, 0.9, abs(fract(a * 22.0 + 0.5) - 0.5) * 2.0), step(0.80, fract(UV.x * 44.0 + a * 5.0)) * step(0.03, a)); c *= 1.0 - 0.75 * g; } rough = mix(rough, 0.35, wet * 0.6); }
	if (k == 0.0 || k == 10.0) rough = mix(rough, rough * 0.6, wet * step(k, 0.5));
	// Reflets : la part cachée par les immeubles est retirée au ciel et rendue par la ville.
	float gloss = 1.0 - smoothstep(0.35, 0.7, rough); vec4 t = city(r, v_world, rough, night); t.w *= gloss; float fr = f0 + (1.0 - f0) * pow(1.0 - nv, 5.0) * (1.0 - rough);
	vec3 seen = t.rgb * t.w * mix(vec3(fr), c, metal) * ao;
	ALBEDO = to_srgb(min(c * mix(1.0, 1.0 - t.w * 0.9, metal), vec3(0.92))); METALLIC = metal; ROUGHNESS = clamp(rough, 0.05, 1.0); SPECULAR = sqrt(f0 / 0.16) * (1.0 - t.w * 0.95 * (1.0 - metal)); AO = ao; AO_LIGHT_AFFECT = 0.35;
	vec3 shine, lamp = street_light(v_world, wn, wv, max(rough, 0.12), night, shine);
	EMISSION = to_srgb(glow + seen + c * (1.0 - metal) * lamp * ao + shine * mix(vec3(1.0), c * 12.0, metal));
}
