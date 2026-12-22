// One puff of an explosion: fire, thrown earth, smoke or dust. Colour and opacity come from the instance,
// custom data holds (random seed, age 0-1, glow, spin).
shader_type spatial;
render_mode unshaded, depth_draw_never, cull_disabled, shadows_disabled;

uniform sampler2D noise : repeat_enable, filter_linear_mipmap;
uniform sampler2D depth_map : hint_depth_texture, repeat_disable, filter_nearest;

varying flat vec4 puff;

void vertex() {
	puff = INSTANCE_CUSTOM;
	float size = length(MODEL_MATRIX[0].xyz), a = puff.x * 6.2832 + puff.w * puff.y;
	vec2 corner = mat2(vec2(cos(a), sin(a)), vec2(-sin(a), cos(a))) * VERTEX.xy * size;
	vec3 centre = (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.0)).xyz;
	MODELVIEW_MATRIX = mat4(1.0);
	VERTEX = centre + vec3(corner, 0.0);
	NORMAL = vec3(0.0, 0.0, 1.0);
}

void fragment() {
	vec2 at = UV * 2.0 - 1.0;
	vec2 shift = vec2(puff.x * 7.3, puff.x * 3.1);
	float lumps = texture(noise, UV * 0.55 + shift).r * 0.65 + texture(noise, UV * 1.5 - shift).r * 0.35;
	// The edge is eaten away as the puff grows old.
	float body = smoothstep(0.0, 0.45, 1.0 - length(at) - (1.0 - lumps) * mix(0.45, 0.9, puff.y));
	float shade = mix(0.55, 1.35, lumps) * mix(0.75, 1.15, 0.5 - at.y * 0.5);
	ALBEDO = COLOR.rgb * mix(shade, 1.0 + 2.5 * lumps, step(0.01, puff.z)) * (1.0 + puff.z);

	float depth = texture(depth_map, SCREEN_UV).r;
	vec4 behind = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, depth, 1.0);
	float gap = VERTEX.z - behind.z / behind.w;
	ALPHA = clamp(COLOR.a * body * clamp(gap * 1.5, 0.0, 1.0) * smoothstep(0.5, 2.5, -VERTEX.z), 0.0, 1.0);
}
