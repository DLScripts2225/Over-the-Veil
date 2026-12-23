// Human soldiers; everything is in soldier_skinned.gdshaderinc. This variant never discards a pixel, which lets the graphics
// card skip men hidden behind others.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#include "res://Assets/Shaders/soldier_skinned.gdshaderinc"
