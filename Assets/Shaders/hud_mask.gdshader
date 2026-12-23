// The sheet behind the bottom HUD panel (HudMask.cs), in the average tone of the mud so that the panel keeps its colour.
shader_type spatial;
render_mode unshaded, fog_disabled, shadows_disabled;

void fragment() {
	ALBEDO = vec3(0.055, 0.045, 0.035);
}
