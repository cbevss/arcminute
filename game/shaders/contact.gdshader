shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled;
// Soft dark patch where a block stands on the floor, so its position is easy to read.
instance uniform vec3 size = vec3(1.0);
varying vec2 lp;
void vertex() { lp = VERTEX.xz * (size.xz + vec2(1.4)); }
void fragment() { vec2 o = max(abs(lp) - size.xz * 0.5, 0.0); float d = length(o); ALBEDO = vec3(0.0); ALPHA = 0.42 * pow(1.0 - clamp(d / 0.7, 0.0, 1.0), 2.0); }
