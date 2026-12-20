// Lightweight PBR shader for animated infantry gear/skin/helmet/rifle surfaces.
// Keeps full visual parity with StandardMaterial3D while running shared vertex-shader limb animation.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://Assets/Shaders/soldier_anim.gdshaderinc"

uniform vec4 albedo_color : source_color = vec4(1.0);
uniform float roughness_val : hint_range(0.0, 1.0) = 0.75;
uniform float metallic_val : hint_range(0.0, 1.0) = 0.0;
uniform vec3 emission_color : source_color = vec3(0.0);
uniform float emission_energy = 0.0;

void vertex() {
	apply_soldier_anim(VERTEX, NORMAL, INSTANCE_CUSTOM);
}

void fragment() {
	ALBEDO = albedo_color.rgb;
	ROUGHNESS = roughness_val;
	METALLIC = metallic_val;
	if (emission_energy > 0.001) {
		EMISSION = emission_color * emission_energy;
	}
}
