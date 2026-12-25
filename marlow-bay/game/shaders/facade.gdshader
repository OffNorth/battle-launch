shader_type spatial;
#include "res://game/shaders/color.gdshaderinc"
#include "res://game/shaders/street.gdshaderinc"
// Façades. Le retrait des fenêtres, les châssis, les pièces derrière les vitres et les ombres d'embrasure sont calculés par pixel :
// du vrai relief (il glisse quand on se déplace) sans un triangle de plus.
// COLOR = teinte du mur (rgb) + occlusion ; CUSTOM0.x = couche du mur + 32 × (style + 8 si vitrine au rez-de-chaussée) + 512 × graine + 131072 si châssis foncés ;
// UV = mètres (droite, haut) ; UV2 = largeur et hauteur du mur.
global uniform float wet;
global uniform float night;
global uniform vec3 sun_dir;
uniform sampler2DArray tex_color : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray tex_relief : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;
uniform float tile[32];
uniform float rooms = 1.0; // 0 : vitres simples (réglage Medium)
const float FLOOR = 3.5;
varying flat vec4 v_data;
varying flat vec2 v_wall;
varying vec3 v_world;
varying vec3 v_nor;
varying float v_sun;

void vertex() {
	float m = CUSTOM0.x, a = floor(m / 131072.0); m -= a * 131072.0; float b = floor(m / 512.0); m -= b * 512.0; float c = floor(m / 32.0); v_data = vec4(m - c * 32.0, c, b, a * 255.0); v_wall = UV2;
	COLOR.rgb = mix(COLOR.rgb / 12.92, pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4)), step(0.04045, COLOR.rgb));
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; v_nor = (MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz;
}
float hash(vec3 p) { p = fract(p * vec3(0.1031, 0.1030, 0.0973)); p += dot(p, p.yzx + 33.33); return fract((p.x + p.y) * p.z); }
float inside(vec2 p, vec4 r, vec2 w) { vec2 a = clamp((p - r.xy) / w + 0.5, 0.0, 1.0), b = clamp((r.zw - p) / w + 0.5, 0.0, 1.0); return a.x * a.y * b.x * b.y; }
float band(float x, float c, float h, float w) { return clamp((h - abs(x - c)) / w + 0.5, 0.0, 1.0); }

// Pièce derrière la vitre : on prolonge le regard jusqu'au mur touché.
vec3 room(vec2 q, vec3 dir, float bay, float seed, vec2 cell) {
	float deep = 4.0 + 3.0 * hash(vec3(cell, seed + 3.0));
	vec3 far = vec3(dir.x > 0.0 ? bay - 0.04 : 0.04, dir.y > 0.0 ? 3.1 : 0.0, deep), ro = vec3(q, 0.0), t3 = (far - ro) / (dir + vec3(1e-4) * sign(dir)); 
	float t = min(min(t3.x, t3.y), t3.z); vec3 h = ro + dir * t; float a = hash(vec3(cell, seed + 7.0)), b = hash(vec3(cell, seed + 11.0));
	vec3 paint = mix(mix(vec3(0.62, 0.55, 0.44), vec3(0.50, 0.57, 0.58), step(0.4, a)), vec3(0.62, 0.62, 0.60), step(0.7, a)), c;
	if (t == t3.y) { // sol en bois ou plafond avec une rampe lumineuse
		c = dir.y > 0.0 ? mix(vec3(0.7), vec3(2.6), step(abs(h.x - bay * 0.5), 0.16) * step(fract(h.z * 0.5), 0.7)) : mix(vec3(0.23, 0.14, 0.08), vec3(0.17, 0.18, 0.19), step(0.5, b)) * (0.85 + 0.3 * step(0.5, fract(h.x * 4.0)));
	} else if (t == t3.z) { // mur du fond : cadre, étagère, meuble bas
		c = paint * 0.85; vec2 p = vec2(h.x / bay, h.y); float shelf = step(0.55, b);
		c = mix(c, mix(vec3(0.12, 0.2, 0.26), vec3(0.45, 0.2, 0.12), a), (1.0 - shelf) * step(abs(p.x - 0.5), 0.17) * step(abs(p.y - 1.75), 0.34));
		vec2 s = floor(vec2(p.x * 22.0, p.y * 3.0)); vec3 book = vec3(hash(vec3(s, seed)), hash(vec3(s, seed + 1.0)), hash(vec3(s, seed + 2.0))) * 0.5 + 0.06;
		c = mix(c, mix(vec3(0.16, 0.1, 0.06), book, step(0.12, fract(p.y * 3.0))), shelf * step(0.2, p.x) * step(p.x, 0.8) * step(p.y, 2.0));
		c = mix(c, vec3(0.14, 0.1, 0.08), step(p.y, 0.8) * step(0.12, p.x) * step(p.x, 0.62) * (1.0 - shelf));
	} else { c = paint; c = mix(c, vec3(0.2, 0.13, 0.08), step(abs(h.z - 2.2), 0.45) * step(h.y, 2.1) * step(0.5, a)); }
	return c * (0.55 + 0.45 * h.y / 3.1) * (1.0 - 0.45 * h.z / deep);
}

