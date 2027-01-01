shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;
// A plain ball in one colour with a thin dark outline. Every target of Sixth Sense uses it, so none can be told from another.
instance uniform vec4 col : source_color = vec4(1.0);
void fragment() { float n = clamp(dot(normalize(NORMAL), normalize(VIEW)), 0.0, 1.0); float edge = 1.0 - smoothstep(0.26, 0.36, n); ALBEDO = mix(col.rgb * mix(0.86, 1.0, n), vec3(0.09, 0.10, 0.105), edge * 0.8); }
