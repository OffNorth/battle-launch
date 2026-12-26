shader_type spatial;
#include "res://game/shaders/color.gdshaderinc"
#include "res://game/shaders/tattoo.gdshaderinc"
#include "res://game/shaders/camo.gdshaderinc"
render_mode cull_disabled, specular_disabled, diffuse_lambert;
// Habitants en qualité basse : mêmes corps et mêmes données de sommets que people.gdshader, une seule texture de 256 points par matière, sans relief ni reflet.
global uniform float night;
uniform sampler2DArray tex_color : source_color, filter_linear_mipmap, repeat_disable;
varying flat vec3 v_info;
varying vec3 v_rest;

void vertex() {
	float c = CUSTOM0.x, m = floor(c / 32768.0); c -= m * 32768.0; c -= floor(c / 1024.0) * 1024.0; float z = floor(c / 64.0);
	v_info = vec3(c - z * 64.0, z, m); v_rest = CUSTOM1.xyz; COLOR.rgb = pow(COLOR.rgb, vec3(2.2)) * 2.0;
}
float band(float x, float w) { return step(abs(x), w); }
void fragment() {
	float layer = v_info.x, zone = v_info.y, deco = v_info.z; vec3 tint = COLOR.rgb, c = tint; vec4 t = layer < 62.0 ? texture(tex_color, vec3(UV, layer)) : vec4(1.0); t.rgb = to_lin(t.rgb);
	if (zone < 0.5) {
		c = t.rgb * tint; if (deco > 15.5) c = mix(c, vec3(0.012, 0.022, 0.03), tattoo(v_rest, floor(deco / 16.0 + 0.1)) * 0.82);
		else if (layer < 41.5) { vec3 m = to_lin(texture(tex_color, vec3(UV, 41.0)).rgb), hair = v_rest; float g = dot(t.rgb, vec3(0.3, 0.6, 0.1)); c = mix(c, hair * 0.7 * (0.6 + g), clamp(m.r * 1.15, 0.0, 0.92)); c = mix(c, hair * 0.8, m.g * deco / 15.0 * 0.95); c = mix(c, hair * 0.6, m.b * 0.92); }
	} else if (zone > 5.5 && zone < 6.5) { if (t.g < 0.2) discard; c = tint * t.r * 2.4 * (0.55 + 0.45 * COLOR.a); }
	else if (zone > 4.5 && zone < 5.5) c = t.rgb * 0.92; else if (zone > 8.5) c = tint; else if (zone > 2.5 && zone < 3.5) c = layer < 62.0 ? t.rgb : tint;
	else if (zone < 2.5 || zone > 3.5) {
		c = tint * (layer < 62.0 ? t.rgb * 4.0 : vec3(1.0)); vec3 r = v_rest; float s = dot(t.rgb, vec3(1.333)), front = step(r.z, 0.0);
		if (deco > 7.5 && (zone < 2.5 || zone > 6.5)) c = camo(r, deco) * (layer < 62.0 ? s : 1.0);
		if (zone < 1.5) {
			if (deco == 1.0) c = mix(c, mix(vec3(0.95, 0.30, 0.02), vec3(0.62), max(band(r.y - 1.12, 0.024), band(r.y - 1.24, 0.024))), step(abs(r.x), 0.185) * step(1.02, r.y) * step(r.y, 1.52));
			else if (deco == 3.0) c = mix(c, vec3(0.7) * s, step(0.0, sin(r.y * 130.0))); else if (deco == 4.0) c = mix(c, vec3(0.80, 0.50, 0.2), step(length(r.xy - vec2(0.0, 1.27)), 0.062) * front); else if (deco == 5.0) c = mix(c, vec3(0.68) * s, step(1.24, r.y) * step(r.y, 1.36)); else if (deco == 7.0) c *= 1.0 - 0.35 * band(fract(r.x * 14.0) - 0.5, 0.22) - 0.35 * band(fract(r.y * 14.0) - 0.5, 0.22);
			else if (deco == 6.0) c = mix(c, vec3(0.80, 0.55, 0.18), front * step(length((r.xy - vec2(-0.085, 1.33)) * vec2(1.0, 0.8)), 0.022));
		}
		if (deco == 2.0) c = mix(c, vec3(0.045, 0.075, 0.115), front * step(abs(r.x), r.y > 1.12 ? 0.13 : 0.19) * step(r.y, 1.32) * step(0.58, r.y));
	}
	c *= mix(0.55, 1.0, COLOR.a); ALBEDO = to_srgb(min(c, vec3(0.9))); ROUGHNESS = 1.0; EMISSION = ALBEDO * night * 0.05;
}
