shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform float strategic_blend : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D tactical_albedo : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D political_albedo : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D border_mask : filter_linear_mipmap;

uniform float paper_grain_strength : hint_range(0.0, 0.25) = 0.085;
uniform float contour_strength : hint_range(0.0, 0.6) = 0.26;
uniform float coast_foam_strength : hint_range(0.0, 1.0) = 0.68;
uniform float wave_normal_strength : hint_range(0.0, 1.0) = 0.48;
uniform float river_gloss : hint_range(0.04, 0.5) = 0.14;
uniform float hatch_strength : hint_range(0.0, 1.0) = 0.52;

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

float ridged_fbm(vec2 p) {
	float v = 0.0;
	float a = 0.55;
	for (int i = 0; i < 3; i++) {
		float n = vnoise(p);
		float r = 1.0 - abs(n * 2.0 - 1.0);
		v += a * r * r;
		p *= 2.11;
		a *= 0.48;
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
	vec4 bdr = texture(border_mask, UV); // R=national ink, G=inner-border hatch ribbon, B=provincial dashes, A=recessed river channel

	float tac_weight = 1.0 - strategic_blend;
	float normal_weight = mix(1.0, 0.52, strategic_blend); // Keep Alps/Carpathians sharply sculpted at all zooms
	float slope = 1.0 - clamp(local_n.y, 0.0, 1.0);

	float river_raw = clamp(bdr.a, 0.0, 1.0);
	float ocean_mask = (1.0 - smoothstep(0.015, 0.088, world_pos.y)) * (1.0 - smoothstep(0.02, 0.16, river_raw));
	float river_mask = river_raw * (1.0 - ocean_mask);
	float land_mask = clamp(1.0 - ocean_mask - river_mask, 0.0, 1.0);
	float water_any = clamp(ocean_mask + river_mask, 0.0, 1.0);

	// Procedural micro-detail, forest canopy clusters, and ridged alpine texture
	float micro = fbm(world_pos.xz * 2.5);
	float meadow = fbm(world_pos.xz * 0.72);
	float forest_n = fbm(world_pos.xz * 0.52 + vec2(4.2, -2.7));
	float canopy = ridged_fbm(world_pos.xz * 3.8 + vec2(-1.3, 3.1));
	float alpine_ridge = ridged_fbm(world_pos.xz * 1.65);

	// Paper/linen cartographic grain for warm tactile war-room map feel
	float paper_fib = (fbm(world_pos.xz * 6.5) - 0.5) * 0.7 + (hash21(floor(world_pos.xz * 28.0)) - 0.5) * 0.3;
	float paper_mod = 1.0 + paper_fib * paper_grain_strength * mix(0.55, 1.25, strategic_blend);

	// Height-blended farmland patchwork + organic forest clusters
	float farm_x = sin(world_pos.x * 1.85 + meadow * 1.5);
	float farm_z = cos(world_pos.z * 2.05 + micro * 1.3);
	float patchwork = smoothstep(-0.3, 0.5, farm_x * farm_z);
	float flat_mask = clamp(1.0 - slope * 5.0, 0.0, 1.0) * clamp(1.0 - (world_pos.y - 0.16) * 1.25, 0.0, 1.0);
	vec3 land_col = mix(tac, tac * mix(0.90, 1.08, patchwork), flat_mask * 0.42 * tac_weight);
	land_col *= mix(0.92, 1.08, micro);

	float forest_mask = smoothstep(0.50, 0.72, forest_n) * smoothstep(0.18, 0.30, world_pos.y) * smoothstep(0.95, 0.52, world_pos.y) * land_mask;
	vec3 forest_col = vec3(0.12, 0.19, 0.11) * mix(0.78, 1.22, canopy);
	land_col = mix(land_col, forest_col, forest_mask * 0.46);

	// Alpine rock & snow crests
	float rock_mask = smoothstep(0.13, 0.38, slope);
	vec3 rock_col = vec3(0.39, 0.37, 0.34) * mix(0.82, 1.18, alpine_ridge);
	land_col = mix(land_col, rock_col, rock_mask * 0.74);

	float ridge_tip = smoothstep(1.30, 1.66, world_pos.y) * smoothstep(0.45, 0.80, alpine_ridge) * smoothstep(0.06, 0.28, slope);
	land_col = mix(land_col, vec3(0.82, 0.84, 0.86), ridge_tip * 0.52);

	// Anti-aliased topographic contour lines
	float contour_val = world_pos.y * 5.2;
	float contour_dist = abs(fract(contour_val - 0.5) - 0.5);
	float contour_fw = max(fwidth(contour_val), 0.008);
	float contour_line = 1.0 - smoothstep(contour_fw * 0.6, contour_fw * 1.9, contour_dist);
	float elev_fade = smoothstep(0.18, 0.34, world_pos.y) * land_mask;
	float major_val = world_pos.y * 1.7333;
	float major_dist = abs(fract(major_val - 0.5) - 0.5);
	float major_fw = max(fwidth(major_val), 0.006);
	float major_line = 1.0 - smoothstep(major_fw * 0.55, major_fw * 1.7, major_dist);
	vec3 contour_ink = vec3(0.16, 0.12, 0.08);
	land_col = mix(land_col, contour_ink, (contour_line * 0.55 + major_line * 0.75) * elev_fade * contour_strength);

	// Ocean bathymetry + dual-frequency animated waves + coastal foam
	float w1 = fbm(world_pos.xz * 0.75 + vec2(TIME * 0.055, -TIME * 0.032));
	float w2 = fbm(world_pos.xz * 1.85 + vec2(-TIME * 0.042, TIME * 0.048));
	float wave = ((w1 * 0.6 + w2 * 0.4) - 0.5) * 2.0;
	vec3 deep_tint = vec3(0.06, 0.14, 0.21);
	vec3 ocean_col = mix(tac, mix(deep_tint, tac * 1.12, w1), 0.35);
	ocean_col += vec3(0.022, 0.044, 0.058) * wave * mix(1.0, 0.55, strategic_blend);

	// Coastal surf / foam ribbon hugging ocean shorelines only (suppressed along inland rivers)
	float shore_band = smoothstep(0.022, 0.068, world_pos.y) * (1.0 - smoothstep(0.068, 0.135, world_pos.y)) * (1.0 - smoothstep(0.0, 0.12, river_raw));
	float foam_break = smoothstep(0.32, 0.74, fbm(world_pos.xz * 2.9 + vec2(TIME * 0.06, -TIME * 0.04)));
	float surf_pulse = 0.78 + 0.22 * sin(world_pos.y * 95.0 - TIME * 1.8 + w1 * 4.0);
	float foam = shore_band * foam_break * surf_pulse * coast_foam_strength;
	ocean_col = mix(ocean_col, vec3(0.76, 0.84, 0.86), clamp(foam, 0.0, 0.82));

	// Recessed reflective rivers (deep slate-blue channel with smooth animated shimmer)
	float r_flow = fbm(world_pos.xz * 2.4 + vec2(TIME * 0.08, TIME * 0.05));
	vec3 river_col = mix(vec3(0.06, 0.15, 0.25), vec3(0.14, 0.29, 0.40), r_flow);
	vec3 river_bank_shade = land_col * 0.76;
	float bank_rim = smoothstep(0.05, 0.35, river_mask) * (1.0 - smoothstep(0.35, 0.78, river_mask));
	vec3 relief_base = mix(land_col, ocean_col, ocean_mask);
	relief_base = mix(relief_base, river_bank_shade, bank_rim * 0.45 * (1.0 - ocean_mask));
	relief_base = mix(relief_base, river_col, river_mask * 0.94);

	// Border channels: national sepia ink, hatched inner ribbon, dashed provincial borders
	float nat_ink = clamp(bdr.r, 0.0, 1.0);
	float inner_shade = clamp(bdr.g, 0.0, 1.0);
	float prov_dash = clamp(bdr.b, 0.0, 1.0);

	// Crisp diagonal cartographic ink hatching inside national borders
	float hatch_phase = (world_pos.x + world_pos.z) * 14.5;
	float hatch_wave = smoothstep(0.35, 0.85, sin(hatch_phase));
	float hatch_mask = inner_shade * hatch_wave * land_mask * hatch_strength;

	vec3 ink_col = vec3(0.10, 0.07, 0.05);
	vec3 border_col = clamp(pol * 1.35 + vec3(0.05), 0.0, 1.0);
	vec3 tac_out = mix(relief_base, border_col, inner_shade * 0.68 * land_mask);
	tac_out = mix(tac_out, ink_col, clamp(nat_ink * 0.85 + prov_dash * 0.34 + hatch_mask * 0.24, 0.0, 1.0) * land_mask);

	// Strategic view: vintage military-atlas tinting OVER physical relief + paper grain + vivid color-coded borders
	float lum = dot(relief_base, vec3(0.299, 0.587, 0.114));
	vec3 tinted_land = mix(relief_base, pol * mix(0.62, 1.32, clamp(lum * 1.55, 0.0, 1.0)), 0.44 + inner_shade * 0.34);
	tinted_land = mix(tinted_land, border_col, inner_shade * 0.78 * land_mask);
	tinted_land = mix(tinted_land, river_col, river_mask * 0.88);
	vec3 strategic_ocean = mix(ocean_col, pol, 0.28);
	strategic_ocean = mix(strategic_ocean, vec3(0.76, 0.84, 0.86), clamp(foam * 0.85, 0.0, 0.72));
	vec3 strategic_base = mix(tinted_land, strategic_ocean, ocean_mask);
	vec3 strategic_out = mix(strategic_base, ink_col, clamp(nat_ink * 0.94 + prov_dash * 0.48 + hatch_mask * 0.32, 0.0, 1.0) * land_mask);

	vec3 col = mix(tac_out, strategic_out, strategic_blend);
	col *= mix(1.0, paper_mod, 1.0 - water_any * 0.75);

	// Normal perturbation: keep sculpted Alps strong even at strategic zoom + wave normals on sea/rivers
	float eps = 0.085;
	float h_land = micro * 0.55 + alpine_ridge * smoothstep(0.55, 1.25, world_pos.y) * 1.25 + canopy * forest_mask * 0.35;
	float h_land_x = fbm((world_pos.xz + vec2(eps, 0.0)) * 2.5) * 0.55 + ridged_fbm((world_pos.xz + vec2(eps, 0.0)) * 1.65) * smoothstep(0.55, 1.25, world_pos.y) * 1.25;
	float h_land_z = fbm((world_pos.xz + vec2(0.0, eps)) * 2.5) * 0.55 + ridged_fbm((world_pos.xz + vec2(0.0, eps)) * 1.65) * smoothstep(0.55, 1.25, world_pos.y) * 1.25;
	float nx_land = (h_land_x - h_land) * 2.8;
	float nz_land = (h_land_z - h_land) * 2.8;

	float w_eps_x = fbm((world_pos.xz + vec2(0.11, 0.0)) * 1.85 + vec2(-TIME * 0.042, TIME * 0.048));
	float w_eps_z = fbm((world_pos.xz + vec2(0.0, 0.11)) * 1.85 + vec2(-TIME * 0.042, TIME * 0.048));
	float nx_water = (w_eps_x - w2) * 2.6 * wave_normal_strength;
	float nz_water = (w_eps_z - w2) * 2.6 * wave_normal_strength;

	float nx = mix(nx_land, nx_water, water_any);
	float nz = mix(nz_land, nz_water, water_any);
	vec3 perturbed_n = normalize(local_n + vec3(nx, 0.0, nz) * mix(normal_weight * 0.42, 0.58, water_any));
	NORMAL = normalize(mix(NORMAL, (VIEW_MATRIX * vec4(perturbed_n, 0.0)).xyz, mix(0.60 * normal_weight, 0.72, water_any)));

	col *= 1.0 - slope * land_mask * mix(0.28, 0.18, strategic_blend);

	// Soft atmospheric distance haze in low-altitude 3D view
	float cam_dist = length(VERTEX);
	float haze = smoothstep(32.0, 88.0, cam_dist) * tac_weight * 0.18;
	col = mix(col, vec3(0.54, 0.61, 0.69), haze);

	ALBEDO = col;
	// Subtle self-illumination keeps parchment readable while preserving directional relief shadows
	EMISSION = col * (strategic_blend * 0.10);

	float land_rough = mix(0.84, 0.92, strategic_blend) + forest_mask * 0.05;
	float ocean_rough = mix(0.18, 0.30, strategic_blend) + foam * 0.52;
	float rough = mix(land_rough, ocean_rough, ocean_mask);
	rough = mix(rough, river_gloss, river_mask);
	ROUGHNESS = clamp(rough, 0.06, 0.98);

	float spec = mix(mix(0.22, 0.10, strategic_blend), mix(0.72, 0.52, strategic_blend), ocean_mask);
	spec = mix(spec, 0.80, river_mask);
	SPECULAR = spec;
}
