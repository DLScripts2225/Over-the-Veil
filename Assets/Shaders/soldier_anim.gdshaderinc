// Shared vertex-shader procedural limb & posture animation driven by INSTANCE_CUSTOM:
//   r = stride phase (radians; pi = one step)
//   g = step length in metres (0 = standing still)
//   b = crouchWeight (0 = standing, 1 = crouched in trench / suppressed)
//   a = aimWeight   (0 = carried, 1 = aiming/firing posture)
// No-op when custom data is all zero (so static crews, corpses, tanks, artillery stay untouched).
// The walk cycle mirrors SoldierGait.cs: one step moves the body exactly one step length.

const float LEG_LENGTH = 0.93;

// Forward foot offset: planted (moving back with the ground) for half the cycle, swinging forward for the rest.
float foot_offset(float phase, float step_len) {
	float p = fract(phase / 6.28318530718);
	if (p < 0.5) {
		return step_len * (0.5 - 2.0 * p);
	}
	float t = (p - 0.5) * 2.0;
	return step_len * (t * t * (3.0 - 2.0 * t) - 0.5);
}

void apply_soldier_anim(inout vec3 v, inout vec3 n, vec4 custom) {
	float stride = custom.r;
	float step_len = clamp(custom.g, 0.0, 1.3);
	float move_w = min(step_len, 1.0);
	float crouch_w = clamp(custom.b, 0.0, 1.0);
	float aim_w = clamp(custom.a, 0.0, 1.0);
	if (step_len + crouch_w + aim_w < 0.001) {
		return;
	}

	float y = v.y;

	// 1. Legs: swing each leg from the hip; the swinging leg bends at the knee and lifts its boot.
	if (y < LEG_LENGTH) {
		float below_hip = LEG_LENGTH - y;
		float hip_t = clamp(below_hip / LEG_LENGTH, 0.0, 1.0);
		float phase = v.x < 0.0 ? stride : stride + 3.14159265359;
		float foot_z = foot_offset(phase, step_len);
		float swing = max(0.0, -sin(phase)); // 0 while planted, 1 in mid-swing
		float knee_mask = 1.0 - smoothstep(0.30, 0.62, y);
		float knee_bump = 1.0 - clamp(abs(y - 0.48) / 0.40, 0.0, 1.0);
		float tilt = foot_z / LEG_LENGTH;

		v.z += foot_z * hip_t + knee_bump * swing * 0.11 * move_w;
		// The body dips as the legs spread, so the planted boot stays on the ground.
		v.y += swing * 0.15 * knee_mask * move_w;
		// Crouch bends knees slightly forward while lowering hips.
		v.z += crouch_w * (1.0 - abs(hip_t - 0.5) * 2.0) * 0.14;
		v.y -= crouch_w * 0.19 * (y / LEG_LENGTH);
		float leg_pitch = tilt * 0.5;
		n = normalize(vec3(n.x, n.y * cos(leg_pitch) - n.z * sin(leg_pitch), n.y * sin(leg_pitch) + n.z * cos(leg_pitch)));
		return;
	}

	// 2. Upper body crouch + slight forward lean
	float torso_h = y - LEG_LENGTH;
	v.y -= crouch_w * 0.19;
	v.z += torso_h * (crouch_w * 0.11 + move_w * 0.075);

	// 3. Arms counter-swing while walking, steady raise when aiming (shoulder pivot y = 1.41)
	if (abs(v.x) > 0.155 && y < 1.44) {
		float arm_t = clamp((1.41 - y) / 0.58, 0.0, 1.0);
		float arm_side = v.x < 0.0 ? -1.0 : 1.0; // opposite to the leg on the same side
		float arm_swing = cos(stride) * arm_side * 0.20 * move_w * arm_t * (1.0 - aim_w * 0.7);
		v.z += arm_swing;
		v.y += abs(arm_swing) * 0.18;
	}

	// 4. Aim lift for forward-held hands / weapon
	if (aim_w > 0.001 && v.z > 0.12 && y > 0.85 && y < 1.65) {
		float lift_mask = clamp((v.z - 0.12) / 0.35, 0.0, 1.0);
		v.y += aim_w * 0.09 * lift_mask;
		v.z += aim_w * 0.05 * lift_mask;
	}

	// 5. Torso rises over the planted leg and dips as the feet pass apart.
	v.y += (abs(sin(stride)) - 0.5) * 0.034 * move_w;
}