void fragment() {
	float layer = v_data.x, seed = v_data.z, shop = step(7.5, v_data.y), style = v_data.y - 8.0 * shop;
	vec3 n = normalize(v_nor), right = cross(vec3(0.0, 1.0, 0.0), n), eye = normalize(CAMERA_POSITION_WORLD - v_world);
	vec3 e = vec3(dot(eye, right), eye.y, max(dot(eye, n), 0.03)), s = vec3(dot(sun_dir, right), sun_dir.y, dot(sun_dir, n));
	// Styles 4 à 6 : une seule vitre posée sur un mur (fenêtre, vitrine, porte vitrée) ; COLOR est alors la couleur du châssis.
	float plain = step(3.5, style), wide = plain * step(4.5, style), leaf = step(5.5, style);
	float cols = max(floor(v_wall.x / FLOOR + 0.5), 1.0), bay = v_wall.x / cols, rows = max(floor(v_wall.y / FLOOR + 0.2), 1.0), fh = min(FLOOR, v_wall.y / rows); if (plain > 0.5) { cols = 1.0; rows = 1.0; bay = v_wall.x; fh = v_wall.y; }
	vec2 cell = floor(UV / vec2(bay, fh)) * (1.0 - plain), p = UV - cell * vec2(bay, fh), w = max(fwidth(UV), vec2(0.004)); float curtain = step(1.5, style) * step(style, 2.5), low = shop * step(cell.y, 0.5);
	vec4 r = mix(vec4(bay * 0.5 - 1.05, 0.9, bay * 0.5 + 1.05, 2.85), vec4(0.06, 0.62, bay - 0.06, 3.42), curtain); r = mix(r, vec4(0.22, 0.42, bay - 0.22, 2.95), low); r.w = min(r.w, fh - 0.3); r = mix(r, vec4(0.05, 0.05, bay - 0.05, fh - 0.05), plain); low = max(low, wide);
	float any = max(plain, step(cell.y, rows - 0.5) * step(0.0, cell.y)), deep = mix(mix(0.17, 0.05, curtain), 0.05, plain), dress = any * (1.0 - curtain) * (1.0 - plain);

	// Part de fenêtre dans ce pixel, connue d'abord : on ne calcule ni le mur caché par une vitre, ni la pièce derrière un mur plein.
	// De très loin les fenêtres sont plus fines qu'un pixel : on passe à leur moyenne.
	float open = any * inside(p, r, w), blur = smoothstep(0.7, 2.2, max(w.x, w.y)), mean = (r.z - r.x) * (r.w - r.y) / (bay * fh); open = mix(open, any * mean, blur);

	// Mur : matière scannée, joints, encadrement, coulures.
	vec2 uv = vec2(UV.x, -UV.y) / tile[int(layer)], ux = dFdx(uv), uy = dFdy(uv), sv = vec2(UV.x * 0.31 + seed * 0.21, UV.y * 0.022), sx = dFdx(sv), sy = dFdy(sv); vec3 c = vec3(1.0), rel = vec3(0.5); float streak = 0.0;
	if (open < 1.0) { c = to_lin(textureGrad(tex_color, vec3(uv, layer), ux, uy).rgb) * 4.0; rel = textureGrad(tex_relief, vec3(uv, layer), ux, uy).rgb; streak = lin1(textureGrad(tex_color, vec3(sv, 4.0), sx, sy).g) * 4.0; }
	float macro = lin1(texture(tex_color, vec3(UV * 0.043 + seed * 0.37, 4.0)).g) * 4.0;
	vec3 wall = COLOR.rgb * c * mix(0.85, macro * 0.85, 0.35); float rough = rel.b; vec2 t = rel.xy * 2.0 - 1.0; float joint = 0.0;
	if (style < 0.5) joint = max(band(p.y, 0.0, 0.012, w.y), max(band(p.x, 0.0, 0.012, w.x), band(p.x, bay, 0.012, w.x)));
	vec4 frame_r = r + vec4(-0.13, -0.02, 0.13, 0.16); float trim = dress * step(0.5, style) * inside(p, frame_r, w), sill = dress * inside(p, vec4(r.x - 0.16, r.y - 0.1, r.z + 0.16, r.y), w);
	float under = dress * step(p.y, r.y - 0.1) * smoothstep(1.1, 0.0, r.y - 0.1 - p.y) * step(r.x - 0.1, p.x) * step(p.x, r.z + 0.1);
	vec3 stone = mix(vec3(0.56, 0.53, 0.47), COLOR.rgb, 0.35) * mix(1.0, macro, 0.5); wall = mix(wall, stone, max(trim, sill)); t *= 1.0 - max(trim, sill) * 0.8;
	float grime = (1.0 - plain) * (under * smoothstep(0.85, 1.3, streak) * 0.42 + smoothstep(1.6, 0.0, v_wall.y - UV.y) * smoothstep(0.8, 1.25, streak) * 0.35 + smoothstep(1.4, 0.0, UV.y) * 0.3 * smoothstep(0.7, 1.2, macro));
	wall *= (1.0 - grime * vec3(0.9, 0.95, 1.0)) * (1.0 - joint * 0.6);
	float shade = 1.0;
	if (s.z > 0.0) shade = 1.0 - dress * step(p.y, r.y - 0.1) * step(r.x - 0.16, p.x) * step(p.x, r.z + 0.16) * step(r.y - 0.1 - p.y, 0.07 * s.y / max(s.z, 0.12)) * 0.85;

	// Regard prolongé jusqu'au plan de la vitre ; s'il sort du cadre, il touche l'embrasure.
	vec2 q = p - e.xy / e.z * deep; vec2 lim = vec2(e.x > 0.0 ? r.x : r.z, e.y > 0.0 ? r.y : r.w), k = (p - lim) / (e.xy + vec2(1e-5) * sign(e.xy)); float tr = min(k.x > 0.0 ? k.x : 99.0, k.y > 0.0 ? k.y : 99.0); bool reveal = tr * e.z < deep;
	vec3 hue = mix(vec3(0.62, 0.62, 0.60), vec3(0.035, 0.04, 0.045), step(100.0, v_data.w)); hue = mix(hue, COLOR.rgb, plain); vec3 frame_c = curtain > 0.5 ? vec3(0.045, 0.05, 0.055) : hue;
	vec3 wn = n + right * t.x + vec3(0.0, t.y, 0.0), col, nn, glow = vec3(0.0); float gr, ao = 1.0, sh = 1.0, metal = 0.0;
	if (open <= 0.0) { col = vec3(0.0); nn = n; gr = 0.5; } else if (reveal) {
		float d = tr * e.z; col = mix(COLOR.rgb, stone, step(0.5, style)) * 0.92; nn = k.x < k.y && k.x > 0.0 || k.y <= 0.0 ? right * sign(e.x) : vec3(0.0, sign(e.y), 0.0); gr = 0.75; ao = 1.0 - 0.5 * d / deep;
		vec2 at = p - e.xy * tr + s.xy / max(s.z, 0.02) * d; sh = s.z > 0.0 ? inside(at, r, vec2(0.02)) : 0.0;
	} else {
		float part = bay / max(1.0, floor(bay / mix(1.0, 1.7, wide * (1.0 - leaf)) + 0.5)), mid = plain > 0.5 ? max(band(mod(q.x + part * 0.5, part), part * 0.5, 0.028, w.x) * step(part * 0.5, q.x) * step(q.x, bay - part * 0.5), step(fh, 1.9) * step(1.0, fh) * band(q.y, fh * 0.52, 0.022, w.y)) : curtain > 0.5 ? band(q.x, bay * 0.5, 0.025, w.x) : max(band(q.x, bay * 0.5, 0.03, w.x), (1.0 - low) * band(q.y, r.y + (r.w - r.y) * 0.68, 0.025, w.y));
		float edge = 1.0 - inside(q, r + vec4(0.06, 0.06, -0.06, -0.06), w), fr = max(edge, mid); float half_ = step(bay * 0.5, q.x), id = hash(vec3(cell, seed)), id2 = hash(vec3(cell, seed + 5.0));
		vec3 g = vec3(0.02, 0.026, 0.028), dir = -vec3(e.xy, -e.z); float lit = step(id, 0.42);
		if (rooms > 0.5) { g = room(q + vec2(0.0, plain * clamp(3.0 - fh, 0.02, 0.9) * (1.0 - wide)), dir, bay, seed, cell); } else g = vec3(0.4, 0.34, 0.26);
		// Rideaux et stores.
		float drop = r.w - (r.w - r.y) * (0.25 + 0.75 * fract(id2 * 7.0)), blind = (1.0 - low) * step(id2, 0.3) * step(drop, q.y), fold = 0.75 + 0.25 * sin(q.x * 52.0 + sin(q.y * 3.0)), cloth = (1.0 - low) * step(0.3, id2) * step(id2, 0.62) * step((r.z - r.x) * 0.3, abs(q.x - bay * 0.5));
		vec3 stuff = mix(vec3(0.55, 0.52, 0.46), vec3(0.5, 0.38, 0.3), step(0.5, id)); g = mix(g, stuff * (0.8 + 0.2 * step(0.35, fract(q.y * 18.0))), blind); g = mix(g, stuff * fold, cloth);
		vec3 lamp = mix(vec3(1.0, 0.72, 0.42), vec3(0.86, 0.93, 1.0), step(0.75, hash(vec3(cell, seed + 9.0)))); float day = 1.0 - night;
		col = mix(g * 0.12 * max(blind, cloth), frame_c, fr); if (leaf > 0.5) { float kick = step(q.y, 0.26); fr = max(fr, kick); col = mix(col, frame_c, kick); float bar = step(abs(abs(q.x - bay * 0.5) - 0.11), 0.016) * step(0.8, q.y) * step(q.y, 1.5); col = mix(col, vec3(0.6), bar); fr = max(fr, bar); } glow = g * (1.0 - fr) * (0.055 * day + lamp * night * (lit * (0.9 + 0.9 * id2) + (1.0 - lit) * 0.012) + low * lamp * mix(0.12, 0.9, night));
		gr = mix(mix(0.045, 0.11, fract(id2 * 13.0)), 0.42, fr);
		// Chaque vitre est posée un peu différemment : les reflets se cassent d'un carreau à l'autre.
		vec2 tilt = (vec2(hash(vec3(cell, half_ + seed)), hash(vec3(cell, half_ + seed + 2.0))) - 0.5) * 0.035; nn = n + right * tilt.x + vec3(0.0, tilt.y, 0.0); if (curtain > 0.5) metal = 0.35 * (1.0 - fr);
		col += metal * vec3(0.10, 0.14, 0.16); ao = 0.55 + 0.45 * smoothstep(0.0, 0.22, min(min(q.x - r.x, r.z - q.x), min(q.y - r.y, r.w - q.y)));
		vec2 at = q + s.xy / max(s.z, 0.02) * deep; sh = s.z > 0.0 ? inside(at, r, vec2(0.015)) : 0.0;
	}
	ALBEDO = to_srgb(mix(wall, col, open)); vec3 gloss, lamp = street_light(v_world, normalize(mix(wn, nn, open)), eye, 0.6, night, gloss); EMISSION = to_srgb(glow * open + mix(wall, col, open) * lamp); ROUGHNESS = clamp(mix(mix(rough, rough * 0.55, wet), gr, open), 0.045, 1.0); METALLIC = metal * open; SPECULAR = mix(0.5, 0.9, open);
	AO = COLOR.a * mix(1.0 - 0.25 * smoothstep(1.2, 0.0, UV.y), ao, open); AO_LIGHT_AFFECT = 0.0; v_sun = mix(shade, sh, open);
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(mix(wn, nn, open)), 0.0)).xyz);
}

void light() {
	float nl = clamp(dot(NORMAL, LIGHT), 0.0, 1.0), att = ATTENUATION * (LIGHT_IS_DIRECTIONAL ? v_sun : 1.0); vec3 h = normalize(LIGHT + VIEW); float nh = clamp(dot(NORMAL, h), 0.0, 1.0), lh = clamp(dot(LIGHT, h), 0.05, 1.0), a = max(ROUGHNESS * ROUGHNESS, 0.01), d = nh * nh * (a * a - 1.0) + 1.0;
	DIFFUSE_LIGHT += nl * att * LIGHT_COLOR / PI;
	SPECULAR_LIGHT += min(a * a / (PI * d * d) * 0.25 / (lh * lh * (ROUGHNESS + 0.5)), 24.0) * 0.05 * nl * att * LIGHT_COLOR;
}
