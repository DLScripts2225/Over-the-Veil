"""Procedural, bakeable materials: worn cloth, skin, leather, steel and mud. Colours are linear."""
import bpy


class Graph:
    def __init__(self, name, rough, metal):
        self.mat = bpy.data.materials.new(name)
        self.mat.use_nodes = True
        self.nodes, self.links = self.mat.node_tree.nodes, self.mat.node_tree.links
        self.bsdf = self.nodes["Principled BSDF"]
        self.bsdf.inputs["Roughness"].default_value = rough
        self.bsdf.inputs["Metallic"].default_value = metal
        self.mat["metal"] = metal
        self.pos = self.nodes.new("ShaderNodeNewGeometry").outputs["Position"]

    def noise(self, scale, detail=4.0, stretch=None):
        n = self.nodes.new("ShaderNodeTexNoise")
        n.inputs["Scale"].default_value, n.inputs["Detail"].default_value = scale, detail
        vec = self.pos
        if stretch:
            m = self.nodes.new("ShaderNodeMapping")
            m.inputs["Scale"].default_value = stretch
            self.links.new(vec, m.inputs["Vector"])
            vec = m.outputs["Vector"]
        self.links.new(vec, n.inputs["Vector"])
        return n.outputs["Fac"]

    def ramp(self, value, low, high, a=0.0, b=1.0):
        n = self.nodes.new("ShaderNodeMapRange")
        n.interpolation_type = "SMOOTHSTEP"
        for key, v in (("From Min", low), ("From Max", high), ("To Min", a), ("To Max", b)):
            n.inputs[key].default_value = v
        self.links.new(value, n.inputs["Value"])
        return n.outputs["Result"]

    def math(self, op, a, b):
        n = self.nodes.new("ShaderNodeMath")
        n.operation = op
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                self.links.new(v, n.inputs[i])
        return n.outputs[0]

    def mix(self, factor, a, b):
        n = self.nodes.new("ShaderNodeMix")
        n.data_type = "RGBA"
        for socket, v in ((n.inputs[0], factor), (n.inputs[6], a), (n.inputs[7], b)):
            if isinstance(v, tuple):
                socket.default_value = (*v, 1.0)
            elif isinstance(v, (int, float)):
                socket.default_value = v
            else:
                self.links.new(v, socket)
        return n.outputs[2]

    def axis(self, name):
        n = self.nodes.new("ShaderNodeSeparateXYZ")
        self.links.new(self.pos, n.inputs[0])
        return n.outputs[name]

    def attribute(self, name):
        n = self.nodes.new("ShaderNodeAttribute")
        n.attribute_name = name
        return n.outputs["Fac"]

    def bump(self, height, distance, strength=0.6):
        n = self.nodes.new("ShaderNodeBump")
        n.inputs["Distance"].default_value, n.inputs["Strength"].default_value = distance, strength
        self.links.new(height, n.inputs["Height"])
        self.links.new(n.outputs["Normal"], self.bsdf.inputs["Normal"])

    def finish(self, colour, rough=None):
        self.links.new(colour, self.bsdf.inputs["Base Color"])
        if rough is not None:
            self.links.new(rough, self.bsdf.inputs["Roughness"])
        return self.mat


MUD, WET_MUD = (0.105, 0.075, 0.045), (0.045, 0.032, 0.02)


def add_mud(g, colour, line, fade=0.22, strength=1.0):
    """Caked mud below `line` metres, ragged at the edge, with splashes above it."""
    z = g.axis("Z")
    ragged = g.math("ADD", z, g.ramp(g.noise(9.0), 0.25, 0.75, -0.16, 0.16))
    caked = g.math("MULTIPLY", g.ramp(ragged, line - fade, line + fade, 1.0, 0.0), strength)
    splash = g.math("MULTIPLY", g.ramp(g.noise(38.0, 2.0), 0.6, 0.68), g.ramp(z, line, line + 0.6, 0.8, 0.0))
    amount = g.math("MAXIMUM", caked, splash)
    mud = g.mix(g.noise(24.0), WET_MUD, MUD)
    return g.mix(amount, colour, mud), amount


def wool(name, colour, mud_line=0.5, wear=0.35, mud_strength=0.9):
    g = Graph(name, 0.95, 0.0)
    dark = tuple(c * 0.55 for c in colour)
    faded = tuple(min(1.0, c * 1.25 + 0.015) for c in colour)
    base = g.mix(g.ramp(g.noise(3.2), 0.3, 0.7), colour, faded)
    base = g.mix(g.math("MULTIPLY", g.ramp(g.noise(7.0, 6.0), 0.45, 0.75), wear), base, dark)
    base = g.mix(g.ramp(g.noise(420.0, 2.0), 0.3, 0.7, 0.0, 0.35), base, dark)
    stain = g.math("MULTIPLY", g.ramp(g.noise(5.0, 7.0), 0.46, 0.68), wear * 1.5)
    base = g.mix(stain, base, (0.075, 0.062, 0.046))
    base, mud = add_mud(g, base, mud_line, strength=mud_strength)
    g.bump(g.math("ADD", g.math("MULTIPLY", g.noise(420.0, 2.0), 0.35), g.math("MULTIPLY", mud, g.noise(60.0))), 0.0018)
    return g.finish(base, g.ramp(mud, 0.0, 1.0, 0.95, 0.72))


