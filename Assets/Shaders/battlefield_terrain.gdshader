// Verdun battlefield: triplanar, height-blended splat of 3 PBR layers driven by vertex COLOR
// (R wet mud, G dry torn earth, B dead grass, A puddle mask). Trench walls get side projections
// so the mud doesn't smear; puddles become near-mirror water for SSR + sky reflections.
shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D wet_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D wet_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D earth_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D earth_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D grass_normal : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D breakup_noise : filter_linear_mipmap, repeat_enable;

uniform float wet_scale = 0.30;
uniform float earth_scale = 0.24;
uniform float grass_scale = 0.38;
uniform vec3 wet_tint : source_color = vec3(0.62, 0.55, 0.48);
uniform vec3 earth_tint : source_color = vec3(0.92, 0.84, 0.74);
uniform vec3 grass_tint : source_color = vec3(0.86, 0.76, 0.52);
uniform float grass_desaturate = 0.7;
uniform float wet_roughness = 0.38;
uniform float earth_roughness = 0.93;
uniform float grass_roughness = 0.96;
uniform float blend_sharpness = 0.22;
uniform float triplanar_sharpness = 5.0;
uniform float normal_strength = 1.0;
uniform vec3 puddle_color : source_color = vec3(0.055, 0.058, 0.055);

varying vec3 w_pos;
varying vec3 w_nrm;

void vertex() {
	w_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	w_nrm = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

vec3 tri_weights(vec3 n) {
	vec3 w = pow(max(abs(n), vec3(1e-4)), vec3(triplanar_sharpness));
	return w / (w.x + w.y + w.z);
}

vec3 tri_albedo(sampler2D t, vec3 p, vec3 w, float s) {
	vec3 c = vec3(0.0);
	if (w.x > 0.01) c += texture(t, p.zy * s).rgb * w.x;
	c += texture(t, p.xz * s).rgb * w.y;
	if (w.z > 0.01) c += texture(t, p.xy * s).rgb * w.z;
	return c;
}

// Whiteout-blended triplanar normal (world space); skips negligible axes to cut texture fetches.
vec3 tri_normal(sampler2D t, vec3 p, vec3 n, vec3 w, float s) {
	vec3 accum = vec3(0.0);
	if (w.x > 0.01) {
		vec3 tx = texture(t, p.zy * s).xyz * 2.0 - 1.0;
		tx.xy *= normal_strength;
		tx = vec3(tx.xy + n.zy, abs(tx.z) * n.x);
		accum += tx.zyx * w.x;
	}
	vec3 ty = texture(t, p.xz * s).xyz * 2.0 - 1.0;
	ty.xy *= normal_strength;
	ty = vec3(ty.xy + n.xz, abs(ty.z) * n.y);
	accum += ty.xzy * w.y;
	if (w.z > 0.01) {
		vec3 tz = texture(t, p.xy * s).xyz * 2.0 - 1.0;
		tz.xy *= normal_strength;
		tz = vec3(tz.xy + n.xy, abs(tz.z) * n.z);
		accum += tz.xyz * w.z;
	}
	return normalize(accum);
}

float luma(vec3 c) { return dot(c, vec3(0.299, 0.587, 0.114)); }

void fragment() {
	vec3 n = normalize(w_nrm);
	vec3 tw = tri_weights(n);

	vec3 wet_c = tri_albedo(wet_albedo, w_pos, tw, wet_scale) * wet_tint;
	vec3 earth_c = tri_albedo(earth_albedo, w_pos, tw, earth_scale) * earth_tint;
	vec3 grass_raw = tri_albedo(grass_albedo, w_pos, tw, grass_scale);
	vec3 grass_c = mix(grass_raw, vec3(luma(grass_raw)), grass_desaturate) * grass_tint;

	// Break up the per-vertex splat with world noise, then height-blend on albedo luminance
	// so mud fills the cracks between clods instead of cross-fading.
	float big = texture(breakup_noise, w_pos.xz * 0.012).r;
	float small = texture(breakup_noise, w_pos.xz * 0.09).r;
	vec3 sw = COLOR.rgb;
	sw.r *= 0.7 + big * 0.8;
	sw.b *= smoothstep(0.25, 0.75, small + big * 0.3);
	sw.g += 0.05;
	// Steep walls are bare earth, never grass.
	float steep = 1.0 - smoothstep(0.55, 0.85, n.y);
	sw.b *= 1.0 - steep;
	sw.g += steep * 0.6;

	vec3 hgt = sw + vec3(1.0 - luma(wet_c) * 2.0, luma(earth_c) * 1.5, luma(grass_c) * 1.5) * 0.35;
	float m = max(max(hgt.x, hgt.y), hgt.z) - blend_sharpness;
	vec3 bw = max(hgt - m, vec3(0.0));
	bw /= (bw.x + bw.y + bw.z + 1e-5);

	vec3 albedo = wet_c * bw.x + earth_c * bw.y + grass_c * bw.z;
	float rough = wet_roughness * bw.x + earth_roughness * bw.y + grass_roughness * bw.z;

	vec3 nw = normalize(
		tri_normal(wet_normal, w_pos, n, tw, wet_scale) * bw.x +
		tri_normal(earth_normal, w_pos, n, tw, earth_scale) * bw.y +
		tri_normal(grass_normal, w_pos, n, tw, grass_scale) * bw.z);

	// Standing water: flat, dark, glossy. Ragged edge from noise; only on near-level ground.
	float puddle = smoothstep(0.35, 0.6, COLOR.a + (small - 0.5) * 0.5) * smoothstep(0.9, 0.97, n.y);
	// Wet sheen darkens damp mud around puddles.
	albedo *= mix(1.0, 0.72, clamp(bw.x * 1.2 + puddle, 0.0, 1.0));
	albedo = mix(albedo, puddle_color, puddle * 0.9);
	rough = mix(rough, 0.03, puddle);
	nw = normalize(mix(nw, n, puddle * 0.95));

	ALBEDO = albedo;
	ROUGHNESS = rough;
	METALLIC = 0.0;
	SPECULAR = mix(0.4, 0.6, puddle);
	NORMAL = normalize((VIEW_MATRIX * vec4(nw, 0.0)).xyz);
}
