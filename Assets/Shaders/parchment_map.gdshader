// Aged parchment relief map: cartography albedo tinted and foxed, paper-grain normals, ink-stain
// roughness variation (inked lines and stains read slightly glossier), darkened worn edges.
shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D map_albedo : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D paper_grain : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D stain_noise : filter_linear_mipmap, repeat_enable;
uniform vec3 parchment_tint : source_color = vec3(0.93, 0.84, 0.66);
uniform vec3 foxing_color : source_color = vec3(0.55, 0.38, 0.20);
uniform vec3 ink_stain_color : source_color = vec3(0.12, 0.10, 0.09);
uniform float grain_scale = 9.0;
uniform float grain_strength = 0.55;
uniform float relief_shading = 0.35;

varying vec3 local_n;

void vertex() {
	local_n = NORMAL;
}

void fragment() {
	vec3 map = texture(map_albedo, UV).rgb;
	float big = texture(stain_noise, UV * 1.3).r;
	float mid = texture(stain_noise, UV * 4.0 + vec2(0.37, 0.11)).r;
	float fine = texture(stain_noise, UV * 15.0 + vec2(0.71, 0.29)).r;

	// Age the print toward warm parchment; foxing blotches and tea-coloured water stains.
	vec3 col = mix(map, map * parchment_tint * 1.08, 0.55);
	float foxing = smoothstep(0.62, 0.78, mid) * 0.35 + smoothstep(0.7, 0.9, fine) * 0.15;
	col = mix(col, col * foxing_color * 1.6, foxing);
	float water_ring = smoothstep(0.02, 0.0, abs(big - 0.58)) * 0.3;
	col *= 1.0 - water_ring * 0.35;

	// A couple of spilled-ink blots.
	float ink = smoothstep(0.83, 0.86, big * 0.7 + mid * 0.3);
	col = mix(col, ink_stain_color, ink * 0.85);

	// Worn, grimy edges of a well-handled map.
	vec2 e = min(UV, 1.0 - UV);
	float edge = smoothstep(0.0, 0.06, min(e.x, e.y));
	col *= mix(0.55, 1.0, edge);

	// Slightly darken slopes so the moulded relief reads under the lamp.
	col *= 1.0 - relief_shading * (1.0 - clamp(local_n.y, 0.0, 1.0));

	float lum = dot(map, vec3(0.333));
	float inked = 1.0 - smoothstep(0.18, 0.42, lum);    // dark printed lines / lettering

	ALBEDO = col;
	ROUGHNESS = clamp(0.86 - inked * 0.25 - ink * 0.45 + (fine - 0.5) * 0.08, 0.2, 1.0);
	SPECULAR = 0.35;
	NORMAL_MAP = texture(paper_grain, UV * grain_scale).rgb;
	NORMAL_MAP_DEPTH = grain_strength;
}
