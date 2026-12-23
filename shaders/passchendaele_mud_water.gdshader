shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

group_uniforms Mud_Colors;
uniform vec3 mud_dry_color : source_color = vec3(0.20, 0.16, 0.12);
uniform vec3 mud_wet_color : source_color = vec3(0.075, 0.06, 0.045);
uniform vec3 mud_ash_color : source_color = vec3(0.14, 0.13, 0.12);
uniform vec3 puddle_water_color : source_color = vec3(0.035, 0.04, 0.045);
uniform vec3 overcast_sky_tint : source_color = vec3(0.32, 0.36, 0.40);

group_uniforms Ground_Tiles;
// Layers: churned mud, trampled earth, rubble, dead grass (Tools/AssetPipeline/ground). Colour is a tint, alpha is height.
uniform sampler2DArray ground_colour : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray ground_normal : filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D ground_noise : filter_linear, repeat_disable; // the three fbm() values of fragment(), made once by GroundNoise.cs
uniform float ground_noise_half = 0.0; // metres it reaches from the middle of the field; 0 = work everything out here
uniform vec3 dead_grass_color : source_color = vec3(0.27, 0.25, 0.20);
uniform float tile_metres : hint_range(1.0, 12.0) = 4.0;
uniform float grass_amount : hint_range(0.0, 1.0) = 0.4;
uniform float rubble_amount : hint_range(0.0, 1.0) = 0.3;
uniform float relief : hint_range(0.0, 2.0) = 1.0;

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
varying float v_trample;
varying float v_grass;

// Whole-number hashing: the usual fract() version loses precision and tears the noise along straight lines.
uint scramble(uint n) {
	n = (n ^ (n >> 15u)) * 2246822519u;
	n = (n ^ (n >> 13u)) * 3266489917u;
	return n ^ (n >> 16u);
}

uint cell_id(vec2 cell) {
	ivec2 c = ivec2(cell);
	return scramble(uint(c.x) * 1597334677u ^ uint(c.y) * 3812015801u);
}

float hash21(vec2 cell) {
	return float(cell_id(cell) & 65535u) / 65535.0;
}

vec2 hash22(vec2 cell) {
	uint n = cell_id(cell);
	return vec2(float(n & 65535u), float(n >> 16u)) / 65535.0;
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
	v_trample = clamp(1.0 - COLOR.g, 0.0, 1.0);
	v_grass = clamp(1.0 - COLOR.a, 0.0, 1.0);
}

