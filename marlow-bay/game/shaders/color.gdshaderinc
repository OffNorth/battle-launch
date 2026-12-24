// Le moteur Compatibility lit et rend les couleurs en sRGB (il les décode lui-même après fragment()).
// Tous les calculs se font donc ici en lumière linéaire : on décode ce qu'on lit, on encode ce qu'on rend. Mêmes formules que le moteur.
vec3 to_lin(vec3 c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
float lin1(float c) { return c * (c * (c * 0.305306011 + 0.682171111) + 0.012522878); }
vec3 to_srgb(vec3 c) { return max(1.055 * pow(max(c, vec3(0.0)), vec3(0.416666667)) - 0.055, vec3(0.0)); }
