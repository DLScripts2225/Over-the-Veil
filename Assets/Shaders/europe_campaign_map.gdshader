shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform float strategic_blend : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D tactical_albedo : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D political_albedo : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D border_mask : filter_linear_mipmap;

varying vec3 local_n;
varying vec3 world_pos;

float hash21(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float vnoise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, f.x), mix(c, d, f.x), f.y);
}

float fbm(vec2 p) {
	float v = 0.0;
	float a = 0.5;
	for (int i = 0; i < 3; i++) {
		v += a * vnoise(p);
		p *= 2.07;
		a *= 0.5;
	}
	return v;
}

void vertex() {
	local_n = NORMAL;
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 tac = texture(tactical_albedo, UV).rgb;
	vec3 pol = texture(political_albedo, UV).rgb;
	vec3 bdr = texture(border_mask, UV).rgb; // R=national ink, G=inner-border shade, B=provincial dashes

	float tac_weight = 1.0 - strategic_blend;
	float slope = 1.0 - clamp(local_n.y, 0.0, 1.0);
	float water_mask = 1.0 - smoothstep(0.02, 0.09, world_pos.y);
	float land_mask = 1.0 - water_mask;

	// Multi-octave procedural micro-detail for zoomed-in 3D terrain
	float micro = fbm(world_pos.xz * 2.4);
	float meadow = fbm(world_pos.xz * 0.75);

	// Grounded physical relief shading: farmland patchwork, rocky slate slopes, snow-dusted crests
	float farm_x = sin(world_pos.x * 1.9 + meadow * 1.6);
	float farm_z = cos(world_pos.z * 2.1 + micro * 1.4);
	float patchwork = smoothstep(-0.3, 0.5, farm_x * farm_z);
	float flat_mask = clamp(1.0 - slope * 5.0, 0.0, 1.0) * clamp(1.0 - (world_pos.y - 0.15) * 1.2, 0.0, 1.0);
	vec3 land_col = mix(tac, tac * mix(0.91, 1.07, patchwork), flat_mask * 0.42 * tac_weight);
	land_col *= mix(0.93, 1.07, micro);

	float rock_mask = smoothstep(0.14, 0.42, slope);
	vec3 rock_col = vec3(0.41, 0.39, 0.36) * mix(0.86, 1.12, micro);
	land_col = mix(land_col, rock_col, rock_mask * 0.70);

	float ridge_tip = smoothstep(1.38, 1.68, world_pos.y) * smoothstep(0.54, 0.80, micro) * smoothstep(0.08, 0.28, slope);
	land_col = mix(land_col, vec3(0.79, 0.81, 0.83), ridge_tip * 0.42);

	// Subtle animated water shimmer in tactical view (organic noise avoids checkerboard artifacts)
	float wave = (fbm(world_pos.xz * 0.85 + vec2(TIME * 0.05, -TIME * 0.035)) - 0.5) * 2.0;
	vec3 water_col = tac + vec3(0.015, 0.030, 0.038) * wave * tac_weight;
	vec3 relief_base = mix(land_col, water_col, water_mask);

	// Border channels: crisp national ink, subtle inner-border ribbon, dashed provincial dividers
	float nat_ink = clamp(bdr.r, 0.0, 1.0);
	float inner_shade = clamp(bdr.g, 0.0, 1.0);
	float prov_dash = clamp(bdr.b, 0.0, 1.0);

	// Tactical view retains subtle border ink for orientation
	vec3 tac_out = mix(relief_base, vec3(0.12, 0.09, 0.07), (nat_ink * 0.58 + prov_dash * 0.30) * land_mask);
	tac_out = mix(tac_out, mix(tac_out, pol, 0.26), inner_shade * 0.45 * land_mask);

	// Strategic view: vintage military-atlas tinting OVER physical relief (never smothers mountains/rivers)
	float lum = dot(relief_base, vec3(0.299, 0.587, 0.114));
	vec3 tinted_land = mix(relief_base, pol * mix(0.62, 1.28, clamp(lum * 1.55, 0.0, 1.0)), 0.36 + inner_shade * 0.36);
	vec3 strategic_base = mix(tinted_land, mix(relief_base, pol, 0.42), water_mask);
	vec3 strategic_out = mix(strategic_base, vec3(0.09, 0.07, 0.06), clamp(nat_ink * 0.90 + prov_dash * 0.45, 0.0, 1.0) * land_mask);

	vec3 col = mix(tac_out, strategic_out, strategic_blend);

	// Procedural normal perturbation using matching frequency finite differences
	float nx_land = (fbm((world_pos.xz + vec2(0.08, 0.0)) * 2.4) - micro) * 2.0;
	float nz_land = (fbm((world_pos.xz + vec2(0.0, 0.08)) * 2.4) - micro) * 2.0;
	float w_eps = (fbm(world_pos.xz * 0.85 + vec2(0.08 + TIME * 0.05, -TIME * 0.035)) - 0.5) * 2.0;
	float nx_water = (w_eps - wave) * 0.45;
	float nz_water = (w_eps - wave) * -0.35;
	float nx = mix(nx_land, nx_water, water_mask);
	float nz = mix(nz_land, nz_water, water_mask);
	vec3 perturbed_n = normalize(local_n + vec3(nx, 0.0, nz) * tac_weight * 0.36);
	NORMAL = normalize(mix(NORMAL, (VIEW_MATRIX * vec4(perturbed_n, 0.0)).xyz, tac_weight * 0.55));
	col *= 1.0 - tac_weight * slope * land_mask * 0.28;

	// Soft atmospheric distance haze in low-altitude 3D view
	float cam_dist = length(VERTEX);
	float haze = smoothstep(30.0, 86.0, cam_dist) * tac_weight * 0.22;
	col = mix(col, vec3(0.56, 0.64, 0.72), haze);

	ALBEDO = col;
	// Restrained emission keeps directional sunlight & physical hillshading dimensional in strategic view
	EMISSION = col * (strategic_blend * 0.14);
	ROUGHNESS = mix(mix(0.86, 0.93, strategic_blend), mix(0.24, 0.72, strategic_blend), water_mask);
	SPECULAR = mix(mix(0.24, 0.08, strategic_blend), mix(0.65, 0.18, strategic_blend), water_mask);
}
