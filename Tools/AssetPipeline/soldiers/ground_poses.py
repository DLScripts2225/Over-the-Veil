"""Builds what Mixamo has no clip for: a soldier getting down from standing to kneeling to lying prone, rifle aimed.

Every bone's turn is given in world space (see animate.py), so a kneeling man can take his legs from the crouching clip
and his arms from the aiming one. In-between frames turn each bone and rebuild the body from the hips outwards.
"""
import math
from mathutils import Quaternion, Vector
import animate

STEPS = 24  # frames from standing to kneeling, and again from kneeling to prone
CLEARANCE = {"Hips": 0.13, "Spine2": 0.17, "LeftLeg": 0.065, "RightLeg": 0.065, "LeftForeArm": 0.05, "RightForeArm": 0.05,
             "LeftHand": 0.04, "RightHand": 0.04, "Head": 0.12}


def around(axis, degrees):
    return Quaternion(axis, math.radians(degrees))


def pitch(degrees):
    return around((1, 0, 0), degrees)


def is_leg(name):
    return name == "Hips" or any(k in name for k in ("Leg", "Foot", "Toe"))


def is_arm(name):
    return any(k in name for k in ("Arm", "Hand"))


def assemble(skel, turn, hips):
    """Places every bone from the hips outwards, then rests the lowest part on the ground."""
    place = {}
    for n in skel.names:
        p = skel.parent[n]
        place[n] = hips.copy() if p is None else place[p] + turn[p] @ (skel.head[n] - skel.head[p])
    lying = max(0.0, min(1.0, 1.0 - (turn["Spine2"] @ Vector((0, 0, 1))).z))
    limits = dict(CLEARANCE)
    for side in ("Left", "Right"):
        limits[side + "Foot"] = skel.head[side + "Foot"].z * (1 - lying) + 0.06 * lying
        limits[side + "ToeBase"] = skel.head[side + "ToeBase"].z * (1 - lying) + 0.03 * lying
    lift = max(limit - place[n].z for n, limit in limits.items())
    return turn, {n: p + Vector((0, 0, lift)) for n, p in place.items()}


def aim_arms_forward(skel, turn, hips, passes=6):
    """Swings the arms about the shoulders until the line between the palms, the rifle, points straight ahead and level."""
    for _ in range(passes):
        pose = assemble(skel, turn, hips)
        line = animate.palm(skel, pose, "Left") - animate.palm(skel, pose, "Right")
        swing = line.normalized().rotation_difference(Vector((0, -1, 0.02)).normalized())
        for n in skel.names:
            if is_arm(n):
                turn[n] = swing @ turn[n]
    return turn


def kneeling(skel, aim, crouch):
    turn = {n: (crouch[0][n] if is_leg(n) else aim[0][n]).copy() for n in skel.names}
    return assemble(skel, turn, crouch[1]["Hips"])


def prone(skel, aim, hips):
    body = around((0, 0, 1), -22)  # he lies at a slight angle behind the rifle
    bend = {"Hips": 89, "Spine": 80, "Spine1": 70, "Spine2": 62, "Neck": 38, "Head": 10}
    turn = {}
    for n in skel.names:
        side = 1 if n.startswith("Left") else -1
        if n in bend:
            turn[n] = (Quaternion() if n == "Head" else body) @ pitch(bend[n])
        elif "Shoulder" in n:
            turn[n] = body @ pitch(bend["Spine2"])
        elif is_arm(n):
            turn[n] = aim[0][n].copy()
        elif "Foot" in n or "Toe" in n:
            turn[n] = body @ around((0, 0, 1), 25 * side) @ pitch(150)
        elif is_leg(n):
            turn[n] = body @ around((0, 0, 1), 13 * side) @ pitch(90)
        else:
            turn[n] = turn[skel.parent[n]].copy()
    return assemble(skel, aim_arms_forward(skel, turn, hips), hips)


def slumped(skel, pose, hips):
    """Hit while lying down: the head drops, the arms give way and he rolls a little."""
    roll = around((0, 1, 0), 14)
    turn = {n: roll @ q for n, q in pose[0].items()}
    for n in skel.names:
        if "Head" in n:
            turn[n] = around((0, 0, 1), 30) @ pitch(78)
        elif n == "Neck":
            turn[n] = pitch(72)
        elif is_arm(n):
            turn[n] = around((0, 0, 1), 22 if n.startswith("Left") else -30) @ pitch(16) @ pose[0][n]
    return assemble(skel, turn, hips)


def between(skel, a, b, t):
    turn = {}
    for n in skel.names:
        q = b[0][n].copy()
        if q.dot(a[0][n]) < 0:
            q.negate()
        turn[n] = a[0][n].slerp(q, t)
    return assemble(skel, turn, a[1]["Hips"].lerp(b[1]["Hips"], t))


def ease(t):
    return t * t * (3 - 2 * t)


def build(skel, clips):
    """Returns the "down" clip (standing at 0, kneeling at STEPS, prone at 2 * STEPS) and "death_prone"."""
    stand = clips["aim"][0]
    kneel = kneeling(skel, stand, clips["crouch"][0])
    flat = prone(skel, stand, kneel[1]["Hips"] + Vector((0, 0.05, 0)))
    slump = slumped(skel, flat, flat[1]["Hips"])
    down = [between(skel, stand, kneel, ease(i / STEPS)) for i in range(STEPS)]
    down += [between(skel, kneel, flat, ease(i / STEPS)) for i in range(STEPS + 1)]
    return {"down": down, "death_prone": [between(skel, flat, slump, ease(min(1.0, i / 14))) for i in range(24)]}
