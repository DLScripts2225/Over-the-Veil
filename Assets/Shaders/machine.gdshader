// Guns, landship and Golem: baked colour, normal and occlusion/roughness/metal maps. The third map's alpha marks what glows.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform sampler2D colour_map : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D orm_map : filter_linear_mipmap_anisotropic;
uniform vec3 glow_colour : source_color = vec3(1.0);
uniform float glow_energy = 0.0;

void fragment() {
	vec4 orm = texture(orm_map, UV);
	ALBEDO = texture(colour_map, UV).rgb;
	NORMAL_MAP = texture(normal_map, UV).rgb;
	AO = orm.r;
	AO_LIGHT_AFFECT = 0.45;
	ROUGHNESS = orm.g;
	METALLIC = orm.b;
	SPECULAR = 0.4;
	float glow = clamp((1.0 - orm.a) / 0.8, 0.0, 1.0);
	EMISSION = glow_colour * glow * glow_energy * (0.85 + 0.15 * sin(TIME * 2.1));
}
