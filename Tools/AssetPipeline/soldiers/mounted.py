"""Movements of a rider and his horse, worked out joint by joint (there is no motion capture of horses).

Everything is in Blender space: the horse faces -Y. A pose is ({bone: turn}, {bone: place}) as in animate.py.
"""
import math
import os
import pickle
import animate
from common import RIFLE_REST
from forge import G
from horse import JOINTS, REST
from mathutils import Matrix, Quaternion, Vector

X = Vector((1, 0, 0))
STRIDE = {"walk": 1.8, "run": 4.4}
FRAMES = 32


class Skeleton:
    """The horse's bones, then the rider's."""

    def __init__(self, rider):
        self.rider = rider
        self.names = list(JOINTS) + rider.names
        self.head = {**{b: G(*j[0]) + REST for b, j in JOINTS.items()}, **rider.head}


def aim_bone(rest, wanted):
    return rest.rotation_difference(wanted)


def bend(root, target, a, b, pole):
    """Middle joint of a two-bone limb from root towards target, bulging towards `pole`; also where the limb really ends."""
    d = target - root
    length = min(d.length, (a + b) * 0.998)
    d.normalize()
    along = (a * a - b * b + length * length) / (2 * length)
    out = (pole - d * pole.dot(d)).normalized()
    return root + d * along + out * math.sqrt(max(0.0, a * a - along * along)), root + d * length


def horse(hooves, lift=0.0, pitch=0.0, neck=0.0, nod=0.0, tail=0.0, swish=0.0):
    """hooves: {"FL": (forward of its resting place, height, toe angle)}. Returns the pose in the horse's own frame, plus the frame."""
    pivot = Vector((0, 0.05, 1.25))
    body = Matrix.Translation(pivot + Vector((0, 0, lift))) @ Matrix.Rotation(pitch, 4, "X") @ Matrix.Translation(-pivot)
    inside = body.inverted()
    turn, place = {}, {}
    start = {b: G(*j[0]) for b, j in JOINTS.items()}
    end = {b: G(*j[1]) for b, j in JOINTS.items()}
    still = Quaternion()
    for b in ("HBody", "HRump"):
        turn[b], place[b] = still.copy(), start[b].copy()
    at = start["HNeck"].copy()
    for b, angle in (("HNeck", neck), ("HCrest", neck * 1.35), ("HHead", neck * 0.6 + nod)):
        turn[b], place[b] = Quaternion(X, angle), at.copy()
        at = at + turn[b] @ (end[b] - start[b])
    at = start["HTail"].copy()
    for b, k in (("HTail", 0.7), ("HSwitch", 1.0)):
        turn[b], place[b] = Quaternion(Vector((0, 1, 0)), swish * k) @ Quaternion(X, -tail * k), at.copy()
        at = at + turn[b] @ (end[b] - start[b])
    for leg, (reach, up, toe) in hooves.items():
        bones = [f"H{leg}{k}" for k in range(4)]
        rest = [end[b] - start[b] for b in bones]
        front = leg[0] == "F"
        swing = reach * (0.42 if front else 0.55)
        turn[bones[0]] = Quaternion(X, -max(-0.75, min(0.75, swing * (1.5 if front else 1.7))))
        top = start[bones[0]] + turn[bones[0]] @ rest[0]
        pastern = Quaternion(X, toe) @ rest[3]
        hoof = inside @ (end[bones[3]] + Vector((0, -reach, up)))
        fetlock = hoof - pastern
        knee, fetlock = bend(top, fetlock, rest[1].length, rest[2].length, Vector((0, -1 if front else 1, 0.15)))
        place[bones[0]] = start[bones[0]].copy()
        for b, a, c, r in ((bones[1], top, knee, rest[1]), (bones[2], knee, fetlock, rest[2])):
            turn[b], place[b] = aim_bone(r, c - a), a.copy()
        turn[bones[3]], place[bones[3]] = Quaternion(X, toe), fetlock.copy()
    return (turn, place), body


def carried(pose, body):
    q = body.to_quaternion()
    return {b: q @ t for b, t in pose[0].items()}, {b: body @ p for b, p in pose[1].items()}


