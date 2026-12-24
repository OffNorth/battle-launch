shader_type spatial;
render_mode unshaded, blend_mul, depth_draw_never, cull_back, shadows_disabled, fog_disabled;
// Ombre de contact au sol : au pied des bâtiments, sous les voitures et les passants. L'opacité vient des sommets.
// La puissance finale tient compte du mélange, que le moteur fait en sRGB.
void fragment() { float a = COLOR.a; ALBEDO = vec3(pow(1.0 - a * a * (3.0 - 2.0 * a) * COLOR.r, 0.4545)); }
