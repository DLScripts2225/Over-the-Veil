// Soldiers whose legs dissolve into fog (the Mist-Walkers); everything is in soldier_skinned.gdshaderinc.
shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

#define MIST
#include "res://Assets/Shaders/soldier_skinned.gdshaderinc"