class Rider:
    def __init__(self, skel, grip):
        self.skel = skel
        self.parents = [(b, skel.parent[b]) for b in skel.names]
        self.grip = {}  # how the fingers close, relative to the hand
        for side in ("Left", "Right"):
            hand = grip[0][side + "Hand"].inverted()
            for b in skel.names:
                if b.startswith(side + "Hand") and b != side + "Hand":
                    self.grip[b] = hand @ grip[0][b]

    def pose(self, lean=0.08, sabre=(-0.30, -0.28, 1.16), blade=(-0.05, 0.12, 1.0), rise=0.0, look=0.0, knees=0.0):
        """Seated. `sabre` is where the right fist is and `blade` where it points; the left hand holds the reins."""
        s, head = self.skel, self.skel.head
        turn = {b: Quaternion(X, lean * 0.4) for b in s.names}
        seat = Vector((0, 0.04, 1.665 + rise))
        for b in s.names:
            if b.startswith("Spine") or "Shoulder" in b:
                turn[b] = Quaternion(X, lean)
        turn["Neck"], turn["Head"] = Quaternion(X, lean * 0.5), Quaternion(Vector((0, 0, 1)), look) @ Quaternion(X, lean * 0.1)
        for side, k in (("Left", 1), ("Right", -1)):
            thigh, shin = Vector((k * 0.56, -0.66 + knees * 0.2, -0.50 - knees * 0.2)).normalized(), Vector((-k * 0.08, 0.22 + knees * 0.4, -1)).normalized()
            turn[side + "UpLeg"] = aim_bone(s.direction(side + "UpLeg"), thigh)
            turn[side + "Leg"] = aim_bone(s.direction(side + "Leg"), shin)
            foot = Quaternion(Vector((0, 0, 1)), k * 0.15) @ Quaternion(X, 0.10)
            turn[side + "Foot"] = foot
            for b in s.names:
                if b.startswith(side + "Toe"):
                    turn[b] = foot.copy()
        place = {}

        def settle():
            for b, parent in self.parents:
                place[b] = place[parent] + turn[parent] @ (head[b] - head[parent]) if parent else seat.copy()
        settle()
        for side, fist, points in (("Right", Vector(sabre), Vector(blade)), ("Left", Vector((0.05, -0.30, 1.76 + rise * 0.5)), Vector((0.1, -0.2, 1)))):
            k = 1 if side == "Left" else -1
            if side == "Right":
                fist = place["Spine2"] + Quaternion(X, lean * 0.5) @ (fist - Vector((0, 0, 1.30)))
            arm, fore, hand = side + "Arm", side + "ForeArm", side + "Hand"
            along, across = (head[side + "HandMiddle1"] - head[hand]).normalized(), (head[side + "HandIndex1"] - head[side + "HandPinky1"])
            shoulder = place[arm]
            upper, lower = (head[fore] - head[arm]).length, (head[hand] - head[fore]).length
            elbow, wrist = bend(shoulder, fist, upper, lower, Vector((k * 0.7, 0.5, -1)))
            turn[arm], turn[fore] = aim_bone(head[fore] - head[arm], elbow - shoulder), aim_bone(head[hand] - head[fore], wrist - elbow)
            # The fist closes round the grip: knuckle line along the blade, fingers carrying on from the forearm.
            up = points.normalized()
            ahead = (wrist - elbow)
            ahead = ahead - up * ahead.dot(up)
            ahead = ahead.normalized() if ahead.length > 0.02 else Vector((0, -1, 0))
            across = (across - along * across.dot(along)).normalized()
            old = Matrix((across, along, across.cross(along))).transposed()
            turn[hand] = (Matrix((up, ahead, up.cross(ahead))).transposed() @ old.transposed()).to_quaternion()
            for b, q in self.grip.items():
                if b.startswith(side):
                    turn[b] = turn[hand] @ q
        settle()
        d = Vector(blade).normalized()
        top = Vector((0, -1, 0)) if abs(d.z) > 0.7 else Vector((0, 0, 1))
        top = (top - d * top.dot(d)).normalized()
        turn["Rifle"] = Matrix((top.cross(d), -d, top)).transposed().to_quaternion()
        place["Rifle"] = animate.palm(s, (turn, place), "Right")
        return turn, place


