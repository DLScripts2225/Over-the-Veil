shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform float strategic_blend : hint_range(0.0, 1.0) = 0.0;
uniform sampler2D tactical_albedo : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D political_albedo : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D border_mask : filter_linear_mipmap;
// Slope in x and z, distance to the shore (positive on land), water gathered: see MapRelief.
uniform sampler2D relief_map : filter_linear_mipmap_anisotropic, repeat_disable;

// The selected army's movement left on arrival (r) and how deep a point lies in an enemy army's reach (g): see MapReachOverlay.
uniform sampler2D reach_map : filter_linear, repeat_disable;
uniform bool show_reach = false;

uniform float paper_grain_strength : hint_range(0.0, 0.25) = 0.045;
uniform float contour_strength : hint_range(0.0, 0.6) = 0.08;
uniform float coast_foam_strength : hint_range(0.0, 1.0) = 0.42;
uniform float wave_normal_strength : hint_range(0.0, 1.0) = 0.44;
uniform float river_gloss : hint_range(0.04, 0.5) = 0.14;
uniform float hatch_strength : hint_range(0.0, 1.0) = 0.16;

varying vec3 world_pos;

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
	for (int i = 0; i < 4; i++) {
		v += a * vnoise(p);
		p *= 2.07;
		a *= 0.5;
	}
	return v;
}

float ridged_fbm(vec2 p) {
	float v = 0.0;
	float a = 0.55;
	for (int i = 0; i < 4; i++) {
		float n = vnoise(p);
		float r = 1.0 - abs(n * 2.0 - 1.0);
		v += a * r * r;
		p *= 2.11;
		a *= 0.48;
	}
	return v;
}

// Fields as irregular plots that meet in hedgerows: (plot id, hedge).
vec2 farm_plots(vec2 p) {
	p += (vec2(vnoise(p * 0.35), vnoise(p * 0.35 + 17.3)) - 0.5) * 1.6;
	vec2 cell = floor(p);
	float nearest = 9.0;
	float second = 9.0;
	vec2 owner = cell;
	for (int y = -1; y <= 1; y++) {
		for (int x = -1; x <= 1; x++) {
			vec2 c = cell + vec2(float(x), float(y));
			vec2 d = abs(c + 0.18 + 0.64 * hash22(c) - p);
			float dist = max(d.x, d.y) * 0.75 + min(d.x, d.y) * 0.45; // squarish, like ploughed land
			if (dist < nearest) {
				second = nearest;
				nearest = dist;
				owner = c;
			} else {
				second = min(second, dist);
			}
		}
	}
	float width = max(fwidth(p.x) + fwidth(p.y), 0.04);
	return vec2(hash21(owner), (1.0 - smoothstep(0.02, 0.02 + width, second - nearest)) * min(1.0, 0.09 / width));
}

// A line of constant width on screen where a value crosses zero.
float zero_line(float value, float width) {
	return 1.0 - smoothstep(width - 0.7, width + 0.7, abs(value) / max(fwidth(value), 0.00001));
}

vec2 reach_at(vec2 uv) { // averaged, so the grid the rules work on does not show
	vec2 d = 0.5 / vec2(textureSize(reach_map, 0));
	return 0.25 * (texture(reach_map, uv + d).rg + texture(reach_map, uv - d).rg
			+ texture(reach_map, uv + vec2(d.x, -d.y)).rg + texture(reach_map, uv + vec2(-d.x, d.y)).rg);
}

