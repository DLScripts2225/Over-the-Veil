// Drifting, height-falloff ground mist for the battlefield FogVolume.
shader_type fog;

uniform float density : hint_range(0.0, 1.0) = 0.045;
uniform vec3 albedo : source_color = vec3(0.66, 0.65, 0.62);
uniform float base_height = -1.2;
uniform float height_falloff = 1.3;
uniform vec3 wind = vec3(0.6, 0.0, 0.22);
uniform float noise_scale = 0.055;
uniform float edge_fade = 0.12;

float hash(vec3 p) {
	p = fract(p * 0.3183099 + vec3(0.1, 0.2, 0.3));
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float vnoise(vec3 x) {
	vec3 i = floor(x);
	vec3 f = fract(x);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash(i + vec3(0, 0, 0)), hash(i + vec3(1, 0, 0)), f.x),
	               mix(hash(i + vec3(0, 1, 0)), hash(i + vec3(1, 1, 0)), f.x), f.y),
	           mix(mix(hash(i + vec3(0, 0, 1)), hash(i + vec3(1, 0, 1)), f.x),
	               mix(hash(i + vec3(0, 1, 1)), hash(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

void fog() {
	vec3 p = WORLD_POSITION;
	vec3 q = p * noise_scale - wind * TIME * noise_scale;
	float n = vnoise(q) * 0.6 + vnoise(q * 2.3 + vec3(5.1, 0.0, 1.7) - wind * TIME * 0.03) * 0.4;

	float h = max(p.y - base_height, 0.0);
	float falloff = exp(-h / height_falloff);

	vec3 e = smoothstep(vec3(0.0), vec3(edge_fade), UVW) * smoothstep(vec3(0.0), vec3(edge_fade), vec3(1.0) - UVW);

	DENSITY = density * falloff * smoothstep(0.25, 0.75, n) * e.x * e.z;
	ALBEDO = albedo;
}
