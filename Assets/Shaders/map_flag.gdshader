// National flags over the cities on the campaign map: a painted design on cloth that moves in the wind.
shader_type spatial;
render_mode cull_disabled, diffuse_burley;

uniform sampler2D design : source_color, filter_linear_mipmap_anisotropic, repeat_disable;

void vertex() {
	float along = VERTEX.x; // 0 at the pole, 1 at the free end
	float phase = MODEL_MATRIX[3].x * 1.7 + MODEL_MATRIX[3].z * 2.3; // no two cities in step
	float angle = along * 7.0 - TIME * 3.0 + phase;
	VERTEX.z += sin(angle) * 0.07 * along;
	VERTEX.y -= along * along * 0.05;
	NORMAL = normalize(vec3(-cos(angle) * 0.49 * along, 0.0, 1.0));
}

void fragment() {
	vec3 cloth = texture(design, UV).rgb;
	ALBEDO = cloth;
	ROUGHNESS = 0.9;
	SPECULAR = 0.15;
	EMISSION = cloth * 0.22; // readable on the side turned from the sun
}
