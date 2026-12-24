// Lampadaires : leur position se répète tous les 100 m. Leur lumière est donc calculée par pixel, partout dans la ville, sans vraie lampe.
// w : position monde, n : normale monde, v : direction de l'œil. Rend la lumière diffuse (xyz) et, dans `gloss`, le reflet brillant.
vec3 street_light(vec3 w, vec3 n, vec3 v, float rough, float on, out vec3 gloss) {
	gloss = vec3(0.0); if (on < 0.02 || w.x < 0.0 || w.x > 1600.0 || w.z > 12.0 || w.z < -1412.0) return vec3(0.0);
	vec2 l = vec2(mod(w.x, 100.0), mod(-w.z, 100.0)); float dz = l.y > 50.0 ? l.y - 100.0 : l.y, dx = l.x - (l.x < 50.0 ? 28.0 : 72.0); if (abs(dz) > 34.0) return vec3(0.0);
	float sum = 0.0, shine = 0.0, a = max(rough * rough, 0.012);
	for (int i = 0; i < 2; i++) {
		// Repère du bloc : x est, z nord (l'axe z du moteur est inversé).
		vec3 d = vec3(-dx, 6.0 - w.y, dz - (i == 0 ? 4.22 : -4.22)); float q = dot(d, d); vec3 L = d * inversesqrt(q); float e = smoothstep(0.12, 0.62, L.y) / (q + 2.0);
		sum += e * (max(dot(n, L), 0.0) * 0.85 + 0.15); vec3 h = normalize(L + v); float nh = max(dot(n, h), 0.0), k = nh * nh * (a * a - 1.0) + 1.0; shine += e * min(a * a / (3.14159 * k * k), 60.0) * step(0.0, dot(n, L));
	}
	vec3 c = vec3(1.0, 0.70, 0.40) * 26.0 * on; gloss = c * shine * 0.045; return c * sum;
}
