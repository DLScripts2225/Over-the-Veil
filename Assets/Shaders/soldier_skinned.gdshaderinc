// Human soldiers with motion-captured movement, drawn in batches: the skeleton's poses live in a texture and
// every man picks and blends his own from INSTANCE_CUSTOM. Living men use the same values as soldier_anim.gdshaderinc:
//   r = stride phase (radians; pi = one step)   g = step length in metres
//   b = posture: 0 standing, 1 kneeling, 2 prone; below 0 = crouching behind a parapet
//   a = half the aim weight + the jolt of a shot in whole numbers up to 12 (these values only have half precision);
//       from 16 to 30 = a bayonet thrust from start to finish
// The dead use g = -(death clip number, from 1) and r = how far he has fallen, 0..1.
// Shared by soldier_skinned.gdshader and, with MIST defined, soldier_skinned_mist.gdshader.

uniform sampler2D poses : filter_linear, repeat_disable; // two texels per bone (turn, joint position), one row per frame; the last row holds the rest pose
uniform vec3 rest_joints[96]; // joint positions of that last row, handed over once instead of read for every vertex
uniform sampler2D colour_map : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D normal_map : hint_normal, filter_linear_mipmap_anisotropic;
uniform sampler2D orm_map : filter_linear_mipmap_anisotropic; // occlusion, roughness, metal; alpha marks what glows
uniform vec3 glow_colour : source_color = vec3(1.0);
uniform float glow_energy = 0.0;
#ifdef MIST
uniform float mist = 1.0; // 1 = his legs dissolve into fog
#endif
uniform float hidden_bone = -1.0; // weapon left out for men who serve a gun

// First row and number of frames of each clip.
uniform vec2 clip_idle;
uniform vec2 clip_walk;
uniform vec2 clip_run;
uniform vec2 clip_aim;
uniform vec2 clip_crouch;
uniform vec2 clip_stab;
uniform vec2 clip_down; // aiming all the while: standing at its start, kneeling halfway, prone at its end
uniform vec2 clip_deaths[4];
uniform float walk_step = 0.74; // metres per step in the walk and run clips
uniform float run_step = 1.10;
uniform float upper_body_from = 9.0; // bone numbers from here on (spine, arms, head, rifle) can aim while the legs walk

const float FRAME_RATE = 30.0;

varying float man; // a stable random number per soldier
#ifdef MIST
varying vec3 posed; // the point in his own space
#endif

float hash1(float n) { return fract(sin(n * 127.1 + 311.7) * 43758.5453123); }

struct Move { vec4 turn; vec3 joint; };

Move sample_pose(float bone, float row) {
	vec2 size = vec2(textureSize(poses, 0));
	float v = (row + 0.5) / size.y;
	Move m;
	m.turn = textureLod(poses, vec2((bone * 2.0 + 0.5) / size.x, v), 0.0);
	m.joint = textureLod(poses, vec2((bone * 2.0 + 1.5) / size.x, v), 0.0).xyz;
	return m;
}

Move mix_pose(Move a, Move b, float t) {
	b.turn *= dot(a.turn, b.turn) < 0.0 ? -1.0 : 1.0;
	a.turn = mix(a.turn, b.turn, t);
	a.joint = mix(a.joint, b.joint, t); // joints blend cleanly however far the bone turns
	return a;
}

float looped(vec2 clip, float t) { return clip.x + fract(t) * clip.y; }

vec3 rotate(vec4 q, vec3 v) { return v + 2.0 * cross(q.xyz, cross(q.xyz, v) + q.w * v); }