def leather(name, colour, mud_line=0.0, rough=0.55):
    g = Graph(name, rough, 0.0)
    worn = tuple(min(1.0, c * 1.9 + 0.02) for c in colour)
    base = g.mix(g.ramp(g.noise(26.0, 6.0), 0.5, 0.72, 0.0, 0.7), colour, worn)
    base, mud = add_mud(g, base, mud_line, fade=0.08) if mud_line > 0 else (base, 0.0)
    g.bump(g.noise(130.0, 5.0), 0.0012)
    return g.finish(base, g.ramp(g.noise(30.0), 0.3, 0.7, rough - 0.12, rough + 0.2))


def steel(name, colour, metal=0.8, rough=0.45, paint=None):
    """Bare steel, or painted steel chipped back to metal when `paint` is given."""
    g = Graph(name, rough, metal if paint is None else 0.15)
    base = g.mix(g.ramp(g.noise(16.0, 6.0), 0.52, 0.7, 0.0, 0.75), colour, (0.075, 0.035, 0.018))
    if paint:
        dull = tuple(c * 0.6 for c in paint)
        coat = g.mix(g.ramp(g.noise(9.0, 6.0), 0.35, 0.7), paint, dull)
        base = g.mix(g.ramp(g.noise(48.0, 6.0), 0.66, 0.7), coat, base)
        base = g.mix(g.ramp(g.noise(12.0, 5.0), 0.55, 0.72, 0.0, 0.7), base, MUD)
    g.bump(g.noise(90.0, 4.0), 0.0006)
    return g.finish(base, g.ramp(g.noise(22.0, 5.0), 0.3, 0.7, rough - 0.12, rough + 0.22))


def wood(name, colour):
    g = Graph(name, 0.5, 0.0)
    dark = tuple(c * 0.4 for c in colour)
    grain = g.noise(60.0, 5.0, stretch=(1.0, 0.05, 1.0))
    base = g.mix(g.ramp(grain, 0.35, 0.68), dark, colour)
    base = g.mix(g.ramp(g.noise(11.0, 5.0), 0.55, 0.75, 0.0, 0.6), base, dark)
    g.bump(grain, 0.0006)
    return g.finish(base)


def skin(name, light=(0.47, 0.285, 0.195), dark=(0.40, 0.225, 0.145), flush=0.30):
    """Weathered face and hands. Reads the painted masks lips, brow, stubble, flush and socket."""
    g = Graph(name, 0.55, 0.0)
    base = g.mix(g.ramp(g.noise(14.0), 0.3, 0.7), dark, light)
    base = g.mix(g.math("MULTIPLY", g.attribute("flush"), flush), base, (0.42, 0.13, 0.085))
    base = g.mix(g.math("MULTIPLY", g.attribute("socket"), 0.6), base, (0.16, 0.075, 0.055))
    hair = g.ramp(g.noise(900.0, 1.0), 0.38, 0.6, 0.35, 1.0)
    base = g.mix(g.math("MULTIPLY", g.math("MULTIPLY", g.attribute("stubble"), hair), 0.62), base, (0.075, 0.05, 0.036))
    base = g.mix(g.math("MULTIPLY", g.attribute("lips"), 0.6), base, (0.27, 0.095, 0.075))
    base = g.mix(g.math("MULTIPLY", g.attribute("brow"), hair), base, (0.035, 0.022, 0.014))
    base = g.mix(g.math("MULTIPLY", g.attribute("scalp"), hair), base, (0.030, 0.020, 0.013))
    dirt = g.math("MULTIPLY", g.ramp(g.noise(11.0, 6.0), 0.44, 0.66), 0.72)
    base = g.mix(dirt, base, (0.10, 0.066, 0.042))
    g.bump(g.math("ADD", g.noise(260.0, 3.0), g.math("MULTIPLY", g.attribute("stubble"), g.noise(900.0, 1.0))), 0.0007)
    return g.finish(base, g.ramp(dirt, 0.0, 0.6, 0.48, 0.8))


def hair(name, colour):
    g = Graph(name, 0.7, 0.0)
    strands = g.noise(260.0, 3.0, stretch=(1.0, 1.0, 0.18))
    g.bump(strands, 0.002, 1.0)
    return g.finish(g.mix(g.ramp(strands, 0.35, 0.65), tuple(c * 0.4 for c in colour), colour))


def eye(name, centre):
    """Eyeball with an iris; `centre` is the left eye's (x, z), mirrored for the right."""
    g = Graph(name, 0.18, 0.0)
    dx = g.math("SUBTRACT", g.math("ABSOLUTE", g.axis("X"), 0.0), centre[0])
    dz = g.math("SUBTRACT", g.axis("Z"), centre[1])
    dist = g.math("SQRT", g.math("ADD", g.math("MULTIPLY", dx, dx), g.math("MULTIPLY", dz, dz)), 0.0)
    base = g.mix(g.ramp(dist, 0.0055, 0.0066), (0.10, 0.075, 0.045), (0.42, 0.36, 0.32))
    return g.finish(g.mix(g.ramp(dist, 0.0024, 0.0031), (0.004, 0.004, 0.004), base))


def glow(name, colour, strength=1.0):
    """Shines in the game: baked into a mask that soldier_skinned.gdshader lights with the unit's colour."""
    g = Graph(name, 0.35, 0.0)
    g.mat["glow"] = strength
    return g.finish(g.mix(g.noise(40.0), tuple(c * 0.7 for c in colour), colour))
