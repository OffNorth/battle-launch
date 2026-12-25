// Lampadaires de toute la ville, calculés par pixel et sans vraie lampe. World3D.Lighting écrit pour chaque case de 4 m l'écart vers les
// deux têtes de lampe les plus proches (tex_lamp), leur hauteur (tex_head), puis la hauteur du sol et la part de ville (tex_land, cases de 8 m).
uniform sampler2D tex_lamp : filter_nearest, repeat_disable, hint_default_black;
uniform sampler2D tex_head : filter_nearest, repeat_disable, hint_default_black;
uniform sampler2D tex_land : filter_linear, repeat_disable, hint_default_black;
vec2 land_at(vec3 w) { return textureLod(tex_land, (vec2(w.x, -w.z) + vec2(1500.0, 720.0)) / vec2(4200.0, 3144.0), 0.0).rg; }
// w : position monde, n : normale monde, v : direction de l'œil. Rend la lumière diffuse (xyz) et, dans `gloss`, le reflet brillant.
vec3 street_light(vec3 w, vec3 n, vec3 v, float rough, float on, out vec3 gloss) {
	gloss = vec3(0.0); if (on < 0.02) return vec3(0.0); vec2 g = (vec2(w.x, -w.z) + vec2(1500.0, 720.0)) * 0.25, cell = floor(g), uv = (cell + 0.5) / vec2(1050.0, 785.0); if (min(uv.x, uv.y) < 0.0 || max(uv.x, uv.y) > 1.0) return vec3(0.0);
	vec4 o = textureLod(tex_lamp, uv, 0.0) * 255.0; if (o.x < 0.5) return vec3(0.0); vec2 top = textureLod(tex_head, uv, 0.0).rg, mid = (cell + 0.5 - g) * 4.0; float sum = 0.0, shine = 0.0, a = max(rough * rough, 0.012);
	for (int i = 0; i < 2; i++) {
		vec2 q2 = i == 0 ? o.xy : o.zw; if (q2.x < 0.5) break; q2 = (q2 - 128.0) * 0.25 + mid;
		vec3 d = vec3(q2.x, (i == 0 ? top.x : top.y) - w.y, -q2.y); float q = dot(d, d); if (q > 1150.0) continue; vec3 L = d * inversesqrt(q); float e = smoothstep(0.10, 0.62, L.y) * smoothstep(1100.0, 500.0, q) / (q + 2.0);
		sum += e * (max(dot(n, L), 0.0) * 0.85 + 0.15); vec3 h = normalize(L + v); float nh = max(dot(n, h), 0.0), k = nh * nh * (a * a - 1.0) + 1.0; shine += e * min(a * a / (3.14159 * k * k), 60.0) * step(0.0, dot(n, L));
	}
	vec3 c = vec3(1.0, 0.74, 0.47) * 56.0 * on; gloss = c * shine * 0.045; return c * sum;
}
