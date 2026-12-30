shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;
#include "res://shaders/room.gdshaderinc"
void fragment() {
	if (wp.y > cut_y) { discard; }
	vec2 e2 = min(UV, sz - UV); float e = min(e2.x, e2.y); float w = max(fwidth(e), 0.0005); float line = 1.0 - smoothstep(0.012, 0.012 + w * 1.5, e);
	vec3 base = pow(COLOR.rgb, vec3(2.2)); base = mix(base, arc_wall.rgb, 0.45);
	float tone = 0.72 + 0.20 * wn.y + 0.07 * wn.x + 0.05 * wn.z + 0.05 * abs(wn.z); tone *= 1.0 - 0.16 * exp(-e * 4.0);
	vec3 c = base * tone * (1.0 + speck(UV) * 0.22); c = mix(c, c * 0.80, joints(UV) * clamp(1.0 - length(VERTEX) / 28.0, 0.0, 1.0)); c = mix(c, arc_edge.rgb, line * 0.22);
	float d = length(VERTEX); c = mix(c, arc_fog.rgb, smoothstep(35.0, 170.0, d)); ALBEDO = c * arc_light;
}
