shader_type spatial;
#include "res://game/shaders/color.gdshaderinc"
#include "res://game/shaders/street.gdshaderinc"
render_mode cull_disabled, specular_schlick_ggx;
// Habitants réalistes : une personne = un maillage, un seul matériau pour tout le monde.
// COLOR = teinte / 2 (rgb, codée sRGB) + occlusion (a) ; CUSTOM0.x = couche + 64 × zone + 1024 × flottement + 32768 × motif ; CUSTOM1 = place au repos (tissu) ou couleur des cheveux (peau).
global uniform float wet;
global uniform float night;
uniform sampler2DArray tex_color : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2DArray tex_cloth : hint_default_white, filter_linear_mipmap, repeat_disable;
varying flat vec3 v_info;
varying vec3 v_rest;
varying vec3 v_world;

void vertex() {
	float c = CUSTOM0.x, m = floor(c / 32768.0); c -= m * 32768.0; float s = floor(c / 1024.0); c -= s * 1024.0; float z = floor(c / 64.0);
	v_info = vec3(c - z * 64.0, z, m); v_rest = CUSTOM1.xyz;
	COLOR.rgb = pow(COLOR.rgb, vec3(2.2)) * 2.0;
	if (s > 0.5) { vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; float a = TIME * 2.3 + w.x * 0.8 + w.z * 0.6; VERTEX += vec3(sin(a) + 0.5 * sin(a * 2.7), 0.0, cos(a * 0.83)) * s / 31.0 * 0.011; }
	v_world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

vec3 bump(vec3 n, vec3 p, vec2 uv, vec2 t) {
	vec3 a = dFdx(p), b = dFdy(p); vec2 u = dFdx(uv), v = dFdy(uv);
	vec3 bp = cross(b, n), ap = cross(n, a);
	vec3 tx = bp * u.x + ap * v.x, ty = bp * u.y + ap * v.y;
	float k = inversesqrt(max(max(dot(tx, tx), dot(ty, ty)), 1e-20));
	return normalize(n * sqrt(max(1.0 - dot(t, t), 0.04)) + (tx * t.x - ty * t.y) * k);
}
float line(float x, float w) { float d = abs(x), e = fwidth(x); return 1.0 - smoothstep(w - e, w + e, d); }

#include "res://game/shaders/tattoo.gdshaderinc"
#include "res://game/shaders/camo.gdshaderinc"

void fragment() {
	float layer = v_info.x, zone = v_info.y, deco = v_info.z;
	vec3 tint = COLOR.rgb, c = tint, n = normalize(NORMAL); float ao = COLOR.a, rough = 0.85, spec = 0.35, metal = 0.0;
	vec4 t = layer < 62.0 ? texture(tex_color, vec3(UV, layer)) : vec4(1.0); t.rgb = to_lin(t.rgb);
	if (zone < 0.5) { // peau
		vec3 m = layer > 41.5 ? vec3(0.0) : to_lin(texture(tex_color, vec3(UV, 41.0)).rgb); // ni sourcils ni barbe sur une peau non humaine
		 c = t.rgb * tint; vec3 hair = v_rest;
		float g = dot(t.rgb, vec3(0.3, 0.6, 0.1)); vec2 h = vec2(dFdx(g), dFdy(g));
		if (deco > 15.5) { c = mix(c, vec3(0.012, 0.022, 0.03), tattoo(v_rest, floor(deco / 16.0 + 0.1)) * 0.82); rough = 0.52; spec = 0.4; } else {
		c = mix(c, hair * 0.7 * (0.6 + g), clamp(m.r * 1.15, 0.0, 0.92)); c = mix(c, hair * 0.8, m.g * deco / 15.0 * 0.95); c = mix(c, hair * 0.6, m.b * 0.92);
		rough = mix(0.52, 0.8, max(m.g * deco / 15.0, m.b)); spec = 0.4; }
		BACKLIGHT = vec3(0.11, 0.035, 0.02) * (0.4 + c);
	} else if (zone > 5.5 && zone < 6.5) { // cheveux
		if (t.g < 0.42) discard;
		c = tint * t.r * 2.4; rough = 0.5; spec = 0.45; ao *= 0.55 + 0.6 * t.r; BACKLIGHT = c * 0.35;
	} else if (zone > 4.5 && zone < 5.5) { c = t.rgb * 0.92; rough = 0.08; spec = 0.6; ao = 0.8; } // yeux
	else if (zone > 8.5 && zone < 9.5) { rough = 0.16; spec = 0.6; } // verre et plastique noirs
	else if (zone > 9.5) { rough = 0.3; metal = 1.0; } // insigne
	else {
		if (zone < 2.5 || zone > 3.5) c = tint * (layer < 62.0 ? t.rgb * 4.0 : vec3(1.0)); else c = t.rgb;
		float relief = layer < 28.5 ? layer - 18.0 : layer < 41.5 ? -1.0 : layer < 43.5 ? layer - 31.0 : layer > 46.5 && layer < 47.5 ? 14.0 : layer > 47.5 && layer < 48.5 ? 15.0 : layer > 48.5 && layer < 49.5 ? 13.0 : -1.0;
		if (relief > -0.5) { vec3 k = texture(tex_cloth, vec3(UV, relief)).rgb; n = bump(n, VERTEX, UV, (k.xy * 2.0 - 1.0) * 1.15); ao *= mix(1.0, k.b, 0.8); }
		if (deco > 7.5 && (zone < 2.5 || zone > 6.5)) { c = camo(v_rest, deco) * (layer < 62.0 ? min(dot(t.rgb, vec3(1.333)), 1.4) : 1.0); rough = 0.92; spec = 0.2; }
		if (layer > 42.5 && layer < 46.5 && layer != 44.0) { float g = dot(t.rgb, vec3(0.3, 0.6, 0.1)); rough = 0.42; spec = 0.6; metal = layer < 43.5 ? 0.55 : 0.35 * step(0.02, g); } // plaques de métal
		vec3 r = v_rest; float shade = dot(t.rgb, vec3(1.333)); float front = smoothstep(0.02, -0.02, r.z);
		if (zone < 2.5) {
			if (deco > 0.5 && deco < 1.5) { // gilet de sécurité
				float in_ = step(abs(r.x), 0.185) * step(1.02, r.y) * step(r.y, 1.52); in_ *= 1.0 - front * step(abs(r.x), max(0.0, (r.y - 1.26) * 0.32) + 0.004);
				float band = max(line(r.y - 1.12, 0.024), max(line(r.y - 1.24, 0.024), line(abs(r.x) - 0.115, 0.022) * step(1.24, r.y)));
				c = mix(c, mix(vec3(0.95, 0.30, 0.02), vec3(0.62, 0.64, 0.66), band) * min(shade, 1.3), in_); rough = mix(rough, 0.45, band * in_);
			} else if (deco > 1.5 && deco < 2.5) { // tablier
				float w = r.y > 1.12 ? 0.13 : 0.19; float in_ = front * step(abs(r.x), w) * step(r.y, 1.32) * step(0.58, r.y); float strap = line(r.y - 1.05, 0.012) + front * line(abs(r.x) - 0.115, 0.012) * step(1.3, r.y);
				c = mix(c, vec3(0.045, 0.075, 0.115) * min(shade, 1.3), clamp(in_ + strap, 0.0, 1.0));
			} else if (deco > 2.5 && deco < 3.5) { if (zone < 1.5) c = mix(c, vec3(0.72, 0.71, 0.68) * shade, smoothstep(-0.1, 0.1, sin(r.y * 130.0))); } // marinière
			else if (deco > 3.5 && deco < 4.5) { // soleil sur la baie, imprimé sur la poitrine
				vec2 q = r.xy - vec2(0.0, 1.27); float e = fwidth(q.y) + 1e-4, disc = 1.0 - smoothstep(0.062 - e, 0.062 + e, length(q)), sea = smoothstep(-e, e, sin((q.y + 0.004 * sin(q.x * 85.0)) * 330.0)); disc *= q.y > 0.0 ? 1.0 : sea;
				vec3 ink = dot(tint, vec3(0.3, 0.6, 0.1)) > 0.3 ? vec3(0.62, 0.13, 0.04) : vec3(0.80, 0.56, 0.24); if (zone < 1.5) c = mix(c, ink * min(shade, 1.2), disc * front * 0.88);
			}
			else if (deco > 4.5 && deco < 5.5) { if (zone < 1.5) c = mix(c, vec3(0.70, 0.68, 0.64) * shade, step(1.24, r.y) * step(r.y, 1.36)); } // bande claire
			else if (deco > 5.5 && deco < 6.5) { // uniforme : ceinture, insigne, galons
				c = mix(c, vec3(0.012), line(r.y - 1.02, 0.024)); float badge = front * (1.0 - smoothstep(0.020, 0.023, length((r.xy - vec2(-0.085, 1.33)) * vec2(1.0, 0.8)))); c = mix(c, vec3(0.80, 0.55, 0.18), badge); metal = badge; rough = mix(rough, 0.3, badge);
				c = mix(c, vec3(0.62, 0.46, 0.12) * shade, line(abs(r.x) - 0.235, 0.016) * step(1.3, r.y) * step(r.y, 1.5));
			} else if (deco > 6.5 && deco < 7.5) { if (zone < 1.5) { float a = line(fract(r.x * 14.0) - 0.5, 0.22), b = line(fract(r.y * 14.0) - 0.5, 0.22); c *= 1.0 - 0.38 * a - 0.38 * b; c = mix(c, vec3(0.55, 0.52, 0.46) * shade, line(fract(r.x * 14.0) - 0.02, 0.045) * 0.6 + line(fract(r.y * 14.0) - 0.02, 0.045) * 0.6 * (1.0 - line(fract(r.x * 14.0) - 0.02, 0.045))); } } // carreaux
		}
		if (zone > 3.5 && zone < 4.5) { rough = 0.55; spec = 0.45; } if (zone > 6.5 && zone < 7.5) rough = 0.7;
	}
	float w = wet * (zone < 0.5 ? 0.35 : 0.8); c *= 1.0 - 0.35 * w * step(0.5, zone); rough = mix(rough, rough * 0.6, w);
	c *= mix(1.0, ao, 0.35);
	NORMAL = n; ALBEDO = to_srgb(min(c, vec3(0.9))); ROUGHNESS = rough; METALLIC = metal; SPECULAR = spec; AO = ao; AO_LIGHT_AFFECT = 0.3;
	// Lampadaires : sans eux, les gens restaient noirs sur un trottoir éclairé.
	if (night > 0.02) { vec3 gloss, wn = normalize((INV_VIEW_MATRIX * vec4(n, 0.0)).xyz), lamp = street_light(v_world, wn, normalize(CAMERA_POSITION_WORLD - v_world), max(rough, 0.25), night, gloss); EMISSION = to_srgb(c * lamp * ao + gloss * spec); }
}
