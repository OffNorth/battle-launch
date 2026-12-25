shader_type sky;
#include "res://game/shaders/color.gdshaderinc"
// Ciel : dégradé, halo et disque du soleil, nuages éclairés, étoiles. La passe « cubemap » (reflets et lumière ambiante) reçoit en plus
// une ligne d'immeubles et le sol, pour que vitres et carrosseries reflètent une ville et pas un horizon vide.
// `drift` est global : les nuages avancent sans relancer le calcul des reflets.
global uniform vec2 drift;
uniform vec3 zenith = vec3(0.10, 0.24, 0.55);
uniform vec3 horizon = vec3(0.55, 0.68, 0.80);
uniform vec3 sun_color = vec3(1.0, 0.93, 0.82);
uniform vec3 to_sun = vec3(0.3, 0.8, 0.5);
uniform vec3 street = vec3(0.16, 0.16, 0.16);
uniform float cover = 0.35;
uniform float stars = 0.0;
uniform float disc = 1.0;
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;

float field(vec2 p) { return texture(noise, p * 0.05).r * 0.52 + texture(noise, p * 0.13 + 0.31).r * 0.28 + texture(noise, p * 0.37 + 0.7).r * 0.13 + texture(noise, p * 0.9 + 0.2).r * 0.07; }
float h1(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }

void sky() {
	vec3 d = EYEDIR; float y = max(d.y, 0.0), s = max(dot(d, to_sun), 0.0);
	vec3 c = mix(horizon, zenith, 1.0 - exp(-y * 3.6));
	c += sun_color * (pow(s, 6.0) * 0.10 + pow(s, 64.0) * 0.22) * disc;
	if (stars > 0.01 && !AT_CUBEMAP_PASS) { vec2 g = vec2(atan(d.x, d.z) * 210.0, d.y * 330.0), i = floor(g); float r = h1(i), m = h1(i + 3.0); c += step(0.993, r) * smoothstep(0.42, 0.0, length(fract(g) - 0.5)) * stars * (0.15 + 0.85 * m * m * m) * smoothstep(0.05, 0.3, y); }
	c += sun_color * (smoothstep(0.99988, 0.99995, s) * 16.0 + pow(s, 900.0) * 0.9) * disc * float(!AT_CUBEMAP_PASS);
	if (d.y > 0.015) {
		vec2 p = d.xz / (d.y + 0.09) * 1.25 + drift; float n = field(p), edge = mix(0.70, 0.30, cover), a = smoothstep(edge, edge + 0.20, n);
		float lit = clamp((n - field(p + to_sun.xz * 0.35)) * 3.2 + 0.62, 0.0, 1.0);
		vec3 k = mix(horizon * 0.62 + zenith * 0.12, horizon * 0.75 + sun_color * 0.62, lit * (1.0 - cover * 0.55)) * mix(1.0, 0.72, a * a);
		k += sun_color * pow(s, 24.0) * (1.0 - a) * 0.6 * disc;
		c = mix(c, k, a * smoothstep(0.015, 0.16, d.y) * 0.94);
	}
	if (AT_CUBEMAP_PASS) {
		float a = atan(d.x, d.z) * 7.0, i = floor(a), f = fract(a), tall = 0.05 + 0.11 * pow(h1(vec2(i, 1.0)), 2.2); // plus haut, une tour isolée faisait une tache noire sur la route mouillée
		if (d.y < tall && d.y > -0.02) { float side = 0.45 + 0.55 * clamp(dot(normalize(vec3(-d.x, 0.0, -d.z)), to_sun) * 0.8 + 0.4, 0.0, 1.0), win = step(0.35, fract(f * 5.0)) * step(0.4, fract(d.y * 38.0)); c = mix(vec3(0.42, 0.39, 0.35), vec3(0.30, 0.34, 0.38), h1(vec2(i, 5.0))) * (street * 1.6 + sun_color * 0.25 * disc) * side * (1.0 - 0.55 * win); }
		else if (d.y <= -0.02) c = street;
	} else if (d.y < 0.0) c = mix(horizon, street, smoothstep(0.0, -0.25, d.y));
	COLOR = to_srgb(c);
}
