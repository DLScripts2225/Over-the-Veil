// Miniatures on the campaign map: colour per corner with baked shade, tinted per copy. No alpha = a lit window.
shader_type spatial;

void fragment() {
	float lit = 1.0 - step(0.5, COLOR.a);
	vec3 colour = pow(clamp(COLOR.rgb, 0.0, 1.0), vec3(2.2)); // a corner sample just outside a triangle can fall below 0
	ALBEDO = min(colour * 1.35, vec3(0.9));
	ROUGHNESS = 0.85;
	SPECULAR = 0.3;
	EMISSION = colour * lit * 1.5;
}
