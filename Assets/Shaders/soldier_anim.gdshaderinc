// Shared vertex-shader procedural limb & posture animation driven by INSTANCE_CUSTOM:
//   r = stridePhase (radians, strictly proportional to ground travel distance)
//   g = moveWeight  (0 = idle, ~1 = walk, >1 = run)
//   b = crouchWeight (0 = standing, 1 = crouched in trench / suppressed)
//   a = aimWeight   (0 = carried, 1 = aiming/firing posture)
// No-op when custom data is all zero (so static crews, corpses, tanks, artillery stay untouched).

void apply_soldier_anim(inout vec3 v, inout vec3 n, vec4 custom) {
	float stride = custom.r;
	float move_w = clamp(custom.g, 0.0, 1.4);
	float crouch_w = clamp(custom.b, 0.0, 1.0);
	float aim_w = clamp(custom.a, 0.0, 1.0);
	if (move_w + crouch_w + aim_w < 0.001) {
		return;
	}

	float y = v.y;
	float s = sin(stride);
	float c = cos(stride);

	// 1. Legs (y < 0.93): swing left/right legs in opposite phase from hip pivot (y = 0.93)
	if (y < 0.93) {
		float hip_t = clamp((0.93 - y) / 0.93, 0.0, 1.0);
		float side = v.x < 0.0 ? 1.0 : -1.0;
		float swing = s * side * 0.44 * move_w;
		float swing_z = sin(swing) * (0.93 - y);
		float knee_mask = clamp((0.52 - y) / 0.52, 0.0, 1.0);
		// Slight knee lift on the forward/back recovery phase so boots clear the mud.
		float lift_y = max(0.0, c * side) * 0.075 * knee_mask * move_w + (1.0 - cos(swing)) * 0.35 * (0.93 - y);
		float knee_back = max(0.0, -s * side) * 0.09 * knee_mask * move_w;
		v.z += swing_z - knee_back;
		v.y += lift_y;
		// Crouch bends knees slightly forward while lowering hips.
		v.z += crouch_w * (1.0 - abs(hip_t - 0.5) * 2.0) * 0.14;
		v.y -= crouch_w * 0.19 * (y / 0.93);
		float leg_pitch = swing * 0.45 * hip_t;
		n = normalize(vec3(n.x, n.y * cos(leg_pitch) - n.z * sin(leg_pitch), n.y * sin(leg_pitch) + n.z * cos(leg_pitch)));
		return;
	}

	// 2. Upper body crouch + slight forward lean
	float upper_drop = crouch_w * 0.19;
	float upper_lean = crouch_w * 0.11 + move_w * 0.055;
	float torso_h = y - 0.93;
	v.y -= upper_drop;
	v.z += torso_h * upper_lean;

	// 3. Arms counter-swing while walking, steady raise when aiming (shoulder pivot y = 1.41)
	if (abs(v.x) > 0.155 && y < 1.44) {
		float arm_t = clamp((1.41 - y) / 0.58, 0.0, 1.0);
		float arm_side = v.x < 0.0 ? -1.0 : 1.0; // opposite to matching leg
		float arm_swing = s * arm_side * 0.24 * move_w * arm_t * (1.0 - aim_w * 0.7);
		v.z += arm_swing;
		v.y += abs(arm_swing) * 0.18;
	}

	// 4. Aim lift for forward-held hands / weapon
	if (aim_w > 0.001 && v.z > 0.12 && y > 0.85 && y < 1.65) {
		float lift_mask = clamp((v.z - 0.12) / 0.35, 0.0, 1.0);
		v.y += aim_w * 0.09 * lift_mask;
		v.z += aim_w * 0.05 * lift_mask;
	}

	// 5. Subtle stride vertical bounce on torso (matches double-frequency footfalls)
	v.y += abs(s) * 0.032 * move_w;
}
