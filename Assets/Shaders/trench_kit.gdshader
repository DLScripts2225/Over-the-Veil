// Sandbags, revetments and duckboards: baked maps, tinted per piece, seen from both sides.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx, cull_disabled;

uniform sampler2D colour_map : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D orm_map : filter_linear_mipmap_anisotropic;

void fragment() {
	vec4 orm = texture(orm_map, UV);
	ALBEDO = texture(colour_map, UV).rgb * COLOR.rgb;
	NORMAL_MAP = texture(normal_map, UV).rgb;
	AO = orm.r;
	AO_LIGHT_AFFECT = 0.45;
	ROUGHNESS = orm.g;
	METALLIC = orm.b;
	SPECULAR = 0.35;
}