void vertex() {
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec3 tac = texture(tactical_albedo, UV).rgb;
	vec3 pol = texture(political_albedo, UV).rgb;
	vec4 bdr = texture(border_mask, UV); // R=border line, G=band inside it, B=front (0.5 on the line), A=river corridor: see MapTerritory

	float tac_weight = 1.0 - strategic_blend;
	float normal_weight = mix(1.0, 0.84, strategic_blend); // Keep Alps/Carpathians sharply sculpted at all zooms
	vec4 relief = texture(relief_map, UV);
	vec3 n_unit = normalize(vec3(-relief.x, 1.0, -relief.y));
	float shore = relief.z + (fbm(world_pos.xz * 5.0) - 0.5) * 0.05;
	float slope = 1.0 - clamp(n_unit.y, 0.0, 1.0);

	// Crisp ocean vs land mask based strictly on elevation
	float river_raw = clamp(bdr.a, 0.0, 1.0);
	float ocean_mask = 1.0 - smoothstep(-0.012, 0.012, shore);
	float river_mask = river_raw * (1.0 - ocean_mask);
	float land_mask = clamp(1.0 - ocean_mask, 0.0, 1.0);
	float water_any = clamp(ocean_mask, 0.0, 1.0);

	// Procedural world-space detail
	float micro = fbm(world_pos.xz * 2.8);
	float meadow = fbm(world_pos.xz * 0.58 + vec2(1.4, -0.8));
	float forest_n = fbm(world_pos.xz * 0.48 + vec2(4.2, -2.7));
	float canopy = ridged_fbm(world_pos.xz * 4.4 + vec2(-1.3, 3.1));
	float rock_grain = fbm(vec2(world_pos.x + world_pos.z * 0.7, world_pos.y * 1.2 + world_pos.z * 0.5) * 6.0);

	// Subtle paper/linen cartographic texture in overview mode
	float paper_fib = (fbm(world_pos.xz * 6.5) - 0.5) * 0.7 + (hash21(floor(world_pos.xz * 28.0)) - 0.5) * 0.3;
	float paper_mod = 1.0 + paper_fib * paper_grain_strength * mix(0.4, 1.15, strategic_blend);

	// 1. Crisp agricultural patchwork fields (two rotated scales) with dark hedgerows
	vec2 fields = farm_plots(world_pos.xz * 1.35);
	float plot_id = mix(fields.x, meadow, 0.35);
	float hedge = fields.y;

	vec3 lush_green = vec3(0.20, 0.32, 0.14);
	vec3 sage_meadow = vec3(0.26, 0.38, 0.19);
	vec3 wheat_tan = vec3(0.68, 0.58, 0.42);
	vec3 warm_ochre = vec3(0.54, 0.45, 0.31);
	vec3 plot_col = mix(lush_green, sage_meadow, smoothstep(0.15, 0.52, plot_id));
	plot_col = mix(plot_col, wheat_tan, smoothstep(0.56, 0.76, plot_id) * 0.86);
	plot_col = mix(plot_col, warm_ochre, smoothstep(0.76, 0.95, plot_id) * 0.88);
	plot_col = mix(plot_col, vec3(0.08, 0.14, 0.06), hedge * 0.68);

	float coast_fade = smoothstep(0.05, 0.35, shore);
	float flat_mask = clamp(1.0 - slope * 5.2, 0.0, 1.0) * clamp(1.0 - (world_pos.y - 0.18) * 1.35, 0.0, 1.0) * coast_fade * land_mask;
	vec3 land_col = mix(tac, mix(tac * 0.92, plot_col, 0.84), flat_mask * mix(0.84, 0.74, strategic_blend));
	land_col *= mix(0.90, 1.10, micro * 0.6 + meadow * 0.4);

	// Sandy & marshy coastal foreshore variation (strictly on land above waterline)
	float marsh_n = fbm(world_pos.xz * 0.65 + vec2(-3.1, 5.7));
	float foreshore = (1.0 - smoothstep(0.02, 0.16, shore)) * land_mask;
	vec3 sand_col = vec3(0.58, 0.52, 0.39);
	vec3 marsh_col = vec3(0.22, 0.28, 0.19);
	vec3 coast_col = mix(marsh_col, sand_col, smoothstep(0.32, 0.68, marsh_n));
	land_col = mix(land_col, coast_col, foreshore * 0.48);

	// 2. Dense deciduous & evergreen forests with crown micro-shadowing
	float forest_mask = smoothstep(0.44, 0.68, forest_n) * smoothstep(0.14, 0.26, world_pos.y) * land_mask;
	// Dark forest cloaks the lower slopes of every range up to an uneven tree line.
	float tree_line = 1.02 + (meadow - 0.5) * 0.7;
	forest_mask = max(forest_mask, smoothstep(0.34, 0.55, world_pos.y) * smoothstep(0.05, 0.14, slope) * land_mask * 0.95);
	forest_mask *= 1.0 - smoothstep(tree_line - 0.12, tree_line + 0.12, world_pos.y);
	float crown = ridged_fbm(world_pos.xz * 7.2 + vec2(2.1, -1.7));
	float evergreen_w = smoothstep(0.28, 0.72, world_pos.y) * 0.65 + smoothstep(-8.0, 14.0, world_pos.x) * 0.25;
	vec3 forest_evergreen = vec3(0.05, 0.10, 0.055);
	vec3 forest_deciduous = vec3(0.12, 0.20, 0.095);
	vec3 forest_base = mix(forest_deciduous, forest_evergreen, clamp(evergreen_w, 0.0, 1.0));
	vec3 forest_col = forest_base * mix(0.72, 1.38, smoothstep(0.20, 0.85, canopy * 0.55 + crown * 0.45));
	land_col = mix(land_col, forest_col, forest_mask * mix(0.78, 0.64, strategic_blend));
	land_col *= 1.0 - (1.0 - crown) * forest_mask * 0.32;

	// 3. Bare rock above the trees and on steep faces, scree in the gullies, snow on the heights
	float ragged = (micro - 0.5) * 0.5 + (rock_grain - 0.5) * 0.35;
	float rock_mask = smoothstep(tree_line + 0.05, tree_line + 0.45, world_pos.y + ragged);
	rock_mask = max(rock_mask, smoothstep(0.40, 0.52, slope + ragged * 0.12) * smoothstep(0.7, 1.0, world_pos.y));
	vec3 rock_col = mix(vec3(0.115, 0.112, 0.112), vec3(0.255, 0.245, 0.235), smoothstep(0.25, 0.75, rock_grain));
	rock_col = mix(rock_col, vec3(0.21, 0.19, 0.16), smoothstep(0.22, 0.42, relief.w) * 0.6);
	land_col = mix(land_col, rock_col, rock_mask * 0.92);

	// Snow lies thickest where the ground is gentle and on slopes turned away from the sun; steep faces stay bare.
	float shaded = clamp(0.5 - 0.5 * dot(n_unit, normalize(vec3(-0.6, 0.0, 0.62))) * 1.6, 0.0, 1.0);
	float snow_line = 1.42 - shaded * 0.25;
	float snow_mask = smoothstep(snow_line, snow_line + 0.28, world_pos.y + ragged * 0.8);
	snow_mask *= 1.0 - smoothstep(0.46, 0.56, slope + (rock_grain - 0.5) * 0.3) * 0.75;
	vec3 snow_col = mix(vec3(0.72, 0.77, 0.84), vec3(0.92, 0.94, 0.96), smoothstep(0.3, 0.7, micro));
	land_col = mix(land_col, snow_col, snow_mask * 0.95);

	// 4. Subtle darkened riparian valley banks under natural 3D rivers
	float bank_rim = smoothstep(0.04, 0.40, river_mask) * (1.0 - ocean_mask);
	land_col = mix(land_col, land_col * 0.72, bank_rim * 0.42);

	// Very subtle topographic contours
	float contour_val = world_pos.y * 5.2;
	float contour_dist = abs(fract(contour_val - 0.5) - 0.5);
	float contour_fw = max(fwidth(contour_val), 0.008);
	float contour_line = 1.0 - smoothstep(contour_fw * 0.6, contour_fw * 1.9, contour_dist);
	float elev_fade = smoothstep(0.20, 0.36, world_pos.y) * land_mask * (1.0 - snow_mask * 0.8);
	vec3 contour_ink = vec3(0.14, 0.11, 0.08);
	land_col = mix(land_col, contour_ink, contour_line * elev_fade * contour_strength);

	// 5. Soft coastal transitions & tactile bathymetry ocean with wind-chop
	float w1 = fbm(world_pos.xz * 0.72 + vec2(TIME * 0.05, -TIME * 0.03));
	float w2 = fbm(world_pos.xz * 1.9 + vec2(-TIME * 0.04, TIME * 0.045));
	float chop = fbm(world_pos.xz * 4.8 + vec2(TIME * 0.03, TIME * 0.04));
	float wave = ((w1 * 0.45 + w2 * 0.35 + chop * 0.20) - 0.5) * 2.0;
	vec3 deep_tint = vec3(0.05, 0.13, 0.21);
	vec3 shallow_tint = vec3(0.18, 0.40, 0.48);
	vec3 ocean_col = mix(tac, mix(deep_tint, shallow_tint, smoothstep(-0.9, 0.0, shore)), 0.42);
	ocean_col += vec3(0.028, 0.050, 0.064) * wave * mix(1.0, 0.78, strategic_blend);

	float shore_band = smoothstep(-0.16, -0.03, shore) * (1.0 - smoothstep(-0.01, 0.02, shore)) * (1.0 - smoothstep(0.0, 0.12, river_raw));
	float foam_break = smoothstep(0.36, 0.78, fbm(world_pos.xz * 2.6 + vec2(TIME * 0.05, -TIME * 0.035)));
	float foam = shore_band * foam_break * coast_foam_strength;
	ocean_col = mix(ocean_col, vec3(0.76, 0.85, 0.88), clamp(foam, 0.0, 0.65));

	vec3 relief_base = mix(land_col, ocean_col, ocean_mask);

	// 6. Delicate dashed + subtle edge-glow faction borders (matching 7xpngx262ae0.png)
	float nat_ink = clamp(bdr.r, 0.0, 1.0);
	float inner_shade = clamp(bdr.g, 0.0, 1.0) * (1.0 - rock_mask * 0.88);
	float front_line = zero_line(bdr.b - 0.5, 3.4) * smoothstep(0.25, 0.6, bdr.g) * land_mask;
	float front_side = (1.0 - smoothstep(0.0, 0.42, abs(bdr.b - 0.5))) * smoothstep(0.02, 0.3, bdr.g) * land_mask;

	float bdr_dash = smoothstep(0.15, 0.45, abs(sin((world_pos.x - world_pos.z) * 5.5)));
	vec3 ink_col = vec3(0.10, 0.08, 0.06);
	vec3 border_col = clamp(pol * 1.48 + vec3(0.08), 0.0, 1.0);
	vec3 bdr_thread_col = mix(ink_col, border_col * 1.15, 0.72);
	float thread_alpha = clamp(nat_ink * mix(0.28, 0.90, bdr_dash), 0.0, 1.0) * land_mask * (1.0 - rock_mask * 0.8);

	// The whole country in its owner's colour, with the fields, woods and rock still showing through
	float ground_lum = dot(relief_base, vec3(0.299, 0.587, 0.114));
	vec3 owned = pol * mix(0.42, 1.65, clamp(ground_lum * 1.9, 0.0, 1.0));
	float own_weight = land_mask * (1.0 - snow_mask * 0.7) * (1.0 - rock_mask * 0.4);
	vec3 tac_out = mix(relief_base, owned, 0.25 * own_weight);
	tac_out = mix(tac_out, border_col, inner_shade * 0.30 * land_mask);
	tac_out = mix(tac_out, bdr_thread_col, thread_alpha * 0.78);

	// Strategic overview tinting keeps terrain relief, farmland grids & craggy Alps vivid
	float lum = dot(relief_base, vec3(0.299, 0.587, 0.114));
	vec3 tinted_land = mix(relief_base, pol * mix(0.68, 1.32, clamp(lum * 1.65, 0.0, 1.0)), (0.36 + inner_shade * 0.18) * (1.0 - snow_mask * 0.85) * land_mask);
	tinted_land = mix(tinted_land, border_col, inner_shade * 0.32 * land_mask);
	vec3 strategic_ocean = mix(ocean_col, pol, 0.24 * (1.0 - smoothstep(-0.55, -0.35, shore)));
	strategic_ocean = mix(strategic_ocean, vec3(0.76, 0.85, 0.88), clamp(foam * 0.75, 0.0, 0.60));
	vec3 strategic_base = mix(tinted_land, strategic_ocean, ocean_mask);
	vec3 strategic_out = mix(strategic_base, bdr_thread_col, thread_alpha * 0.88);

	vec3 col = mix(tac_out, strategic_out, strategic_blend);
	col = mix(col, border_col, front_side * 0.45);
	col = mix(col, vec3(0.03, 0.02, 0.02), front_line * 0.92);
	col *= mix(1.0, paper_mod, 1.0 - water_any * 0.78);

	// 7. World-space & triplanar micro-normal perturbation (matched sample terms!)
	float eps = 0.085;
	float bump = 0.45 + rock_mask * 0.6;
	float nx_land = (fbm((world_pos.xz + vec2(eps, 0.0)) * 2.8) - micro) * 3.2 * bump;
	float nz_land = (fbm((world_pos.xz + vec2(0.0, eps)) * 2.8) - micro) * 3.2 * bump;

	float w_eps_x = fbm((world_pos.xz + vec2(0.11, 0.0)) * 1.9 + vec2(-TIME * 0.04, TIME * 0.045));
	float w_eps_z = fbm((world_pos.xz + vec2(0.0, 0.11)) * 1.9 + vec2(-TIME * 0.04, TIME * 0.045));
	float nx_water = (w_eps_x - w2) * 3.1 * wave_normal_strength;
	float nz_water = (w_eps_z - w2) * 3.1 * wave_normal_strength;

	float nx = mix(nx_land, nx_water, water_any);
	float nz = mix(nz_land, nz_water, water_any);
	vec3 perturbed_n = normalize(n_unit + vec3(nx, 0.0, nz) * mix(normal_weight * 0.48, 0.55, water_any));
	NORMAL = normalize((VIEW_MATRIX * vec4(perturbed_n, 0.0)).xyz);

	col *= 1.0 - smoothstep(0.2, 0.5, relief.w) * smoothstep(0.1, 0.4, slope) * land_mask * 0.25; // gullies

	// Subtle warm-cool atmospheric scattering (kept clear at strategic overview zoom)
	float cam_dist = length(VERTEX);
	float haze = smoothstep(52.0, 145.0, cam_dist) * mix(0.14, 0.02, strategic_blend);
	col = mix(col, vec3(0.58, 0.64, 0.72), haze);

	vec3 painted = vec3(0.0);
	if (show_reach) {
		vec2 reach = reach_at(UV);
		vec3 gold = vec3(1.0, 0.66, 0.10);
		vec3 red = vec3(0.90, 0.05, 0.04);
		float march = smoothstep(-0.05, 0.05, reach.r) * land_mask;
		float march_line = zero_line(reach.r, 2.3) * land_mask;
		float danger = smoothstep(-0.02, 0.02, reach.g);
		float danger_line = zero_line(reach.g, 2.3);
		col *= mix(mix(1.0, 0.66, land_mask), 1.08, march); // ground out of reach falls back
		col = mix(col, red, danger * 0.17);
		col = mix(col, gold, march_line);
		col = mix(col, red, danger_line);
		painted = gold * march_line * 0.30 * (1.0 - danger_line) + red * danger_line * 0.35;
	}

	ALBEDO = col;
	EMISSION = col * (strategic_blend * 0.06) + border_col * (inner_shade * land_mask * 0.10 * (1.0 - front_line)) + painted;

	// Differentiated roughness: matte snow, rough forest/rock, softer farmland, glossy ocean
	float land_rough = mix(0.84, 0.90, strategic_blend);
	land_rough = mix(land_rough, 0.94, forest_mask);
	land_rough = mix(land_rough, 0.88, rock_mask);
	land_rough = mix(land_rough, 0.78, snow_mask);
	float ocean_rough = mix(0.18, 0.28, strategic_blend) + foam * 0.48;
	ROUGHNESS = clamp(mix(land_rough, ocean_rough, ocean_mask), 0.08, 0.98);

	float spec = mix(mix(0.20, 0.10, strategic_blend), mix(0.74, 0.54, strategic_blend), ocean_mask);
	spec = mix(spec, 0.28, snow_mask);
	SPECULAR = spec;
}
