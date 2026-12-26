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
// Repère du quartier : x est, z nord, depuis son centre.
vec2 local(vec3 w) { return vec2(w.x - 1330.0, -w.z - 1934.0); }
float inside(vec2 p, vec2 a, vec2 b, float soft) { return smoothstep(-0.15, 0.15, min(p.x - a.x, b.x - p.x)) * smoothstep(-soft, soft, min(p.y - a.y, b.y - p.y)); }
float hash(vec2 p) { vec3 q = fract(vec3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
vec3 hue(float h) { return h < 0.3 ? vec3(1.0, 0.10, 0.42) : h < 0.6 ? vec3(0.06, 0.62, 1.0) : h < 0.78 ? vec3(0.42, 0.18, 1.0) : h < 0.9 ? vec3(0.08, 1.0, 0.55) : vec3(1.0, 0.45, 0.10); }
// Ce que la chaussée humide renvoie : le reflet du regard touche la façade d'en face, où brillent des enseignes.
vec3 mirror(vec2 p, vec3 see) {
	vec3 r = vec3(-see.x, see.y, see.z); float cx = p.x < -75.0 ? -100.5 : p.x < -25.0 ? -49.5 : p.x < 22.0 ? -2.0 : p.x < 70.0 ? 46.5 : p.x < 117.0 ? 93.5 : 141.0; bool avenue = p.y > -12.0 && p.y < 9.0;
	float a = avenue ? ((r.z > 0.0 ? 8.5 : -11.5) - p.y) / r.z : ((r.x > 0.0 ? cx + 5.5 : cx - 5.5) - p.x) / r.x; if (abs(avenue ? r.z : r.x) < 0.002 || a < 0.0 || a > 90.0) return vec3(0.0);
	float u = (avenue ? p.x + r.x * a : p.y + r.z * a) + 0.5 * sin(p.x * 1.9 + p.y * 1.3) + 0.35 * sin(p.y * 4.1 - p.x * 2.3), h = r.y * a + 0.8 * sin(p.x * 2.7 + p.y * 3.9), s = (avenue ? step(0.0, r.z) : 2.0 + step(0.0, r.x)) * 31.0, c = floor(u / 7.0), f = fract(u / 7.0), k = hash(vec2(c, s)), top = 6.0 + 16.0 * hash(vec2(c + 9.0, s));
	return hue(hash(vec2(c + 3.0, s))) * step(0.35, k) * pow(4.0 * f * (1.0 - f), 1.6) * smoothstep(0.5, 6.0, h) * smoothstep(top + 9.0, top - 6.0, h) * smoothstep(90.0, 30.0, a);
}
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
	vec3 see = normalize(CAMERA_POSITION_WORLD - v_world); vec2 at = local(v_world), in_at = at + vec2(see.x, -see.z) * 0.5; float low = step(v_world.y, 14.0);
	float market = inside(in_at, vec2(at.y > -20.0 ? 52.2 : at.y > -29.2 ? 52.1 + (at.y + 20.0) * 0.167 : 53.7, -51.0), vec2(88.2, -11.5), 1.2) * low, arcade = inside(in_at, vec2(3.4, -66.0), vec2(40.9, -15.0), 1.2) * low, hall = max(market, arcade); bool wall = abs(n.y) < 0.3, plain = kind > 1.5 && kind < 3.5;
	if (hall > 0.01) { // halls couverts : peinture sombre, liserés, plafond et sol éclairés jour et nuit
		vec3 tone = market > arcade ? vec3(1.0, 0.42, 0.14) : vec3(0.55, 0.20, 1.0), base = market > arcade ? vec3(0.055, 0.026, 0.02) : vec3(0.02, 0.013, 0.045), lit = vec3(0.0);
		if (wall && plain) { float rib = 0.75 + 0.25 * step(0.08, fract(m.x / 2.4)); base *= rib; vec2 q = vec2(fract(m.x / 7.2) * 7.2 - 3.6, m.y - 4.6); lit = tone * (smoothstep(0.09, 0.03, abs(m.y - 3.1)) + 0.6 * smoothstep(0.07, 0.02, abs(m.y - 0.35))); if (arcade > market) lit += vec3(0.06, 0.8, 1.0) * smoothstep(0.10, 0.03, abs(max(abs(q.x), abs(q.y)) - 0.8)); else lit += vec3(1.0, 0.55, 0.2) * smoothstep(0.10, 0.03, abs(length(q) - 0.75)); c = mix(c, base, hall); e *= 1.0 - hall; rough = 0.6; }
		else if (kind > 4.5) { if (arcade > market) { vec2 g = abs(fract(at / 2.4) - 0.5) * 2.4, w = fwidth(at) + 0.02; float line = max(smoothstep(w.x + 0.03, 0.0, 1.2 - g.x), smoothstep(w.y + 0.03, 0.0, 1.2 - g.y)); c *= 0.22; lit = mix(vec3(1.0, 0.12, 0.55), vec3(0.06, 0.6, 1.0), step(0.5, fract((at.x + at.y) / 9.6))) * line * 0.5; rough = 0.3; } else c *= vec3(0.62, 0.48, 0.40); }
		else if (n.y < -0.5 || (plain && !wall)) { vec2 g = fract(at / vec2(5.7, 5.7)); base *= 0.35 + 0.25 * step(0.03, min(g.x, g.y)); lit = tone * 0.006; c = mix(c, base, hall); }
		e += (lit * 1.5 + c * mix(tone, vec3(1.0), 0.45) * 0.9) * hall;
	} else if (wall && plain && m.y < 9.0) { // pieds d'immeubles nus : rideaux de fer, vitrines, liseré de néon
		float id = floor(m.x / 4.4), f = fract(m.x / 4.4), h = hash(vec2(id, floor(v_world.x * 0.03 + v_world.z * 0.05))); vec3 ink = hue(hash(vec2(id, 7.0 + h * 3.0))), run = hue(hash(floor(at / 45.0))); float px = max(fwidth(m.y), 0.004);
		if (m.y > 0.6 && m.y < 3.7) {
			float frame = smoothstep(0.03, 0.05, f) * smoothstep(0.97, 0.95, f); if (m.y > 3.05) { e += ink * frame * smoothstep(3.1, 3.2, m.y) * smoothstep(3.66, 3.56, m.y) * (0.6 + 0.4 * step(0.35, fract(f * 5.0 + h))) * mix(0.35, 1.5, night); c = ink * 0.06; }
			else if (h < 0.42) { float rib = mix(0.5 + 0.5 * sin(m.y * 42.0), 0.5, clamp(px * 14.0, 0.0, 1.0)); c = mix(vec3(0.045), vec3(0.09, 0.095, 0.105) * (0.6 + 0.6 * rib), frame); rough = 0.45; metal = 0.3 * frame; }
			else { float shelf = step(0.12, fract(m.y / 0.62)), item = step(0.3, hash(vec2(floor(f * 14.0) + id * 17.0, floor(m.y / 0.62)))); vec3 room = mix(vec3(1.0, 0.66, 0.36), mix(vec3(0.5, 0.8, 1.0), ink, 0.4), step(0.68, h)); c = mix(vec3(0.04), vec3(0.03, 0.04, 0.05), frame); e = room * frame * (0.35 + 0.5 * shelf * item * (0.4 + 0.6 * hash(vec2(floor(f * 14.0), id)))) * mix(0.10, 0.85, night); rough = 0.15; }
		}
		e += run * smoothstep(px + 0.05, 0.0, abs(m.y - 4.25)) * mix(0.5, 2.6, night);
	}
	if (kind > 4.5 && hall < 0.99 && n.y > 0.6) { // sol : plus sombre la nuit, humide, il renvoie les enseignes
		float pool = 0.55 + 0.45 * smoothstep(0.35, 0.7, hash(floor(at * 0.45)) * 0.35 + 0.65 * (0.5 + 0.5 * sin(at.x * 0.31 + sin(at.y * 0.23) * 2.0) * cos(at.y * 0.27 + at.x * 0.05))), open_ = (1.0 - hall) * night; c *= mix(1.0, 0.42, open_); rough = mix(rough, 0.3, open_ * pool);
		if (rich > 0.5) e += mirror(at, see) * open_ * pool * (0.02 + 0.62 * pow(1.0 - max(see.y, 0.0), 5.0)) * (0.7 + 0.3 * wet);
	}
	ALBEDO = to_srgb(min(c, vec3(0.9))); ROUGHNESS = rough; METALLIC = metal; SPECULAR = 0.4;
	vec3 lamp = vec3(0.0), gloss = vec3(0.0); if (rich > 0.5 && night > 0.02) lamp = street_light(v_world, n, normalize(CAMERA_POSITION_WORLD - v_world), rough, night, gloss);
	{ vec3 cool = mix(vec3(0.34, 0.62, 1.55), vec3(0.72, 0.42, 1.35), 0.5 + 0.5 * sin(at.x * 0.045)); lamp *= mix(cool, vec3(0.55), hall); gloss *= mix(cool, vec3(0.5), hall); }
	EMISSION = to_srgb(e + (v_glow * v_glow * (c * 1.1 + 0.012 + 0.05 * wet * step(4.5, kind)) + c * lamp) * night + gloss * 0.5);
}
