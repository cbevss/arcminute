shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, blend_mix, depth_draw_never;
#include "res://shaders/room.gdshaderinc"
void fragment() {
	if (wp.y > cut_y) { discard; }
	vec2 e2 = min(UV, sz - UV); float e = max(min(e2.x, e2.y), 0.0); float w = max(fwidth(e), 0.0005); float line = 1.0 - smoothstep(0.012, 0.012 + w * 1.5, e);
	float up = abs(wn.y); ALBEDO = mix(arc_wall.rgb * (0.9 + 0.5 * up), arc_edge.rgb, line); ALPHA = max(line * 0.42, 0.045 + 0.05 * up);
}
