// Ville reflétée par les carrosseries et les vitres : le ciel vient du moteur, les immeubles et la rue sont calculés ici.
float h11(float n) { return fract(sin(n * 12.9898) * 43758.5453); }
// Couleur de la ville dans la direction r (xyz) et part qu'elle occupe dans le reflet (w) ; le reste est du ciel. Le décor glisse quand la voiture avance.
vec4 city(vec3 r, vec3 w, float rough, float dark) {
	float town = step(-20.0, w.x) * step(w.x, 1620.0) * step(-1430.0, w.z) * step(w.z, 30.0);
	float d = abs(r.x) + abs(r.z) + 1e-4, a = (r.z > 0.0 ? 1.0 - r.x / d : r.x / d - 1.0) * 5.0 + dot(w.xz, vec2(0.043, 0.037)), i = floor(a), h = h11(i);
	float top = mix(0.04 + 0.05 * h, 0.08 + 0.36 * h, town), s = 0.015 + rough * 0.45, part = 1.0 - smoothstep(top - s, top + s, r.y);
	float g = h11(i + 37.0); vec3 wall = mix(mix(vec3(0.05, 0.075, 0.03), vec3(0.10, 0.12, 0.06), g), mix(vec3(0.10, 0.115, 0.13), vec3(0.42, 0.37, 0.32), g), town);
	vec2 q = vec2(fract(a * 3.0), fract(r.y * 26.0)), id = floor(vec2(a * 3.0, r.y * 26.0)); float win = town * step(0.35, q.x) * step(0.4, q.y) * (1.0 - smoothstep(0.1, 0.3, rough)) * (1.0 - smoothstep(0.25, 0.7, fwidth(r.y) * 26.0 + fwidth(r.x) * 12.0));
	vec3 c = mix(vec3(0.15, 0.155, 0.16), wall * (1.0 - 0.3 * win), smoothstep(-0.03, 0.03, r.y)) * mix(0.85, 0.03, dark);
	c += vec3(1.0, 0.72, 0.42) * win * step(0.62, h11(id.x * 7.0 + id.y * 31.0)) * step(0.02, r.y) * dark * 0.55;
	return vec4(c, part);
}
