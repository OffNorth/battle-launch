// Finition de l'image, une fois la scène dessinée : bords lissés (FXAA), légère netteté, halo des lumières, contraste, grain anti-bandes.
// Tout se passe sur une copie de l'image finale : aucun tampon 3D n'est créé ni agrandi, donc rien qui puisse épuiser la mémoire.
#ifdef HALO
uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
#else
uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear;
#endif
uniform float sharp = 0.35; // netteté ; plus forte quand la 3D est calculée en plus petit
uniform vec2 grain = vec2(1.0); // taille d'un point de l'image 3D, en points de l'écran
global uniform float night;

vec3 px(vec2 uv) { return textureLod(screen, uv, 0.0).rgb; }
float luma(vec3 c) { return dot(c, vec3(0.299, 0.587, 0.114)); }

vec3 smooth_edges(vec2 uv, vec2 p) {
	vec3 m = px(uv); float lm = luma(m);
	float n = luma(px(uv + vec2(0.0, -p.y))), s = luma(px(uv + vec2(0.0, p.y))), w = luma(px(uv + vec2(-p.x, 0.0))), e = luma(px(uv + vec2(p.x, 0.0)));
	float hi = max(lm, max(max(n, s), max(w, e))), lo = min(lm, min(min(n, s), min(w, e))), range = hi - lo;
	if (range < max(0.035, hi * 0.11)) { // zone lisse : on la rend un peu plus nette
		float ring = (n + s + w + e) * 0.25; return m * (1.0 + clamp((lm - ring) * sharp / max(lm, 0.08), -0.12, 0.12));
	}
	float nw = luma(px(uv - p)), se = luma(px(uv + p)), ne = luma(px(uv + vec2(p.x, -p.y))), sw = luma(px(uv + vec2(-p.x, p.y)));
	float h = abs(nw + sw - 2.0 * w) + 2.0 * abs(n + s - 2.0 * lm) + abs(ne + se - 2.0 * e), v = abs(nw + ne - 2.0 * n) + 2.0 * abs(w + e - 2.0 * lm) + abs(sw + se - 2.0 * s);
	bool flat_edge = h >= v; float a = flat_edge ? n : w, b = flat_edge ? s : e, step_len = flat_edge ? p.y : p.x;
	float ga = abs(a - lm), gb = abs(b - lm), grad = max(ga, gb) * 0.25, mid;
	if (ga >= gb) { step_len = -step_len; mid = 0.5 * (a + lm); } else mid = 0.5 * (b + lm);
	vec2 at = uv, go = flat_edge ? vec2(p.x, 0.0) : vec2(0.0, p.y); if (flat_edge) at.y += step_len * 0.5; else at.x += step_len * 0.5;
	// On suit le bord des deux côtés jusqu'à son extrémité.
	vec2 q0 = at - go, q1 = at + go; float d0 = luma(px(q0)) - mid, d1 = luma(px(q1)) - mid; bool r0 = abs(d0) >= grad, r1 = abs(d1) >= grad; float stride = 1.5;
	for (int i = 0; i < REACH; i++) {
		if (r0 && r1) break;
		if (!r0) { q0 -= go * stride; d0 = luma(px(q0)) - mid; r0 = abs(d0) >= grad; }
		if (!r1) { q1 += go * stride; d1 = luma(px(q1)) - mid; r1 = abs(d1) >= grad; }
		stride = i < 3 ? 2.0 : 4.0;
	}
	float l0 = flat_edge ? uv.x - q0.x : uv.y - q0.y, l1 = flat_edge ? q1.x - uv.x : q1.y - uv.y; bool near0 = l0 < l1; float dn = near0 ? d0 : d1;
	float shift = (dn < 0.0) != (lm - mid < 0.0) ? 0.5 - min(l0, l1) / max(l0 + l1, 1e-6) : 0.0;
	float around = (2.0 * (n + s + w + e) + nw + ne + sw + se) / 12.0, sub = clamp(abs(around - lm) / range, 0.0, 1.0); sub = sub * sub * (3.0 - 2.0 * sub); shift = max(shift, sub * sub * 0.6);
	vec2 to = uv; if (flat_edge) to.y += shift * step_len; else to.x += shift * step_len; return px(to);
}

uniform float film = 0.0; // rendu de film : ombres plus froides, lumières plus chaudes, coins plus sombres

void fragment() {
	vec3 c = smooth_edges(SCREEN_UV, SCREEN_PIXEL_SIZE * grain);
#ifdef HALO
	vec2 p = SCREEN_PIXEL_SIZE; vec3 g = vec3(0.0);
	for (int i = 0; i < 4; i++) { vec2 o = vec2(float(i & 1) * 2.0 - 1.0, float(i >> 1) * 2.0 - 1.0); g += textureLod(screen, SCREEN_UV + o * p * 4.0, 3.0).rgb * 0.14 + textureLod(screen, SCREEN_UV + o * p * 16.0, 5.0).rgb * 0.11; }
	g = max(g - mix(0.90, 0.16, night), 0.0) * mix(0.30, 0.55, night); c = 1.0 - (1.0 - c) * (1.0 - min(g, 0.6));
#endif
	c = mix(c, c * c * (3.0 - 2.0 * c), 0.10 + film * 0.16); float lum = dot(c, vec3(0.3, 0.59, 0.11)); c *= mix(vec3(1.0), mix(vec3(0.94, 0.99, 1.07), vec3(1.05, 1.01, 0.95), smoothstep(0.1, 0.75, lum)), film); // un peu plus de contraste
	vec2 k = SCREEN_UV - 0.5; c *= 1.0 - dot(k, k) * (0.16 + film * 0.34);
	c += (fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715)))) - 0.5) / 255.0; // dégradés du ciel sans bandes
	COLOR = vec4(c, 1.0);
}