void fragment() {
	vec2 wp = v_world_pos.xz;

	float macro, height, patches;
	if (max(abs(wp.x), abs(wp.y)) < ground_noise_half - 0.1) {
		vec3 noise = textureLod(ground_noise, wp / (2.0 * ground_noise_half) + 0.5, 0.0).rgb;
		macro = noise.r;
		height = noise.g;
		patches = noise.b;
	} else {
		macro = fbm(wp * world_scale * 0.25);
		height = fbm(wp * world_scale);
		patches = fbm(wp * 0.11 + vec2(71.0, 13.0));
	}
	float horizon_fade = 1.0 - smoothstep(48.0, 92.0, length(wp));

	// How much of each ground lies here; the higher surface wins, so stones and tufts poke out of the mud.
	float bare = clamp(v_trample + (1.0 - v_crevice_ao), 0.0, 1.0);
	vec4 share = vec4(0.55);
	share.y = smoothstep(0.35, 0.62, macro) * 0.75 + v_trample * 0.35;
	share.z = smoothstep(0.70 - rubble_amount * 0.34, 0.86 - rubble_amount * 0.34, patches) * 0.95;
	share.w = smoothstep(0.72 - grass_amount * 0.42, 0.88 - grass_amount * 0.42, 1.0 - patches + v_grass * 0.15) * (1.0 - bare) * 1.05;

	vec2 near_uv = wp / tile_metres;
	vec2 far_uv = mat2(vec2(0.819, 0.574), vec2(-0.574, 0.819)) * wp / (tile_metres * 3.7) + vec2(0.37, 0.11); // turned and larger: hides the tiling
	vec2 near_dx = dFdx(near_uv), near_dy = dFdy(near_uv), far_dx = dFdx(far_uv), far_dy = dFdy(far_uv);
	vec4 tex[4];
	vec4 weight;
	float top = 0.0;
	for (int i = 0; i < 4; i++) {
		tex[i] = texture(ground_colour, vec3(near_uv, float(i)));
		weight[i] = share[i] > 0.01 ? share[i] + tex[i].a * 0.55 : 0.0;
		top = max(top, weight[i]);
	}
	weight = max(weight - (top - 0.16), 0.0);
	weight /= weight.x + weight.y + weight.z + weight.w;

	vec4 ground = vec4(0.0);
	vec3 ground_n = vec3(0.0);
	vec3 broad = vec3(0.0);
	for (int i = 0; i < 4; i++) {
		if (weight[i] <= 0.0) continue;
		ground += tex[i] * weight[i];
		ground_n += textureGrad(ground_normal, vec3(near_uv, float(i)), near_dx, near_dy).xyz * weight[i];
		broad += textureGrad(ground_colour, vec3(far_uv, float(i)), far_dx, far_dy).rgb * weight[i];
	}

	float slope_mask = smoothstep(0.76, 0.96, v_world_normal.y);
	float basin_height = mix(height, macro, 0.45) - v_puddle_hint * 0.24 + (ground.a - 0.45) * 0.13; // water fills the prints first
	float puddle_mask = (1.0 - smoothstep(puddle_level - puddle_edge_softness, puddle_level + puddle_edge_softness, basin_height)) * slope_mask * horizon_fade;
	float wet_rim = (1.0 - smoothstep(puddle_level, puddle_level + wet_rim_width, basin_height)) * slope_mask * (0.35 + 0.65 * horizon_fade);

	vec3 soil = mix(mud_dry_color, mud_ash_color, smoothstep(0.45, 0.75, macro));
	vec3 mud_col = soil * (weight.x * 0.80 + weight.y * 1.10 + weight.z * 1.15) + dead_grass_color * weight.w;
	mud_col = mix(mud_col, mix(mud_wet_color, mud_col * 0.45, weight.z + weight.w), wet_rim * 0.85);
	vec3 tint = ground.rgb * 2.38 * mix(vec3(1.0), broad * 2.38, 0.45); // the tiles average 0.42
	tint = mix(vec3(dot(tint, vec3(0.30, 0.59, 0.11))), tint, 0.65); // weathered: everything takes on the colour of the mud
	mud_col *= tint * 1.55;
	mud_col *= mix(0.42, 1.0, v_crevice_ao);

	vec2 mud_grad = (ground_n.xy - 0.5) * 2.0 * relief * mud_bump_strength * 2.6 * (1.0 - puddle_mask);

	vec2 ripple_grad = vec2(0.0);
	if (puddle_mask > 0.01 && length(v_world_pos - CAMERA_POSITION_WORLD) < 70.0) { // costly, and too small to see from afar
		vec2 r1 = rain_ripples(wp * ripple_scale, TIME);
		vec2 r2 = rain_ripples(wp * ripple_scale * 1.47 + vec2(11.3, 5.7), TIME * 1.15);
		ripple_grad = (r1 + r2 * 0.65) * 0.18 * rain_intensity * puddle_mask;
	}

	vec3 base_world_n = normalize(mix(v_world_normal, vec3(0.0, 1.0, 0.0), puddle_mask * 0.95));
	vec3 perturbed_world_n = normalize(base_world_n + vec3(mud_grad.x + ripple_grad.x, 0.0, mud_grad.y + ripple_grad.y));
	NORMAL = normalize((VIEW_MATRIX * vec4(perturbed_world_n, 0.0)).xyz);

	float ndotv = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float fresnel = pow(1.0 - ndotv, 4.0);
	vec3 water_col = mix(puddle_water_color, overcast_sky_tint * 0.55, fresnel * 0.65);
	water_col *= mix(0.60, 1.0, v_crevice_ao);

	ALBEDO = mix(mud_col, water_col, puddle_mask);
	float mud_rough = mix(ground_n.z, ground_n.z * 0.44, wet_rim);
	ROUGHNESS = mix(mud_rough, 0.05, puddle_mask);
	METALLIC = 0.0;
	SPECULAR = mix(0.35, 0.55, puddle_mask);
}
