shader_type spatial;
render_mode unshaded, blend_add, depth_draw_never, shadows_disabled, cull_disabled, fog_disabled;
// Lumière des phares la nuit : COLOR.r = 0 nappe sur la chaussée, 0.5 halo d'un phare, 1 halo d'un feu arrière (toujours face à la caméra).
global uniform float night;
varying flat float v_kind;
varying float v_power;

void vertex() {
	v_kind = COLOR.r; v_power = 1.0; POSITION = PROJECTION_MATRIX * (MODELVIEW_MATRIX * vec4(VERTEX, 1.0));
	if (v_kind > 0.2) {
		vec4 c = MODELVIEW_MATRIX * vec4(VERTEX, 1.0); vec3 axis = normalize((MODELVIEW_MATRIX * vec4(0.0, 0.0, v_kind < 0.7 ? -1.0 : 1.0, 0.0)).xyz); float far = length(c.xyz), face = max(dot(axis, -c.xyz / far), 0.0);
		v_power = v_kind < 0.7 ? 0.08 + pow(face, 3.0) : face * 0.5; float size = (v_kind < 0.7 ? 0.42 + 0.9 * pow(face, 6.0) : 0.34) + far * 0.004; c.xyz *= 1.0 - 0.3 / max(far, 1.0); c.xy += (UV * 2.0 - 1.0) * size; POSITION = PROJECTION_MATRIX * c;
	}
}
void fragment() {
	vec2 p = UV * 2.0 - 1.0; float a; vec3 c;
	if (v_kind < 0.2) { float d = UV.y, w = mix(0.26, 0.85, d); float x1 = (p.x - 0.2 * (1.0 - d)) / w, x2 = (p.x + 0.2 * (1.0 - d)) / w; a = (exp(-x1 * x1 * 3.2) + exp(-x2 * x2 * 3.2)) * smoothstep(0.0, 0.16, d) * pow(1.0 - d, 1.7) * (1.0 - smoothstep(0.7, 1.0, abs(p.x))) * 0.34 * night; c = vec3(1.0, 0.93, 0.78); }
	else { float r = length(p); a = (pow(max(1.0 - r, 0.0), 2.0) * 0.55 + pow(max(1.0 - r, 0.0), 7.0)) * v_power * mix(0.3, 1.0, night); c = v_kind < 0.7 ? vec3(1.0, 0.94, 0.82) : vec3(1.0, 0.07, 0.03); }
	ALBEDO = c * a;
}
