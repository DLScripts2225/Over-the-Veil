// Weathered battle flag: vertex-animated cloth (travelling wave pinned at the pole edge, gust, sag),
// frayed/torn fly end via alpha scissor, mud and soot staining, translucent backlight.
shader_type spatial;
render_mode cull_disabled, depth_draw_opaque, diffuse_burley, specular_schlick_ggx;

uniform vec3 flag_color : source_color = vec3(0.70, 0.67, 0.58);
uniform vec3 stripe_color : source_color = vec3(0.30, 0.27, 0.22);
uniform float flag_length = 1.7;
uniform float wave_speed = 2.8;
uniform float wave_freq = 4.2;
uniform float amplitude = 0.16;
uniform float sag = 0.14;
uniform float phase = 0.0;
uniform float tatter = 0.32;
uniform float grime = 0.6;
uniform sampler2D noise_tex : filter_linear_mipmap, repeat_enable;

varying float v_along;   // 0 at pole, 1 at fly end
varying vec2 v_uv;

float wave(float d, float y, float t) {
	float gust = 0.65 + 0.35 * sin(t * 0.37 + phase * 1.7);
	return gust * (sin(d * wave_freq - t * wave_speed + phase) * amplitude
	     + sin(d * wave_freq * 2.3 - t * wave_speed * 1.6 + y * 3.0 + phase) * amplitude * 0.3);
}

void vertex() {
	float d = VERTEX.x + flag_length * 0.5;       // distance from pole (mesh is centred)
	float k = d / flag_length;
	float t = TIME;
	float w = wave(d, VERTEX.y, t) * k;
	VERTEX.z += w;
	VERTEX.y -= k * k * sag;
	// Analytic-ish normal from the wave slope along x.
	float e = 0.02;
	float dw = (wave(d + e, VERTEX.y, t) * (k + e / flag_length) - w) / e;
	NORMAL = normalize(vec3(-dw, 0.0, 1.0));
	v_along = k;
	v_uv = UV;
}

void fragment() {
	float n = texture(noise_tex, v_uv * vec2(2.5, 1.6)).r;
	float fine = texture(noise_tex, v_uv * vec2(9.0, 6.0) + vec2(0.3, 0.7)).r;

	// Torn fly end and frayed hem.
	float edge = max(v_along, abs(v_uv.y - 0.5) * 1.6 - 0.3);
	float cut = smoothstep(1.0 - tatter, 1.0, edge + (n - 0.5) * 0.45 + (fine - 0.5) * 0.15);
	ALPHA = 1.0 - step(0.5, cut + (fine > 0.86 ? 0.6 * v_along : 0.0));
	ALPHA_SCISSOR_THRESHOLD = 0.5;

	float stripe = step(abs(v_uv.y - 0.5), 0.08);
	vec3 col = mix(flag_color, stripe_color, stripe * 0.6);
	// Sun-bleached, mud-splashed from below, soot toward the fly.
	col = mix(col, vec3(dot(col, vec3(0.33))), 0.25);
	float dirt = grime * (smoothstep(0.4, 1.0, v_uv.y) * 0.6 + v_along * 0.3) * (0.5 + n);
	col *= mix(1.0, 0.45, clamp(dirt, 0.0, 1.0));
	col *= 0.85 + 0.15 * fine;

	ALBEDO = col;
	ROUGHNESS = 0.95;
	SPECULAR = 0.2;
	BACKLIGHT = col * 0.35;
}
