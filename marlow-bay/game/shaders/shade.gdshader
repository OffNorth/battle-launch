shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled, fog_disabled;
// Ombre de contact au sol : au pied des bâtiments, sous les voitures et les passants. L'opacité vient des sommets.
// Du noir transparent, et non une multiplication : la courbe de tons du moteur s'applique à la couleur rendue et assombrirait tout.
void fragment() {
	float a = COLOR.a;
	ALBEDO = vec3(0.0);
	ALPHA = 1.0 - pow(1.0 - a * a * (3.0 - 2.0 * a) * COLOR.r, 0.4545);
}
