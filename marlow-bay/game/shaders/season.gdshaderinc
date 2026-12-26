// Saisons : altitude où la neige commence (999 : pas de neige) et part d'automne. Les salles, montées au-dessus de 200 m, restent au sec.
global uniform float snow_line;
global uniform float autumn;
// Neige poudreuse (plus sombre que nature : l’exposition du jeu brûle au-delà), légèrement bleue dans les creux ; `grain` : relief de la matière en dessous, `macro` : grandes taches.
vec3 snow_tone(float macro, float grain) { return mix(vec3(0.135, 0.165, 0.215), vec3(0.285, 0.305, 0.33), smoothstep(0.55, 1.35, macro * 0.75 + grain * 0.35)); }
float snow_at(float y, float up, float rough) { return smoothstep(snow_line - 4.0, snow_line + 10.0, y + (rough - 1.0) * 5.0) * smoothstep(0.42, 0.78, up) * step(y, 200.0); }
