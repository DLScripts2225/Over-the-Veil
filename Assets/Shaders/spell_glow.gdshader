// See-through shapes made by spells: the shield dome, the tolling bell, the small sun and the lightning.
shader_type spatial;
render_mode blend_mix, unshaded, cull_disabled, depth_draw_never, shadows_disabled;

uniform vec3 color : source_color = vec3(1.0);
uniform float energy = 1.0;
uniform float body = 1.0;      // opacity seen straight on
uniform float rim = 0.0;       // extra opacity and light at the outline
uniform float rim_power = 3.0;
uniform float flow = 0.0;      // how much drifting noise breaks it up
uniform float strength = 1.0;
uniform sampler2D noise : repeat_enable, filter_linear_mipmap;

void fragment() {
	float outline = pow(1.0 - abs(dot(normalize(NORMAL), normalize(VIEW))), rim_power);
	float cloud = texture(noise, vec2(UV.x * 3.0, UV.y * 1.2 - TIME * 0.06)).r;
	float veil = mix(1.0, smoothstep(0.35, 0.65, cloud), flow * smoothstep(0.1, 0.5, UV.y)); // even at the crown of the dome
	ALBEDO = color * energy * (1.0 + outline * rim);
	ALPHA = clamp((body + outline * rim) * veil * strength, 0.0, 1.0);
}
