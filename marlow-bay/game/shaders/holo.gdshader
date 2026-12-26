shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
// Hologramme : bords brillants, lignes de balayage, petit tremblement.
global uniform float night;
uniform float strength = 1.0;
varying vec3 v_w;
void vertex() { v_w = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
void fragment() {
	float rim = pow(1.0 - abs(dot(normalize(NORMAL), VIEW)), 1.6), scan = 0.6 + 0.4 * sin(v_w.y * 26.0 - TIME * 5.0), blink = 0.93 + 0.07 * sin(TIME * 31.0) * step(0.8, sin(TIME * 0.9));
	ALBEDO = mix(vec3(0.15, 0.75, 1.0), vec3(1.0, 0.3, 0.75), 0.5 + 0.5 * sin(v_w.y * 0.7 + TIME * 0.6)); ALPHA = clamp((0.16 + rim * 0.75) * scan * blink * strength * mix(0.35, 1.0, night), 0.0, 1.0);
}
