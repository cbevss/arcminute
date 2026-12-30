shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;
// Flat range geometry: tone by facing, a fine lit edge, and a soft darkening where a wall meets the floor.
global uniform vec4 arc_wall : source_color;
global uniform vec4 arc_edge : source_color;
global uniform vec4 arc_fog : source_color;
uniform float arc_light = 1.0;
instance uniform vec3 size = vec3(1.0);
instance uniform float ghost = 0.0;
instance uniform vec4 tint : source_color = vec4(0.0);
varying vec3 lp; varying vec3 ln; varying vec3 wn; varying float wy;
void vertex() { lp = VERTEX * size; ln = NORMAL; wn = normalize((MODEL_MATRIX * vec4(NORMAL / size, 0.0)).xyz); wy = (MODEL_MATRIX * vec4(VERTEX, 1.0)).y; }
void fragment() {
	vec3 h = size * 0.5 - abs(lp); vec3 a = abs(ln);
	float e = a.x > 0.5 ? min(h.y, h.z) : (a.y > 0.5 ? min(h.x, h.z) : min(h.x, h.y));
	float w = max(fwidth(e), 0.0005);
	float line = 1.0 - smoothstep(0.018, 0.018 + w * 1.5, e);
	if (ghost > 0.5 && line < 0.5 && fract((lp.x + lp.y + lp.z) * 3.0) > 0.18) { discard; }
	float tone = 0.80 + 0.20 * wn.y + 0.10 * wn.x + 0.10 * abs(wn.z);
	float ground = mix(0.72, 1.0, smoothstep(0.0, 0.9, wy));
	vec3 c = mix(arc_wall.rgb * tone * ground, arc_edge.rgb, line * 0.85);
	float hatch = step(0.5, fract((lp.x + lp.y + lp.z) * 2.5)); c = mix(c, tint.rgb, tint.a * max(line, 0.25 + 0.45 * hatch));
	float d = length(VERTEX); c = mix(c, arc_fog.rgb, smoothstep(45.0, 190.0, d));
	ALBEDO = c * arc_light;
}
