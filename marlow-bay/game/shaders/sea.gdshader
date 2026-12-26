shader_type spatial;
render_mode shadows_disabled, cull_disabled;
#include "res://game/shaders/color.gdshaderinc"
#include "res://game/shaders/street.gdshaderinc"
// Mer, lacs et rivière : trois trains de vagues qui se croisent, fond visible près du bord, écume sur la rive, ciel en reflet.
uniform sampler2D tex_wave : filter_linear_mipmap_anisotropic, repeat_enable;
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	// Vue de dessous : un plafond clair qui ondule.
	if (!FRONT_FACING) { vec2 q = wp.xz; float r = texture(tex_wave, q / 7.0 + TIME * vec2(0.03, 0.02)).b + texture(tex_wave, q.yx / 13.0 - TIME * vec2(0.02, 0.03)).b; ALBEDO = to_srgb(mix(vec3(0.03, 0.16, 0.19), vec3(0.30, 0.62, 0.64), smoothstep(0.85, 1.35, r))); ROUGHNESS = 1.0; SPECULAR = 0.0; }
	else {
	vec2 p = wp.xz, g = (vec2(p.x, -p.y) + vec2(1500.0, 720.0)) / vec2(4200.0, 3144.0); float dist = length(VERTEX);
	vec3 a = texture(tex_wave, p / 11.0 + TIME * vec2(0.020, 0.012)).rgb, b = texture(tex_wave, p.yx / 27.0 - TIME * vec2(0.010, 0.016)).rgb, c = texture(tex_wave, p / 118.0 + TIME * vec2(0.004, -0.006)).rgb;
	bool mapped = min(g.x, g.y) > 0.0 && max(g.x, g.y) < 1.0; float depth = mapped ? max(0.0, wp.y - land_at(wp).x) : 30.0;
	float swell = mix(0.45, 1.0, smoothstep(1.0, 9.0, depth)); vec2 s = ((a.xy - 0.5) * 0.34 + (b.yx - 0.5) * 0.36 + (c.xy - 0.5) * 0.24) * swell;
	// Lumière avalée par l'eau : le rouge d'abord ; sable et galets transparaissent dans les hauts-fonds.
	vec3 through = exp(-depth * vec3(1.75, 0.95, 1.05)), deep = mix(vec3(0.010, 0.044, 0.050), vec3(0.004, 0.022, 0.038), smoothstep(3.0, 16.0, depth)); vec3 col = deep * (1.0 - through.g) + vec3(0.30, 0.25, 0.16) * through;
	float run = 0.5 + 0.5 * sin(TIME * 0.55 + (c.b - 0.5) * 9.0), lace = smoothstep(0.42, 0.66, a.b * 0.6 + b.b * 0.5); float foam = smoothstep(0.62 + run * 0.35, 0.05, depth) * lace * step(-1.6, wp.y) * step(wp.y, -0.8);
	foam = max(foam, smoothstep(0.80, 0.93, a.b * 0.55 + b.b * 0.55) * smoothstep(6.0, 14.0, depth) * smoothstep(420.0, 60.0, dist) * 0.5);
	col = mix(col, vec3(0.62, 0.66, 0.66), foam * 0.85);
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(vec3(-s.x, 1.0, -s.y)), 0.0)).xyz); ALBEDO = to_srgb(col); ROUGHNESS = mix(mix(0.05, 0.22, smoothstep(20.0, 500.0, dist)), 0.8, foam); SPECULAR = 0.3; METALLIC = 0.0;
	}
}
