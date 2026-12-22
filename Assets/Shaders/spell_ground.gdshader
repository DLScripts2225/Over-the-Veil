// What a spell does to the ground under it. One pattern per spell: dark is burnt, soaked or frosted earth, glow is what shines in it.
shader_type spatial;
render_mode blend_mix, depth_draw_never, shadows_disabled;

uniform int look = 0;
uniform vec3 dark : source_color = vec3(0.03);
uniform vec3 glow : source_color = vec3(1.0);
uniform float energy = 2.0;
uniform float radius = 10.0;
uniform float age = 0.0;
uniform float strength = 1.0;
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;

float line(float d, float width) { return 1.0 - smoothstep(width * 0.35, width, abs(d)); }

float cracks(vec2 p, float width) {
	vec2 bent = p * 0.075 + (texture(noise, p * 0.12).rg - 0.5) * 0.09;
	return 1.0 - smoothstep(0.0, width, abs(texture(noise, bent).r - 0.5));
}

// Distance to the nearest edge of a honeycomb with cells one unit across.
float honeycomb(vec2 p) {
	const vec2 s = vec2(1.0, 1.7320508);
	vec2 a = mod(p, s) - s * 0.5, b = mod(p - s * 0.5, s) - s * 0.5;
	vec2 g = abs(dot(a, a) < dot(b, b) ? a : b);
	return 0.5 - max(dot(g, s * 0.5), g.x);
}

void fragment() {
	vec2 p = (UV * 2.0 - 1.0) * radius;
	float r = length(p), a = atan(p.y, p.x), far = r / radius;
	float broad = texture(noise, p * 0.09).r, fine = texture(noise, p * 0.31 + 0.37).r;
	float edge = 1.0 - smoothstep(0.78, 1.0, far + (broad - 0.5) * 0.35);
	float burn = 0.0, hot = 0.0, rough = 0.95;

	if (look == 0) { // Aegis Sigil: a sigil drawn on the earth
		float rays = abs(sin(a * 4.0)) * r * 0.25;
		float inside = step(0.3, far) * step(far, 0.8);
		hot = max(line(r - radius * 0.9, 0.13), max(line(r - radius * 0.8, 0.07), line(r - radius * 0.3, 0.08)));
		hot = max(hot, line(rays, 0.07) * inside);
		hot = max(hot, line(r - radius * 0.55 - 0.9 * abs(sin(a * 4.0)), 0.07));
		hot *= smoothstep(0.30, 0.55, fine) * step(fract(a / 6.2832 + 0.5), age / 0.9);
		burn = hot * 0.6;
		edge = 1.0;
	} else if (look == 1) { // Solar Flare: scorched in streaks away from the burst
		float streaks = texture(noise, vec2(a / 6.2832 * 3.0, far * 0.12)).r;
		burn = smoothstep(0.42, 0.62, streaks + 0.12 * (1.0 - far)) * 0.8;
		hot = smoothstep(0.66, 0.80, texture(noise, p * 0.75).r + 0.10 * (1.0 - far)) * burn * exp(-age * 0.55) * (0.7 + 0.3 * sin(age * 6.0 + broad * 40.0));
	} else if (look == 2) { // Spectral Mist: hoar frost
		burn = smoothstep(0.35, 0.70, broad * 0.6 + fine * 0.4) * 0.5 * clamp(age, 0.0, 1.0);
	} else if (look == 3) { // Arc Tempest: branching burns that still crackle
		float web = cracks(p, 0.022);
		burn = max(smoothstep(0.5, 0.72, broad) * 0.7, web * 0.9);
		hot = web * step(0.35, fract(sin(floor(age * 14.0) * 12.99) * 437.5)) * exp(-age * 0.75);
	} else if (look == 4) { // Viridian Barrage: the ground is eaten away
		float level = mix(0.62, 0.47, clamp(age / 3.0, 0.0, 1.0)), pit = broad * 0.8 + fine * 0.2;
		burn = smoothstep(level - 0.02, level + 0.04, pit) * 0.9;
		hot = (1.0 - smoothstep(0.0, 0.03, abs(pit - level))) * (0.7 + 0.3 * sin(age * 5.0 + broad * 30.0));
		rough = 0.8;
	} else if (look == 5) { // Iron Hex Surge: a honeycomb of red-hot iron
		float cell = honeycomb(p / 2.1) * 2.1, spread = 1.0 - smoothstep(age * 1.2 - 0.15, age * 1.2, far);
		float rim = line(r - radius * 0.93, 0.16);
		burn = max(line(cell, 0.24), rim) * 0.8 * spread;
		hot = max(line(cell, 0.075), rim) * mix(0.12, 1.0, smoothstep(0.35, 0.65, broad + 0.1 * sin(age * 2.0 + r))) * spread;
		edge = 1.0 - smoothstep(0.95, 1.0, far);
	} else if (look == 6) { // Raise the Mud-Dead: wet churned graves
		float churn = broad * 0.6 + fine * 0.4;
		burn = smoothstep(0.62, 0.40, churn - clamp(age, 0.0, 1.0) * 0.18 + 0.1) * 0.92;
		hot = cracks(p * 1.3 + 7.0, 0.016) * smoothstep(0.0, 0.6, age) * (0.6 + 0.4 * sin(age * 3.0));
		rough = mix(0.5, 0.9, fine);
	} else { // Dread Toll: a ring of darkness for every stroke of the bell
		float stroke = fract(age / 1.6), front = stroke * radius * 1.05;
		burn = smoothstep(front - 4.0, front, r) * step(r, front) * (1.0 - stroke * 0.6) * 0.9 + 0.45 * (1.0 - far);
		hot = line(r - front, 0.16) * (1.0 - stroke) * smoothstep(0.3, 0.6, fine);
	}

	ALBEDO = dark;
	ROUGHNESS = rough;
	SPECULAR = 0.4;
	EMISSION = glow * hot * energy;
	ALPHA = clamp(max(burn, hot) * edge * strength, 0.0, 1.0);
}
