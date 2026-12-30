shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
// The floor is a protractor centred on the player: an arc every 5 metres with ticks every 5 degrees, longer every 10.
global uniform vec4 arc_floor : source_color;
global uniform vec4 arc_line : source_color;
global uniform vec4 arc_fog : source_color;
uniform float arc_light = 1.0;
uniform vec2 centre;
varying vec2 p;
float ln(float v, float w) { float f = fwidth(v); return (1.0 - smoothstep(w, w + 1.5 * f, abs(v))) * clamp(w / max(f, 1e-5) * 1.2, 0.0, 1.0); }
void vertex() { p = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz; }
void fragment() {
	vec2 q = p - centre; float r = length(q); float a = degrees(atan(q.x, -q.y));
	float ring = (fract(r / 5.0 + 0.5) - 0.5) * 5.0;
	float g = ln(ring, 0.016);
	float arcm = 0.0174533 * r;
	float ray5 = (fract(a / 5.0 + 0.5) - 0.5) * 5.0 * arcm;
	float ray10 = (fract(a / 10.0 + 0.5) - 0.5) * 10.0 * arcm;
	if (r > 4.0) { float k = r / 14.0; if (ring < 0.0 && ring > -0.3 * k) { g = max(g, ln(ray5, 0.012) * 0.8); } if (ring < 0.0 && ring > -0.55 * k) { g = max(g, ln(ray10, 0.016)); } }
	g *= 1.0 - smoothstep(20.0, 70.0, r);
	vec3 c = mix(arc_floor.rgb, arc_line.rgb, g);
	c = mix(c, arc_fog.rgb, smoothstep(30.0, 150.0, length(VERTEX)));
	ALBEDO = c * arc_light;
}