def pair(beast, rider):
    pose, body = beast
    a, b = carried(pose, body), carried(rider, body)
    return {**a[0], **b[0]}, {**a[1], **b[1]}


def step(t, touch, duty, stride, height, centre=0.0):
    """Where one hoof is at time t of the cycle (0..1): (reach, height, toe)."""
    p = (t - touch) % 1.0
    half = duty * stride / 2
    if p < duty:
        k = p / duty
        return centre + half - 2 * half * k, 0.0, 0.55 * max(0.0, k - 0.75) * 4 * 0.5
    k = (p - duty) / (1 - duty)
    ease = k * k * (3 - 2 * k)
    return centre - half + 2 * half * ease, height * math.sin(math.pi * k) ** 0.9, 1.25 * math.sin(math.pi * min(1.0, k * 1.25)) * (k < 0.8)


def build(rig, work):
    """Returns (skeleton, clips, strides). Fingers and the fallen rider come from the rifle movements."""
    with open(os.path.join(work, "moves_rifle.pickle"), "rb") as f:
        plain, _ = pickle.load(f)
    lift = lambda frame: ({b: Quaternion(q) for b, q in frame[0].items()}, {b: Vector(p) for b, p in frame[1].items()})
    man = animate.Skeleton(rig)
    rider = Rider(man, lift(plain["idle"][0]))
    wave = lambda t, k=1, off=0.0: math.sin(math.tau * (k * t + off))
    still = {leg: (0.0, 0.0, 0.0) for leg in ("FL", "FR", "BL", "BR")}

    def stand(t, **rides):
        hooves = {**still, "BL": (0.10, 0.0, 0.0), "FR": (-0.05, 0.0, 0.0)}
        beast = horse(hooves, 0.004 * wave(t, 2), 0.0, 0.10 + 0.05 * wave(t) + 0.03 * wave(t, 2, 0.2), 0.05 * wave(t, 3, 0.1), 0.0, 0.16 * wave(t, 2) * (0.5 + 0.5 * wave(t, 1, 0.3)))
        return pair(beast, rider.pose(**{"look": 0.25 * wave(t, 1, 0.4), **rides}))
    clips = {"idle": [stand(k / 96) for k in range(96)]}
    walk, run = [], []
    for k in range(FRAMES):
        t = k / FRAMES
        feet = {leg: step(t, at, 0.62, STRIDE["walk"], 0.13) for leg, at in (("BL", 0.0), ("FL", 0.25), ("BR", 0.5), ("FR", 0.75))}
        walk.append(pair(horse(feet, -0.035 + 0.012 * wave(t, 2), 0.012 * wave(t, 2, 0.25), 0.14 + 0.07 * wave(t, 2, 0.1), 0.0, 0.05, 0.10 * wave(t)), rider.pose(0.09 + 0.02 * wave(t, 2), rise=0.008 * wave(t, 2, 0.3))))
        feet = {leg: step(t, at, 0.235, STRIDE["run"], up, c) for leg, at, up, c in (("BL", 0.0, 0.30, 0.10), ("BR", 0.11, 0.30, 0.10), ("FL", 0.36, 0.40, 0.02), ("FR", 0.48, 0.40, 0.02))}
        beat = wave(t, 1, -0.12)
        body = horse(feet, -0.07 + 0.055 * wave(t, 1, 0.45), 0.075 * beat, 0.42 + 0.13 * wave(t, 1, 0.12), -0.22, 0.95, 0.05 * wave(t, 2))
        run.append(pair(body, rider.pose(0.52 - 0.06 * beat, sabre=(-0.26, -0.66, 1.36), blade=(0.06, -1.0, 0.02), rise=0.05 + 0.025 * wave(t, 1, 0.1), knees=0.35)))
    clips["walk"], clips["run"] = walk, run
    ready = dict(lean=0.16, sabre=(-0.34, -0.46, 1.52), blade=(0.0, -0.75, 0.62))
    clips["aim"] = [stand(k / 96, **ready) for k in range(96)]
    clips["crouch"] = [stand(k / 96) for k in range(96)]
    cut = [(0.0, (-0.30, -0.28, 1.16), (-0.05, 0.12, 1.0)), (0.28, (-0.46, 0.05, 1.86), (-0.15, 0.85, 0.7)), (0.45, (-0.40, -0.55, 1.42), (-0.35, -1.0, -0.15)), (0.60, (-0.10, -0.50, 0.96), (0.55, -0.55, -0.75)), (1.0, (-0.30, -0.28, 1.16), (-0.05, 0.12, 1.0))]
    slash = []
    for k in range(48):
        t = k / 47
        i = next(i for i in range(len(cut) - 1) if t <= cut[i + 1][0])
        (t0, a0, b0), (t1, a1, b1) = cut[i], cut[i + 1]
        u = (t - t0) / (t1 - t0)
        u = u * u * (3 - 2 * u)
        swing = math.sin(math.pi * t)
        slash.append(stand(t, lean=0.10 + 0.30 * swing, sabre=tuple(Vector(a0).lerp(Vector(a1), u)), blade=tuple(Vector(b0).normalized().lerp(Vector(b1).normalized(), u))))
    clips["stab"] = slash
    clips["down"] = [stand(0.0) for _ in range(49)]

    def fall(side, nose, frames=80):
        """The forelegs give way, the horse rolls onto its side and the rider is thrown clear."""
        thrown = [lift(f) for f in plain["death_back"]]
        out = []
        for k in range(frames):
            t = k / (frames - 1)
            sink, over = min(1.0, t / 0.40) ** 1.5, max(0.0, min(1.0, (t - 0.22) / 0.42))
            over = over * over * (3 - 2 * over)
            limp = {"FL": (-0.35 * sink + 0.65 * over, 0.42 * sink, 1.2 * sink * (1 - over)), "FR": (-0.45 * sink + 0.40 * over, 0.38 * sink, 1.3 * sink * (1 - 0.6 * over)),
                    "BL": (0.10 + 0.05 * over, 0.10 * over, 0.3 * over), "BR": (-0.25 * over, 0.16 * over, 0.7 * over)}
            settle = 0.05 * math.sin(math.pi * max(0.0, min(1.0, (t - 0.64) / 0.2)))
            pose, body = horse(limp, 0.0, 0.0, 0.35 * sink * nose + 0.35 * over, 0.2 * over, 0.2, 0.0)
            drop = -0.42 * sink * (1 - over) - 0.93 * over + settle
            tip = Matrix.Translation((side * 0.35 * over, -0.75 * sink * nose, drop)) @ Matrix.Translation((0, 0, 1.25)) @ Matrix.Rotation(side * 1.50 * over, 4, "Y") @ Matrix.Rotation(0.30 * nose * sink * (1 - over), 4, "X") @ Matrix.Translation((0, 0, -1.25))
            seated = carried(rider.pose(lean=0.1 + 0.6 * sink, sabre=(-0.5, -0.3, 1.3 + 0.3 * sink), blade=(-0.6, -0.5, 0.6)), tip)
            beast = carried(pose, tip @ body)
            free = max(0.0, min(1.0, (t - 0.20) / 0.45))
            fallen = thrown[min(len(thrown) - 1, int(max(0.0, (t - 0.15) / 0.75) * (len(thrown) - 1)))]
            arc = Vector((side * 1.95, -0.75 * nose - 0.3, 0.55 * math.sin(math.pi * free)))
            fallen = (fallen[0], {b: p + arc for b, p in fallen[1].items()})
            man_pose = animate.blend(seated, fallen, free * free * (3 - 2 * free))
            out.append(({**beast[0], **man_pose[0]}, {**beast[1], **man_pose[1]}))
        return out
    clips["death_front"], clips["death_back"], clips["death_rifle"] = fall(1, 1.0), fall(-1, 0.4), fall(-1, 1.0)
    clips["death_prone"] = clips["death_front"]
    return Skeleton(man), clips, dict(STRIDE)
