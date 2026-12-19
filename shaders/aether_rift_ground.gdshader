shader_type spatial;
render_mode blend_mix, depth_draw_never, cull_disabled, unshaded;

group_uniforms Aether_Palette;
uniform vec3 core_color : source_color = vec3(0.55, 0.85, 1.0);
uniform vec3 rune_color : source_color = vec3(0.62, 0.22, 1.0);
uniform vec3 mist_color : source_color = vec3(0.18, 0.04, 0.36);
uniform float emission_strength : hint_range(0.5, 8.0) = 3.2;

group_uniforms Motion_And_Shape;
uniform float outer_spin_speed : hint_range(-3.0, 3.0) = 0.35;
uniform float inner_spin_speed : hint_range(-3.0, 3.0) = -0.65;
uniform float pulse_speed : hint_range(0.2, 6.0) = 2.1;
uniform float overall_opacity : hint_range(0.0, 1.0) = 0.92;

float hash21(vec2 p) {
	p = fract(p * vec2(234.34, 435.345));
	p += dot(p, p + 34.23);
	return fract(p.x * p.y);
}

float noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(
		mix(hash21(i), hash21(i + vec2(1.0, 0.0)), u.x),
		mix(hash21(i + vec2(0.0, 1.0)), hash21(i + vec2(1.0, 1.0)), u.x),
		u.y
	);
}

float fbm(vec2 p) {
	float v = 0.0;
	float a = 0.5;
	for (int i = 0; i < 4; i++) {
		v += a * noise(p);
		p = p * 2.05 + vec2(9.2, 13.7);
		a *= 0.5;
	}
	return v;
}

float ring(float r, float radius, float width) {
	return 1.0 - smoothstep(width * 0.35, width, abs(r - radius));
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float r = length(p);
	float angle = atan(p.y, p.x);

	float edge_fade = 1.0 - smoothstep(0.82, 0.98, r);
	float pulse = 0.85 + 0.15 * sin(TIME * pulse_speed);

	float swirl_angle = angle + (1.0 - clamp(r, 0.0, 1.0)) * 2.4 - TIME * 0.4;
	vec2 swirl_uv = vec2(cos(swirl_angle), sin(swirl_angle)) * r * 3.2;
	float mist = fbm(swirl_uv + vec2(TIME * 0.25, -TIME * 0.18));
	float veins = smoothstep(0.56, 0.78, fbm(p * 4.5 + mist * 1.4 - TIME * 0.3)) * (1.0 - smoothstep(0.15, 0.85, r));

	float a_outer = angle + TIME * outer_spin_speed;
	float outer_border = ring(r, 0.78, 0.022) + ring(r, 0.70, 0.014);
	float outer_ticks = ring(r, 0.74, 0.045) * smoothstep(0.25, 0.6, sin(a_outer * 18.0));

	float a_inner = angle + TIME * inner_spin_speed;
	float inner_border = ring(r, 0.46, 0.018);
	float inner_glyphs = ring(r, 0.51, 0.038) * smoothstep(0.35, 0.7, cos(a_inner * 12.0));

	float core = exp(-r * 6.5) * (0.85 + 0.35 * mist);

	float rune_mask = clamp(outer_border + outer_ticks * 0.85 + inner_border + inner_glyphs * 0.85, 0.0, 1.2);
	float mist_mask = mist * (1.0 - smoothstep(0.1, 0.92, r)) * 0.75;

	vec3 col = mist_color * mist_mask;
	col += rune_color * (rune_mask + veins * 0.9) * pulse;
	col += core_color * (core * 1.35 + veins * 0.35);

	float alpha = clamp((mist_mask * 0.65 + rune_mask * 0.95 + core + veins * 0.75) * edge_fade * overall_opacity, 0.0, 1.0);

	ALBEDO = col * emission_strength;
	ALPHA = alpha;
}