void vertex() {
	man = hash1(float(INSTANCE_ID) + 1.0);
	float step_len = max(INSTANCE_CUSTOM.g, 0.0);
	bool dead = INSTANCE_CUSTOM.g < -0.5;
	float cycle = INSTANCE_CUSTOM.r / 6.28318530718;
	float still = TIME * FRAME_RATE * (0.85 + 0.3 * man);
	float move_w = clamp(step_len / walk_step, 0.0, 1.0);
	float run_w = clamp((step_len - walk_step) / (run_step - walk_step), 0.0, 1.0);
	bool stabbing = INSTANCE_CUSTOM.a > 15.5;
	float thrust = clamp((INSTANCE_CUSTOM.a - 16.0) / 14.0, 0.0, 1.0);
	float stab_w = stabbing ? smoothstep(0.0, 0.14, thrust) * (1.0 - smoothstep(0.84, 1.0, thrust)) : 0.0;
	float stab_row = clip_stab.x + thrust * (clip_stab.y - 1.0);
	float aim_w = stabbing ? 0.0 : clamp(fract(INSTANCE_CUSTOM.a) * 2.0, 0.0, 1.0);
	float jolt = stabbing ? 0.0 : floor(INSTANCE_CUSTOM.a) / 12.0;
	float down = clamp(INSTANCE_CUSTOM.b, 0.0, 2.0) * (1.0 - move_w);
	float down_w = smoothstep(0.0, 0.25, down);
	float down_row = clip_down.x + down * 0.5 * (clip_down.y - 1.0);
	// Men crouch behind a parapet, but rise to fire over it and to walk.
	float crouch_w = clamp(-INSTANCE_CUSTOM.b, 0.0, 1.0) * (1.0 - aim_w) * (1.0 - move_w);

	float idle_row = looped(clip_idle, still / clip_idle.y + man);
	float aim_row = looped(clip_aim, still / clip_aim.y + man * 3.7);
	float crouch_row = looped(clip_crouch, still / clip_crouch.y + man * 5.3);
	float walk_row = looped(clip_walk, cycle);
	float run_row = looped(clip_run, cycle);
	int fall = clamp(int(-INSTANCE_CUSTOM.g + 0.5) - 1, 0, 3);
	float death_row = clip_deaths[fall].x + clamp(INSTANCE_CUSTOM.r, 0.0, 1.0) * (clip_deaths[fall].y - 1.0);

	// Two bones a vertex do for a shadow, which is drawn up to four times over. The weights come heaviest first.
	int bones = IN_SHADOW_PASS ? 2 : 4;
	float share = IN_SHADOW_PASS ? 1.0 / max(CUSTOM1.x + CUSTOM1.y, 0.01) : 1.0;
	vec3 rest = VERTEX, position = vec3(0.0), normal = vec3(0.0), tangent = vec3(0.0);
	float upper = 0.0;
	bool hidden = false;
	for (int i = 0; i < bones; i++) {
		float weight = CUSTOM1[i] * share;
		if (weight < 0.004) {
			continue;
		}
		float bone = floor(CUSTOM0[i] + 0.5);
		hidden = hidden || bone == hidden_bone;
		Move m;
		if (dead) {
			m = sample_pose(bone, death_row);
		} else {
			if (move_w < 0.999) {
				m = sample_pose(bone, idle_row);
				if (move_w > 0.001) {
					m = mix_pose(m, sample_pose(bone, walk_row), move_w);
				}
			} else {
				m = sample_pose(bone, walk_row);
				if (run_w > 0.001) {
					m = mix_pose(m, sample_pose(bone, run_row), run_w);
				}
			}
			float aiming = bone >= upper_body_from ? aim_w : aim_w * (1.0 - move_w);
			if (aiming > 0.001) {
				m = mix_pose(m, sample_pose(bone, aim_row), aiming);
			}
			if (crouch_w > 0.001) {
				m = mix_pose(m, sample_pose(bone, crouch_row), crouch_w);
			}
			if (down_w > 0.001) {
				m = mix_pose(m, sample_pose(bone, down_row), down_w);
			}
			float stabs = bone >= upper_body_from ? stab_w : stab_w * (1.0 - move_w);
			if (stabs > 0.001) {
				m = mix_pose(m, sample_pose(bone, stab_row), stabs);
			}
			upper += bone >= upper_body_from ? weight : 0.0;
		}
		vec4 q = normalize(m.turn);
		position += (rotate(q, rest - rest_joints[int(bone)]) + m.joint) * weight;
		normal += rotate(q, NORMAL) * weight;
		tangent += rotate(q, TANGENT) * weight;
	}
	VERTEX = position + vec3(0.0, -0.012, -0.045) * jolt * upper;
#ifdef MIST
	posed = VERTEX;
#endif
	if (hidden) {
		VERTEX = vec3(0.0); // folds the weapon away to nothing
	}
	NORMAL = normalize(normal);
	TANGENT = normalize(tangent);
	BINORMAL = normalize(cross(NORMAL, TANGENT));
}

void fragment() {
	vec3 colour = texture(colour_map, UV).rgb;
	vec4 orm = texture(orm_map, UV);
#ifdef MIST
	float drift = 0.10 * sin(posed.x * 9.0 + TIME * 1.3 + man * 20.0) + 0.08 * sin(posed.z * 13.0 - TIME * 1.7);
	float solid = smoothstep(0.02, 0.80, posed.y + drift);
	if (fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715)))) > mix(1.0, solid + 0.04, mist)) {
		discard;
	}
#endif
	// No two coats have faded or been dirtied alike.
	float fade = fract(man * 7.31), dirt = fract(man * 13.7);
	colour *= mix(vec3(0.80, 0.82, 0.86), vec3(1.10, 1.08, 1.04), fade);
	colour = mix(colour, vec3(dot(colour, vec3(0.33))) * vec3(1.05, 0.93, 0.76), 0.10 + 0.30 * dirt);
	ALBEDO = colour;
	NORMAL_MAP = texture(normal_map, UV).rgb;
	AO = orm.r;
	AO_LIGHT_AFFECT = 0.45;
	ROUGHNESS = orm.g;
	METALLIC = orm.b;
	SPECULAR = 0.35;
	EMISSION = glow_colour * clamp((1.0 - orm.a) / 0.8, 0.0, 1.0) * glow_energy * (0.8 + 0.2 * sin(TIME * 2.3 + man * 30.0));
}
