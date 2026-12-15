// Fired river clay and fieldstone of the Prague Golem: Voronoi crack network, stone inlays,
// dried slip, and a faint violet smoulder deep in the cracks nearest the chest core.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform vec3 clay_color : source_color = vec3(0.45, 0.33, 0.24);
uniform vec3 stone_color : source_color = vec3(0.36, 0.35, 0.33);
uniform vec3 crack_color : source_color = vec3(0.05, 0.04, 0.04);
uniform vec3 ember_color : source_color = vec3(0.62, 0.22, 1.0);
uniform vec3 core_pos = vec3(0.0, 2.25, 0.5);    // object space (PragueGolemBuilder.CoreLocal)
uniform float ember_energy = 0.45;
uniform float crack_scale = 2.6;
uniform float crack_width = 0.055;

varying vec3 obj_pos;

float hash3(vec3 p) {
	p = fract(p * 0.3183099 + 0.1);
	p *= 17.0;
	return fract(p.x * p.y * p.z * (p.x + p.y + p.z));
}
vec3 hash33(vec3 p) {
	return vec3(hash3(p), hash3(p + 19.19), hash3(p + 47.31));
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
// Distance to the nearest Voronoi cell border (F2 - F1).
float voronoi_edge(vec3 p) {
	vec3 i = floor(p);
	vec3 f = fract(p);
	float f1 = 8.0, f2 = 8.0;
	for (int z = -1; z <= 1; z++)
	for (int y = -1; y <= 1; y++)
	for (int x = -1; x <= 1; x++) {
		vec3 g = vec3(float(x), float(y), float(z));
		vec3 r = g + hash33(i + g) - f;
		float d = dot(r, r);
		if (d < f1) { f2 = f1; f1 = d; } else if (d < f2) { f2 = d; }
	}
	return sqrt(f2) - sqrt(f1);
}

void vertex() {
	obj_pos = VERTEX;
}

void fragment() {
	vec3 p = obj_pos + vec3(vnoise(obj_pos * 3.0), vnoise(obj_pos * 3.0 + 5.0), vnoise(obj_pos * 3.0 + 9.0)) * 0.25;
	float edge = voronoi_edge(p * crack_scale);
	float fine = voronoi_edge(p * crack_scale * 3.3 + 11.0);
	float crack = 1.0 - smoothstep(0.0, crack_width, edge);
	float hair = (1.0 - smoothstep(0.0, crack_width * 0.6, fine)) * 0.55;
	float cracks = max(crack, hair);

	float stone = smoothstep(0.55, 0.7, vnoise(obj_pos * 1.7 + 3.0));
	float grain = vnoise(obj_pos * 38.0);
	vec3 base = mix(clay_color, stone_color, stone) * (0.82 + 0.3 * grain);
	base *= mix(0.75, 1.05, vnoise(obj_pos * 6.0)); // dried slip / soot mottling

	ALBEDO = mix(base, crack_color, cracks);
	ROUGHNESS = mix(0.9, 0.7, stone) + 0.05 * grain;
	SPECULAR = 0.3;

	// Smoulder: only deep main cracks, only near the core, energy kept low so stone stays readable.
	float near_core = 1.0 - smoothstep(0.2, 0.65, distance(obj_pos, core_pos));
	float flicker = 0.75 + 0.25 * sin(TIME * 2.3 + obj_pos.y * 7.0);
	EMISSION = ember_color * crack * near_core * ember_energy * flicker;

	// Cracks recessed via derivative bump.
	float h = -cracks * 0.012 + grain * 0.0015;
	vec3 dpdx = dFdx(VERTEX), dpdy = dFdy(VERTEX);
	vec3 r1 = cross(dpdy, NORMAL), r2 = cross(NORMAL, dpdx);
	float det = dot(dpdx, r1);
	vec3 grad = sign(det) * (dFdx(h) * r1 + dFdy(h) * r2);
	NORMAL = abs(det) > 1e-14 ? normalize(abs(det) * NORMAL - grad) : NORMAL;
}
