"""Fits Mixamo clips to an MPFB skeleton and samples them as one rigid move per bone and frame.

Each sample is (turn, place): a rest-pose point v follows its bone as turn @ (v - rest head) + place.
"""
import math
import os
import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

PREFIX = "mixamorig:"
LOOP_FRAMES = 32
# name: (file, kind). Gaits are cut to one cycle that starts with the right foot landing in front.
CLIPS = {
    "idle": ("Rifle Idle", "loop"), "walk": ("Rifle Walk", "gait"), "run": ("Rifle Run", "gait"), "aim": ("Rifle Aiming Idle", "loop"),
    "crouch": ("Idle Crouching", "loop"), "stab": ("Bayonet Stab", "once"),
    "death_front": ("Death From The Front", "death"), "death_back": ("Falling Back Death", "death"), "death_rifle": ("Rifle Death", "death"),
}


def short(name):
    return name.split(":")[-1]


def load_clip(path):
    """Returns (rest matrices, parents, frames of matrices) of a Mixamo FBX in world space, then removes it again."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    rig = next(o for o in new if o.type == "ARMATURE")
    first, last = (int(round(v)) for v in rig.animation_data.action.frame_range)
    unit = rig.matrix_world.copy()
    rest = {short(b.name): unit @ b.matrix_local for b in rig.data.bones}
    tails = {short(b.name): unit @ b.tail_local for b in rig.data.bones}
    frames = []
    for f in range(first, last + 1):
        bpy.context.scene.frame_set(f)
        frames.append({short(b.name): rig.matrix_world @ b.matrix for b in rig.pose.bones})
    for o in new:
        bpy.data.objects.remove(o)
    return rest, tails, frames


class Skeleton:
    def __init__(self, rig):
        self.names = [short(b.name) for b in rig.data.bones]
        self.parent = {short(b.name): short(b.parent.name) if b.parent else None for b in rig.data.bones}
        self.head = {short(b.name): b.head_local.copy() for b in rig.data.bones}
        self.tail = {short(b.name): b.tail_local.copy() for b in rig.data.bones}
        self.child = {}
        for n in self.names:
            kids = [k for k in self.names if self.parent[k] == n]
            self.child[n] = next((k for k in kids if "Middle" in k or "Index" not in k and "Thumb" not in k and "Ring" not in k and "Pinky" not in k), None)

    def direction(self, name, head=None, tail=None):
        head, tail = head or self.head, tail or self.tail
        end = head[self.child[name]] if self.child[name] else tail[name]
        return (end - head[name]).normalized()


def rest_alignment(skel, src_rest, src_tail):
    """Turns that carry our A-pose limbs into the T-pose the clips were made for."""
    src_head = {n: m.translation for n, m in src_rest.items()}
    align = {}
    for n in skel.names:
        parent = align.get(skel.parent[n], Quaternion())
        if not any(k in n for k in ("Arm", "Hand", "UpLeg", "Leg")):
            align[n] = Quaternion()
            continue
        ours = parent @ skel.direction(n)
        align[n] = ours.rotation_difference(skel.direction(n, src_head, src_tail)) @ parent
    return align


def retarget(skel, src_rest, src_tail, frames):
    align = rest_alignment(skel, src_rest, src_tail)
    rest_turn = {n: m.to_quaternion().inverted() for n, m in src_rest.items()}
    scale = skel.head["Hips"].z / src_rest["Hips"].translation.z
    out = []
    for frame in frames:
        turn, place = {}, {}
        for n in skel.names:
            turn[n] = (frame[n].to_quaternion() @ rest_turn[n] @ align[n]).normalized()
            p = skel.parent[n]
            if p is None:
                place[n] = skel.head[n] + (frame[n].translation - src_rest[n].translation) * scale
            else:
                place[n] = place[p] + turn[p] @ (skel.head[n] - skel.head[p])
        out.append((turn, place))
    return out


def rotate_clip(clip, angle):
    q = Quaternion((0, 0, 1), angle)
    return [({n: q @ t for n, t in turn.items()}, {n: q @ p for n, p in place.items()}) for turn, place in clip]


def shift(clip, offset):
    """Moves every frame by offset(index)."""
    return [(turn, {n: p + offset(i) for n, p in place.items()}) for i, (turn, place) in enumerate(clip)]


def blend(a, b, t):
    turn = {}
    for n in a[0]:
        q = b[0][n].copy()
        if q.dot(a[0][n]) < 0:
            q.negate()
        turn[n] = a[0][n].slerp(q, t)
    return turn, {n: a[1][n].lerp(b[1][n], t) for n in a[1]}


def resample(clip, count, start=0.0):
    """`count` evenly spaced poses round a looping clip whose last frame equals its first."""
    period = len(clip) - 1
    out = []
    for i in range(count):
        at = (start + i * period / count) % period
        k = int(at)
        out.append(blend(clip[k], clip[k + 1], at - k))
    return out


def palm(skel, pose, side):
    """Middle of the gripping palm."""
    turn, place = pose
    hand, middle, index, pinky = (f"{side}Hand", f"{side}HandMiddle1", f"{side}HandIndex1", f"{side}HandPinky1")
    along = place[middle] - place[hand]
    across = place[index] - place[pinky]
    normal = along.cross(across).normalized() * (1 if side == "Left" else -1)
    return place[hand] + along * 0.80 + normal * 0.030


def add_rifle(skel, clips):
    """Adds a "Rifle" bone: gripped by the right hand, lying in the left, top side up when aiming."""
    def direction(pose):
        return (palm(skel, pose, "Left") - palm(skel, pose, "Right")).normalized()

    def basis(d, up):
        up = (up - d * up.dot(d)).normalized()
        return Matrix((up.cross(d) * 1.0, -d, up)).transposed().to_quaternion()  # the model's muzzle points to -Y, its top to +Z
    aim = clips["aim"][0]
    up_in_hand = aim[0]["RightHand"].inverted() @ Vector((0, 0, 1))
    for name, clip in clips.items():
        in_hand = None
        for turn, place in clip:
            grip = palm(skel, (turn, place), "Right")
            free = basis(direction((turn, place)), turn["RightHand"] @ up_in_hand)
            if name.startswith("death"):  # the left hand lets go, so the rifle stays with the right
                in_hand = in_hand or turn["RightHand"].inverted() @ free
                free = turn["RightHand"] @ in_hand
            turn["Rifle"], place["Rifle"] = free, grip


def build(rig, folder):
    """Returns (skeleton, {name: frames}, {name: metres per cycle})."""
    skel = Skeleton(rig)
    clips, stride = {}, {}
    for name, (file, kind) in CLIPS.items():
        rest, tails, frames = load_clip(os.path.join(folder, file + ".fbx"))
        clip = retarget(skel, rest, tails, frames)
        hips = [place["Hips"].copy() for _, place in clip]
        if kind == "gait":
            travel = hips[-1] - hips[0]
            travel.z = 0
            clip = rotate_clip(clip, math.atan2(-travel.x, travel.y) + math.pi if travel.length > 0.1 else 0.0)
            hips = [place["Hips"].copy() for _, place in clip]
            travel = hips[-1] - hips[0]
            travel.z = 0
            stride[name] = travel.length
            count = len(clip) - 1
            mean = sum((h - travel * (i / count) for i, h in enumerate(hips[:-1])), Vector()) / count
            clip = shift(clip, lambda i: Vector((-mean.x, -mean.y, 0)) - travel * (i / count))
            # Start where the right foot is furthest forward (forward is -Y).
            lead = min(range(count), key=lambda i: clip[i][1]["RightFoot"].y)
            clip = resample(clip, LOOP_FRAMES, lead)
        else:
            clip = shift(clip, lambda i, h=hips[0]: Vector((-h.x, -h.y, 0)))
            if kind == "loop":
                clip = clip[:-1]
        clips[name] = clip
    add_rifle(skel, clips)
    # Mixamo aims a little off to one side; turn the standing clips so the rifle points straight ahead.
    d = clips["aim"][0][0]["Rifle"] @ Vector((0, -1, 0))
    off = math.atan2(d.x, -d.y)
    print(f"INFO aim is {math.degrees(off):.0f} degrees off, strides {stride}")
    for name in ("aim", "stab"):
        clips[name] = rotate_clip(clips[name], -off)
    for name, clip in clips.items():
        ground(skel, clip, name.startswith("death"))
    import ground_poses
    made = ground_poses.build(skel, clips)
    add_rifle(skel, {"aim": [(dict(t), dict(p)) for t, p in clips["aim"]], **made})
    clips.update(made)
    return skel, clips, stride


def ground(skel, clip, falling):
    """Lifts or lowers a clip so that its lowest boot rests on the ground."""
    feet = ("LeftFoot", "RightFoot", "LeftToeBase", "RightToeBase")
    used = clip[:3] if falling else clip
    low = min(place[f].z - skel.head[f].z for _, place in used for f in feet)
    for _, place in clip:
        for n in place:
            place[n] = place[n] - Vector((0, 0, low))


def skin(points, weights, skel, rifle_rest, pose):
    """Poses rest points on the CPU, for previews. `weights` is a list of {bone: weight}."""
    turn, place = pose
    heads = {**skel.head, "Rifle": rifle_rest}
    out = np.empty_like(points)
    for i, (p, w) in enumerate(zip(points, weights)):
        v = Vector(p)
        total = sum(w.values())
        out[i] = sum(((turn[b] @ (v - heads[b]) + place[b]) * (k / total) for b, k in w.items()), Vector())
    return out
