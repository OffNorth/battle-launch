shader_type spatial;
render_mode cull_disabled;
// Eau : deux trains de vagues calculés, reflets du ciel, teinte selon l'angle de vue.
uniform vec3 deep : source_color = vec3(0.03, 0.20, 0.26);
uniform vec3 shallow : source_color = vec3(0.10, 0.42, 0.46);
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
vec2 slope(vec2 p, float t) {
	vec2 s = vec2(0.0);
	s += vec2(0.9, 0.4) * cos(dot(p, vec2(0.9, 0.4)) * 0.55 + t * 1.1) * 0.05;
	s += vec2(-0.5, 0.86) * cos(dot(p, vec2(-0.5, 0.86)) * 0.9 + t * 1.5) * 0.045;
	s += vec2(0.2, -0.98) * cos(dot(p, vec2(0.2, -0.98)) * 2.1 + t * 2.2) * 0.04;
	s += vec2(0.77, -0.63) * cos(dot(p, vec2(0.77, -0.63)) * 3.7 + t * 3.0) * 0.03;
	return s;
}
void fragment() {
	float far = clamp(length(VERTEX) / 260.0, 0.0, 1.0);
	vec2 s = slope(wp.xz, TIME) * (1.0 - far * 0.85);
	NORMAL = normalize((VIEW_MATRIX * vec4(normalize(vec3(-s.x, 1.0, -s.y)), 0.0)).xyz);
	float f = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 3.0);
	ALBEDO = mix(shallow, deep, clamp(f + 0.35, 0.0, 1.0));
	if (!FRONT_FACING) ALBEDO = mix(vec3(0.10, 0.36, 0.40), vec3(0.35, 0.66, 0.68), clamp(s.x * 6.0 + 0.4, 0.0, 1.0));
	ROUGHNESS = mix(0.08, 0.3, far);
	SPECULAR = 0.6;
}
