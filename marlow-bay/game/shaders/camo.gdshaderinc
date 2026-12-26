// Camouflages (motifs 8 à 12) : taches calculées sur le vêtement au repos, donc sans couture ni étirement. 8 forêt, 9 désert, 10 neige, 11 nuit, 12 pixels.
float camo_hash(vec3 p) { p = fract(p * 0.3183 + vec3(0.11, 0.17, 0.13)); p *= 17.0; return fract(p.x * p.y * p.z * (p.x + p.y + p.z)); }
float camo_noise(vec3 p) {
	vec3 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(camo_hash(i), camo_hash(i + vec3(1, 0, 0)), f.x), mix(camo_hash(i + vec3(0, 1, 0)), camo_hash(i + vec3(1, 1, 0)), f.x), f.y), mix(mix(camo_hash(i + vec3(0, 0, 1)), camo_hash(i + vec3(1, 0, 1)), f.x), mix(camo_hash(i + vec3(0, 1, 1)), camo_hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}
vec3 camo(vec3 r, float kind) {
	vec3 a, b, c, d; r += vec3(3.0, 5.0, 7.0);
	if (kind < 8.5) { a = vec3(0.085, 0.105, 0.045); b = vec3(0.030, 0.052, 0.022); c = vec3(0.105, 0.066, 0.034); d = vec3(0.010, 0.011, 0.009); }
	else if (kind < 9.5) { a = vec3(0.42, 0.30, 0.17); b = vec3(0.27, 0.17, 0.085); c = vec3(0.52, 0.42, 0.28); d = vec3(0.13, 0.075, 0.04); }
	else if (kind < 10.5) { a = vec3(0.66, 0.70, 0.72); b = vec3(0.34, 0.39, 0.43); c = vec3(0.78, 0.80, 0.80); d = vec3(0.13, 0.155, 0.18); }
	else if (kind < 11.5) { a = vec3(0.022, 0.026, 0.034); b = vec3(0.010, 0.012, 0.016); c = vec3(0.045, 0.052, 0.064); d = vec3(0.006, 0.007, 0.009); }
	else { a = vec3(0.16, 0.18, 0.12); b = vec3(0.065, 0.085, 0.055); c = vec3(0.28, 0.28, 0.20); d = vec3(0.022, 0.028, 0.024); r = floor(r * 85.0) / 85.0; }
	vec3 p = r * vec3(9.0, 14.0, 9.0); float n = camo_noise(p) * 0.68 + camo_noise(p * 2.7 + 4.0) * 0.32, m = camo_noise(p * 1.25 + 31.0) * 0.68 + camo_noise(p * 3.1 + 9.0) * 0.32, k = camo_noise(p * 1.7 + 57.0) * 0.7 + camo_noise(p * 3.7 + 2.0) * 0.3;
	vec3 q = a; q = mix(q, b, step(0.52, n)); q = mix(q, c, step(0.60, m)); return mix(q, d, step(0.66, k));
}
