shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

group_uniforms Mud_Colors;
uniform vec3 mud_dry_color : source_color = vec3(0.20, 0.16, 0.12);
uniform vec3 mud_wet_color : source_color = vec3(0.075, 0.06, 0.045);
uniform vec3 mud_ash_color : source_color = vec3(0.14, 0.13, 0.12);
uniform vec3 puddle_water_color : source_color = vec3(0.035, 0.04, 0.045);
uniform vec3 overcast_sky_tint : source_color = vec3(0.32, 0.36, 0.40);

group_uniforms Puddles_And_Rain;
uniform float world_scale : hint_range(0.05, 2.0) = 0.28;
uniform float puddle_level : hint_range(0.0, 1.0) = 0.42;
uniform float puddle_edge_softness : hint_range(0.01, 0.25) = 0.06;
uniform float wet_rim_width : hint_range(0.02, 0.35) = 0.14;
uniform float rain_intensity : hint_range(0.0, 2.0) = 1.0;
uniform float ripple_scale : hint_range(0.5, 6.0) = 2.4;
uniform float mud_bump_strength : hint_range(0.0, 1.0) = 0.35;

varying vec3 v_world_pos;
varying vec3 v_world_normal;
varying float v_crevice_ao;
varying float v_puddle_hint;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

vec2 hash22(vec2 p) {
	vec3 p3 = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
	p3 += dot(p3, p3.yzx + 33.33);
	return fract((p3.xx + p3.yz) * p3.zy);
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

float fbm(vec2 p) {
	float v = 0.0;
	float amp = 0.5;
	mat2 rot = mat2(vec2(0.8, -0.6), vec2(0.6, 0.8));
	for (int i = 0; i < 4; i++) {
		v += amp * value_noise(p);
		p = rot * p * 2.03 + vec2(17.1, 31.7);
		amp *= 0.5;
	}
	return v;
}

vec2 rain_ripples(vec2 uv, float time) {
	vec2 grad = vec2(0.0);
	vec2 cell = floor(uv);
	vec2 local = fract(uv);

	for (int y = -1; y <= 1; y++) {
		for (int x = -1; x <= 1; x++) {
			vec2 offset = vec2(float(x), float(y));
			vec2 id = cell + offset;
			vec2 rnd = hash22(id);
			float cycle = fract(time * (0.55 + rnd.x * 0.45) + rnd.y);
			vec2 center = offset + 0.15 + 0.7 * rnd;
			vec2 delta = local - center;
			float dist = length(delta);

			float ring_radius = cycle * 0.65;
			float wave = sin((dist - ring_radius) * 42.0) * exp(-abs(dist - ring_radius) * 14.0);
			float fade = (1.0 - cycle) * (1.0 - cycle) * smoothstep(0.0, 0.06, cycle);
			vec2 dir = delta / max(dist, 0.001);
			grad += dir * wave * fade;
		}
	}
	return grad;
}

void vertex() {
	v_world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	v_world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
	v_crevice_ao = COLOR.r;
	v_puddle_hint = clamp(1.0 - COLOR.b, 0.0, 1.0);
}

void fragment() {
	vec2 wp = v_world_pos.xz;

	float macro = fbm(wp * world_scale * 0.25);
	float height = fbm(wp * world_scale);
	float fine = value_noise(wp * world_scale * 7.5);

	float slope_mask = smoothstep(0.76, 0.96, v_world_normal.y);
	float basin_height = mix(height, macro, 0.45) - v_puddle_hint * 0.24 + (fine - 0.5) * 0.06;
	float horizon_fade = 1.0 - smoothstep(48.0, 92.0, length(wp));

	float puddle_mask = (1.0 - smoothstep(puddle_level - puddle_edge_softness, puddle_level + puddle_edge_softness, basin_height)) * slope_mask * horizon_fade;
	float wet_rim = (1.0 - smoothstep(puddle_level, puddle_level + wet_rim_width, basin_height)) * slope_mask * (0.35 + 0.65 * horizon_fade);

	vec3 mud_col = mix(mud_dry_color, mud_ash_color, smoothstep(0.45, 0.75, macro));
	mud_col *= mix(0.74, 1.18, fine);
	mud_col = mix(mud_col, mud_wet_color, wet_rim * 0.85);
	mud_col *= mix(0.42, 1.0, v_crevice_ao);

	float eps = 0.08;
	float h_x = fbm((wp + vec2(eps, 0.0)) * world_scale * 2.2);
	float h_z = fbm((wp + vec2(0.0, eps)) * world_scale * 2.2);
	float h_c = fbm(wp * world_scale * 2.2);
	vec2 mud_grad = vec2(h_c - h_x, h_c - h_z) * mud_bump_strength * (1.0 - puddle_mask);

	vec2 r1 = rain_ripples(wp * ripple_scale, TIME);
	vec2 r2 = rain_ripples(wp * ripple_scale * 1.47 + vec2(11.3, 5.7), TIME * 1.15);
	vec2 ripple_grad = (r1 + r2 * 0.65) * 0.18 * rain_intensity * puddle_mask;

	vec3 base_world_n = normalize(mix(v_world_normal, vec3(0.0, 1.0, 0.0), puddle_mask * 0.95));
	vec3 perturbed_world_n = normalize(base_world_n + vec3(mud_grad.x + ripple_grad.x, 0.0, mud_grad.y + ripple_grad.y));
	NORMAL = normalize((VIEW_MATRIX * vec4(perturbed_world_n, 0.0)).xyz);

	float ndotv = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float fresnel = pow(1.0 - ndotv, 4.0);
	vec3 water_col = mix(puddle_water_color, overcast_sky_tint * 0.55, fresnel * 0.65);
	water_col *= mix(0.60, 1.0, v_crevice_ao);

	ALBEDO = mix(mud_col, water_col, puddle_mask);
	float mud_rough = mix(0.86, 0.24, wet_rim);
	ROUGHNESS = mix(mud_rough, 0.05, puddle_mask);
	METALLIC = 0.0;
	SPECULAR = mix(0.35, 0.55, puddle_mask);
}
