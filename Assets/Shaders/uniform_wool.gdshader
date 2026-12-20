// Matte serge/wool uniform cloth with a ragged, per-soldier mud gradient at the hems.
// Heights are object-space metres (feet at y = 0), so one material serves every soldier in a MultiMesh;
// the mud line and splatter vary per instance through the world position.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://Assets/Shaders/soldier_anim.gdshaderinc"

uniform vec3 wool_color : source_color = vec3(0.42, 0.52, 0.62);
uniform vec3 mud_color : source_color = vec3(0.27, 0.21, 0.15);
uniform vec3 wet_mud_color : source_color = vec3(0.12, 0.095, 0.07);
uniform float mud_height = 0.55;   // where the caked mud gives way to clean cloth
uniform float mud_fade = 0.22;
uniform float grime = 0.35;        // overall fading / dirt mottling
uniform float fiber_scale = 140.0;
uniform float fiber_bump = 0.6;
uniform float wool_roughness = 0.96;
uniform float sheen = 0.16;        // wool fuzz rim

varying vec3 obj_pos;
varying float inst_seed;

float hash1(float n) { return fract(sin(n * 127.1 + 311.7) * 43758.5453123); }

float hash3(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float vnoise(vec3 x) {
	vec3 i = floor(x);
	vec3 f = fract(x);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(mix(hash3(i), hash3(i + vec3(1, 0, 0)), f.x),
	               mix(hash3(i + vec3(0, 1, 0)), hash3(i + vec3(1, 1, 0)), f.x), f.y),
	           mix(mix(hash3(i + vec3(0, 0, 1)), hash3(i + vec3(1, 0, 1)), f.x),
	               mix(hash3(i + vec3(0, 1, 1)), hash3(i + vec3(1, 1, 1)), f.x), f.y), f.z);
}

void vertex() {
	obj_pos = VERTEX;
	inst_seed = hash1(float(INSTANCE_ID) + 1.0);
	apply_soldier_anim(VERTEX, NORMAL, INSTANCE_CUSTOM);
}

void fragment() {
	vec3 inst = vec3(inst_seed * 13.7, inst_seed * 7.3, inst_seed * 21.1); // stable per-soldier seed (no walking pop)
	float n1 = vnoise(obj_pos * 7.0 + inst);
	float n2 = vnoise(obj_pos * 26.0 + inst * 3.1);
	float line = mud_height * (0.75 + 0.5 * vnoise(inst + 1.7)) + (n1 - 0.5) * 0.18 + (n2 - 0.5) * 0.05;
	float caked = 1.0 - smoothstep(line - mud_fade * 0.5, line + mud_fade * 0.5, obj_pos.y);
	float splat = smoothstep(0.74, 0.86, vnoise(obj_pos * 40.0 + inst * 5.0)) * (1.0 - smoothstep(line, line + 0.35, obj_pos.y));
	float mud = clamp(max(caked, splat * 0.75), 0.0, 1.0);
	float wet = 1.0 - smoothstep(0.02, line * 0.6, obj_pos.y);

	// Wool: twill-ish fibre noise, sun-faded uppers, grimy mottling.
	float fib = vnoise(obj_pos * fiber_scale) * 0.55 + vnoise(obj_pos * fiber_scale * 2.9 + 4.0) * 0.45;
	vec3 wool = wool_color * (0.88 + 0.2 * fib);
	wool *= mix(1.0, 0.78, grime * vnoise(obj_pos * 3.5 + inst + 9.0));
	wool = mix(wool, wool * vec3(1.06, 1.05, 1.0) + 0.02, smoothstep(1.25, 1.5, obj_pos.y) * 0.5);

	vec3 mud_c = mix(mud_color, wet_mud_color, wet) * (0.85 + 0.3 * n2);
	ALBEDO = mix(wool, mud_c, mud);
	ROUGHNESS = mix(wool_roughness, mix(0.78, 0.30, wet), mud);
	SPECULAR = mix(0.14, 0.48, mud * wet);
	float ndv = clamp(dot(NORMAL, VIEW), 0.0, 1.0);
	float fresnel = 1.0 - ndv;
	RIM = mix(0.14, sheen, 1.0 - mud) + 0.08 * (fresnel * fresnel);
	RIM_TINT = 0.68;

	// Derivative bump: fibres plus raised mud crust; faded with distance and guarded against NaN/degenerate triangles.
	float fade = 1.0 - smoothstep(4.0, 14.0, length(VERTEX));
	if (fade > 0.001) {
		float h = fib * 0.0012 * fiber_bump + caked * 0.0015 * n2; // splatter stays flat: hard edges would spike the normals
		vec3 dpdx = dFdx(VERTEX), dpdy = dFdy(VERTEX);
		vec3 r1 = cross(dpdy, NORMAL), r2 = cross(NORMAL, dpdx);
		float det = dot(dpdx, r1);
		if (abs(det) > 1e-8) {
			vec3 grad = sign(det) * (dFdx(h) * r1 + dFdy(h) * r2);
			vec3 candidate = abs(det) * NORMAL - grad;
			float len_sq = dot(candidate, candidate);
			if (len_sq > 1e-10) {
				NORMAL = normalize(mix(NORMAL, candidate * inversesqrt(len_sq), fade));
			}
		}
	}
}
