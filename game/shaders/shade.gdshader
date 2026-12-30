shader_type canvas_item;
// Smooth fade with a little noise, so dark gradients do not show bands.
uniform vec4 col : source_color = vec4(0.08, 0.09, 0.095, 1.0);
uniform vec2 dir = vec2(1.0, 0.0);
uniform float hold = 0.5;
uniform float peak = 0.94;
void fragment() { float t = dot(UV, abs(dir)); if (dir.x + dir.y < 0.0) { t = 1.0 - t; } float a = peak * (1.0 - smoothstep(hold, 1.0, t)); float n = fract(52.9829189 * fract(dot(FRAGCOORD.xy, vec2(0.06711056, 0.00583715)))); COLOR = vec4(col.rgb, a + (n - 0.5) / 128.0 * step(0.004, a)); }
