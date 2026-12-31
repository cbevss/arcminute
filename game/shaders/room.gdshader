shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;
#include "res://shaders/room.gdshaderinc"
void fragment() {
	if (wp.y > cut_y) { discard; }
	vec2 e2 = min(UV, sz - UV); float e = max(min(e2.x, e2.y), 0.0); float w = max(fwidth(e), 0.0005); float line = 1.0 - smoothstep(0.012, 0.012 + w * 1.5, e);
	vec3 base = pow(COLOR.rgb, vec3(2.2)); float grey = dot(base, vec3(0.2126, 0.7152, 0.0722)); base = mix(vec3(mix(0.16, grey, 0.45)), base, tint); vec4 ink = wn.y > 0.7 ? floor_ink : wall_ink; base = mix(base, ink.rgb, ink.a); base = mix(base, arc_wall.rgb, 0.45 - 0.35 * ink.a);
	float tone = 0.72 + 0.20 * wn.y + 0.07 * wn.x + 0.05 * wn.z + 0.05 * abs(wn.z); tone *= 1.0 - 0.10 * exp(-e * 4.0); tone *= mix(1.0, 0.45 + 0.55 * clamp(ao * 1.25, 0.0, 1.0), shade);
	vec3 c = base * tone * (1.0 + speck(UV) * 0.22 * detail); c = mix(c, c * 0.80, joints(UV) * detail * clamp(1.0 - length(VERTEX) / 28.0, 0.0, 1.0)); c = mix(c, arc_edge.rgb, line * 0.26); if (grid > 0.0) { c = mix(c, arc_edge.rgb, metres(wp, wn) * 0.5 * grid); }
	float d = length(VERTEX); c = mix(c, arc_fog.rgb, smoothstep(35.0, 170.0, d) * mix(0.5, 1.0, far)); ALBEDO = c * arc_light;
}
