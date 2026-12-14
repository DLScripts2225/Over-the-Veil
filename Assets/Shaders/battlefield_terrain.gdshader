shader_type spatial;
render_mode blend_mix, depth_draw_opaque, cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D mud_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D mud_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform sampler2D grass_albedo : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D grass_normal : hint_normal, filter_linear_mipmap, repeat_enable;
uniform float uv_scale = 0.22;
uniform float puddle_level = -0.14;
uniform bool use_pbr_textures = false;

varying vec3 world_pos;

void vertex() {
    world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
    vec2 uv = world_pos.xz * uv_scale;
    float nml_blend = clamp(1.0 - abs(world_pos.z) / 28.0, 0.0, 1.0);

    vec3 base_col = COLOR.rgb;
    vec3 n_map = vec3(0.5, 0.5, 1.0);
    float rough = 0.88;

    if (use_pbr_textures) {
        vec3 mud_c = texture(mud_albedo, uv).rgb;
        vec3 grass_c = texture(grass_albedo, uv * 0.85).rgb;
        vec3 mud_n = texture(mud_normal, uv).rgb;
        vec3 grass_n = texture(grass_normal, uv * 0.85).rgb;
        base_col = mix(grass_c, mud_c, clamp(nml_blend * 1.25, 0.0, 1.0)) * mix(vec3(0.55), vec3(1.0), COLOR.rgb * 3.2);
        n_map = mix(grass_n, mud_n, nml_blend);
        rough = mix(0.86, 0.72, nml_blend);
    } else {
        vec3 detail = texture(mud_albedo, uv).rgb;
        n_map = texture(mud_normal, uv).rgb;
        base_col = COLOR.rgb * detail * 1.25;
        rough = mix(0.90, 0.76, nml_blend);
    }

    // Wet mud puddles in shell craters and low No Man's Land depressions
    float puddle = smoothstep(puddle_level + 0.08, puddle_level - 0.05, world_pos.y) * smoothstep(0.2, 0.7, nml_blend);
    ALBEDO = mix(base_col, base_col * 0.35 + vec3(0.03, 0.04, 0.045), puddle * 0.85);
    ROUGHNESS = mix(rough, 0.08, puddle);
    METALLIC = mix(0.02, 0.18, puddle);
    NORMAL_MAP = mix(n_map, vec3(0.5, 0.5, 1.0), puddle * 0.92);
    NORMAL_MAP_DEPTH = 1.15;
}
