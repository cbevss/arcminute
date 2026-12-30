shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;
// Role is shown by shape as well as colour. 0 hostile: solid with a centre dot. 1 marked: chevron. 2 protected: hollow ring.
// 3 decoy: diagonal bars. 4 beacon: concentric rings. 5 unknown: plain with a horizontal band.
uniform float arc_light = 1.0;
instance uniform vec4 col : source_color = vec4(1.0);
instance uniform vec4 ink : source_color = vec4(0.0, 0.0, 0.0, 1.0);
instance uniform float role = 0.0;
instance uniform float flash = 0.0;
instance uniform vec2 size = vec2(0.4, 0.5);
instance uniform float kind = 0.0;
varying vec3 lp; varying vec3 on;
float band(float v, float w) { float f = fwidth(v) + 1e-5; return 1.0 - smoothstep(w - f, w + f, abs(v)); }
void vertex() { lp = VERTEX; on = NORMAL; }
void fragment() {
	vec2 q; float edge = 0.0; float m = min(size.x, size.y);
	if (kind < 0.5) { q = lp.xy * size / m * 2.0; vec2 h = size / m - abs(q); edge = 1.0 - smoothstep(0.10, 0.13, min(h.x, h.y)); if (abs(on.z) < 0.5) { q = vec2(9.0); edge = 1.0; } }
	else { vec3 n = normalize(NORMAL); q = n.xy * 1.05; edge = 1.0 - smoothstep(0.30, 0.42, n.z); if (kind > 1.5) { q.y = lp.y / size.x; } }
	float r = length(q); float mark = 0.0; float body = 1.0; int k = int(role + 0.5);
	if (k == 0) { mark = 1.0 - smoothstep(0.20, 0.25, r); }
	else if (k == 1) { mark = max(band(q.y - 0.42 + abs(q.x) * 0.75, 0.13), band(q.y + 0.12 + abs(q.x) * 0.75, 0.13)) * step(abs(q.x), 0.62); }
	else if (k == 2) { body = 0.0; mark = band(r - 0.62, 0.13); edge = max(edge, mark); }
	else if (k == 3) { float s = (q.x + q.y) * 1.6; float f = fwidth(s) + 1e-5; mark = smoothstep(0.25 - f, 0.25 + f, abs(fract(s) - 0.5)); }
	else if (k == 4) { mark = max(band(r - 0.30, 0.08), band(r - 0.70, 0.08)); }
	else { mark = band(q.y, 0.16) * step(abs(q.x), 0.7); }
	vec3 c = col.rgb; vec3 dark = ink.rgb;
	vec3 o = mix(mix(dark, c, body), k == 2 ? c : dark, mark * 0.92);
	o = mix(o, k == 2 ? c : dark, edge * (k == 2 ? 1.0 : 0.75));
	ALBEDO = mix(o, vec3(1.0), flash) * mix(1.0, arc_light, 0.8);
}
