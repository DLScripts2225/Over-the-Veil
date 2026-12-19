shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_opaque, depth_test_disabled;

uniform float hp_ratio : hint_range(0.0, 1.0) = 1.0;
uniform float morale_ratio : hint_range(0.0, 1.0) = 1.0;
uniform float supp_ratio : hint_range(0.0, 1.0) = 0.0;
uniform vec4 side_color : source_color = vec4(0.35, 0.65, 0.95, 1.0);
uniform bool is_routed = false;

void vertex() {
    MODELVIEW_MATRIX = VIEW_MATRIX * mat4(
        INV_VIEW_MATRIX[0],
        INV_VIEW_MATRIX[1],
        INV_VIEW_MATRIX[2],
        MODEL_MATRIX[3]
    );
}

void fragment() {
    float x = UV.x;
    float y = 1.0 - UV.y; // 0 = bottom, 1 = top

    // Outer dark slate border
    vec3 col = vec3(0.07, 0.07, 0.08);
    float padX = 0.03;
    float inX = step(padX, x) * step(x, 1.0 - padX);
    float fillX = (x - padX) / (1.0 - 2.0 * padX);

    // Top band: HP (green -> amber -> red)
    if (y > 0.66 && y < 0.92 && inX > 0.5) {
        vec3 hpCol = hp_ratio > 0.5
            ? mix(vec3(0.88, 0.72, 0.18), vec3(0.26, 0.78, 0.34), (hp_ratio - 0.5) * 2.0)
            : mix(vec3(0.85, 0.20, 0.18), vec3(0.88, 0.72, 0.18), hp_ratio * 2.0);
        col = fillX <= hp_ratio ? hpCol : vec3(0.16, 0.16, 0.17);
    }
    // Middle band: Morale (parchment-gold or pulsing crimson when routed)
    else if (y > 0.36 && y < 0.60 && inX > 0.5) {
        float pulse = 0.72 + 0.28 * sin(TIME * 7.5);
        vec3 mCol = is_routed ? vec3(0.95, 0.18, 0.22) * pulse : mix(side_color.rgb, vec3(0.92, 0.84, 0.54), 0.55);
        col = fillX <= morale_ratio ? mCol : vec3(0.16, 0.16, 0.17);
    }
    // Bottom band: Suppression (burnt orange)
    else if (y > 0.08 && y < 0.30 && inX > 0.5) {
        col = fillX <= supp_ratio ? vec3(0.95, 0.52, 0.14) : vec3(0.14, 0.14, 0.15);
    }

    ALBEDO = col;
}
