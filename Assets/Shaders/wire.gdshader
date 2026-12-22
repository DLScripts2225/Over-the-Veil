// Thin strands as ribbons that always face the camera. A strand narrower than a pixel is drawn one pixel wide and
// faded instead, so wire looks fine up close and turns into a soft haze, not flicker, far away.
shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, shadows_disabled, specular_schlick_ggx;

varying float cover;

void vertex() {
	// NORMAL holds the direction of the strand, UV = (side, radius).
	vec3 along = normalize(NORMAL);
	vec3 to_point = VERTEX - (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz;
	vec3 side = normalize(cross(along, to_point) + vec3(0.00001));
	float depth = abs((MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).z);
	float pixel = 2.0 * depth / (abs(PROJECTION_MATRIX[1][1]) * VIEWPORT_SIZE.y);
	float radius = max(UV.y, pixel * 0.6);
	cover = clamp(UV.y / radius * 1.8, 0.75, 1.0);
	VERTEX += side * UV.x * radius;
	NORMAL = normalize(-normalize(to_point) + side * UV.x * 0.7);
}

void fragment() {
	ALBEDO = COLOR.rgb;
	ALPHA = cover;
	METALLIC = 0.35;
	ROUGHNESS = 0.6;
}
