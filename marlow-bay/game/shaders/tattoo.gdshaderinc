// Tatouages des bras, dessinés d'après la place au repos (r, en mètres) : 1 vagues, 2 bandes, 3 lianes.
float ink_line(float d, float w) { float e = fwidth(d); return 1.0 - smoothstep(w - e, w + e, abs(d)); }
float tattoo(vec3 r, float kind) {
	float y = r.y, a = r.x * 55.0 + r.z * 70.0, area = smoothstep(0.945, 0.955, y) * (1.0 - smoothstep(1.34, 1.36, y)), v = 0.0;
	if (kind < 1.5) { float w = y * 62.0 + 0.55 * sin(a * 1.6); v = max(ink_line(fract(w) - 0.5, 0.17), ink_line(fract(w * 2.0) - 0.5, 0.10) * step(0.0, sin(w * 1.05 + a))); }
	else if (kind < 2.5) { for (int i = 0; i < 4; i++) v = max(v, ink_line(y - (1.00 + 0.032 * float(i)), 0.006 + 0.0032 * float(i))); v = max(v, ink_line(y - 1.27, 0.022) * (1.0 - ink_line(fract(a * 0.45) - 0.5, 0.2))); }
	else { float s = sin(y * 46.0) * 1.3; v = ink_line(a * 0.5 - s, 0.16); float k = fract(y * 26.0) - 0.5, side = sign(sin(y * 26.0 * 3.14159)); vec2 q = vec2(a * 0.5 - s - side * 0.55, k * 1.3); v = max(v, 1.0 - smoothstep(0.30, 0.38, length(q * vec2(1.0, 1.7)))); }
	return v * area;
}
