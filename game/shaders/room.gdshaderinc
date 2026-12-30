// Rooms: material tone and pattern in metres, quiet lit edges. Shared by the solid and the see-through version.
global uniform vec4 arc_wall : source_color;
global uniform vec4 arc_edge : source_color;
global uniform vec4 arc_fog : source_color;
uniform float arc_light = 1.0;
uniform float cut_y = 1000.0;
varying vec2 sz; varying float pat; varying vec3 wp; varying vec3 wn;
void vertex() { sz = UV2; pat = COLOR.a * 16.0; wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; wn = NORMAL; }
float ln1(float v, float w) { float f = fwidth(v) + 1e-5; return (1.0 - smoothstep(w, w + 1.5 * f, abs(v))) * clamp(w / f * 1.5, 0.0, 1.0); }
float rep(float v, float s) { return (fract(v / s + 0.5) - 0.5) * s; }
float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
float joints(vec2 u) {
	int k = int(pat + 0.5);
	if (k == 1) { float row = floor(u.y / 0.14); return max(ln1(rep(u.y, 0.14) , 0.004), ln1(rep(u.x + row * 0.67, 1.8), 0.004)); }
	if (k == 2) { return max(ln1(rep(u.x, 0.3), 0.004), ln1(rep(u.y, 0.3), 0.004)); }
	if (k == 3) { float row = floor(u.y / 0.075 + 0.5); return max(ln1(u.y - (row - 0.5) * 0.075 - 0.0375 + 0.0375, 0.005), ln1(rep(u.x + mod(row, 2.0) * 0.11, 0.22), 0.004)) * 0.7; }
	if (k == 5) { return max(ln1(rep(u.x, 1.2), 0.006), ln1(rep(u.y, 1.2), 0.006)); }
	return 0.0;
}
float speck(vec2 u) { int k = int(pat + 0.5); if (k != 4 && k != 6) { return 0.0; } float s = k == 4 ? 0.05 : 0.11; vec2 c = floor(u / s); float f = max(fwidth(u.x), fwidth(u.y)); return (hash(c) - 0.5) * clamp(1.5 - f / s * 1.5, 0.0, 1.0); }
