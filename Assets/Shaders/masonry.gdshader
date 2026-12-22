// Pillboxes and ruins: six tiled surfaces picked per face, with baked shade, soot and mud splashed up from the ground.
shader_type spatial;

uniform sampler2DArray colour_map : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2DArray normal_map : hint_default_white, filter_linear_mipmap_anisotropic, repeat_enable;

const vec3 TINT[9] = vec3[](vec3(0.40, 0.42, 0.42), vec3(0.50, 0.49, 0.47), vec3(0.34, 0.36, 0.38), vec3(0.58, 0.58, 0.56),
	vec3(0.30, 0.28, 0.26), vec3(0.55, 0.51, 0.44), vec3(0.12, 0.055, 0.03), vec3(0.012), vec3(0.52, 0.36, 0.28));
const vec3 MUD = vec3(0.105, 0.080, 0.058);

varying flat int layer;
varying float height;
varying float up;

void vertex() {
	layer = int(COLOR.g * 16.0);
	up = NORMAL.y;
	height = VERTEX.y;
}

void fragment() {
	float light = COLOR.r * 1.25;
	vec4 tile = vec4(vec3(1.0), 0.5);
	vec3 surface = vec3(0.5, 0.5, 0.85);
	if (layer != 6 && layer != 7) {
		float page = layer == 8 ? 5.0 : float(layer);
		tile = texture(colour_map, vec3(UV, page));
		surface = texture(normal_map, vec3(UV, page)).rgb;
	}
	vec3 colour = tile.rgb * TINT[layer];
	float mud = smoothstep(0.75, 0.0, height + (tile.a - 0.5) * 0.5) * 0.75;
	// Earth thrown up by shells lies on everything flat.
	mud = max(mud, smoothstep(0.6, 0.95, up) * (layer == 2 ? 0.0 : 0.55) * smoothstep(0.95, 0.35, tile.a));
	ALBEDO = mix(colour, MUD, mud) * light;
	vec2 slope = (surface.rg - 0.5) * 2.0;
	NORMAL_MAP = vec3(0.5 + 0.5 * slope.x, 0.5 - 0.5 * slope.y, 1.0); // the tile's v runs down
	NORMAL_MAP_DEPTH = 1.3;
	ROUGHNESS = surface.b;
	SPECULAR = 0.3;
	AO = clamp(light, 0.0, 1.0);
	AO_LIGHT_AFFECT = 0.3;
}
