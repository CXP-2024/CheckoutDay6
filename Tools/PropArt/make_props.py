"""
Models the props that are made here rather than scanned, and bakes their surfaces.

    blender -b --factory-startup -P Tools/PropArt/make_props.py -- [set ...]

Each set becomes one FBX with several named meshes and, unless it is cloth, one baked atlas
(base colour, normal, and a mask holding metallic / occlusion / smoothness the way URP reads it).
Everything is written in Unity's axes: metres, Y up, the front of a thing towards +Z.
Cloth keeps UVs in metres and takes a tiling Poly Haven weave in the game.
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "Art", "Props"))
TAU = math.tau


def U(x, y, z):
    """Unity (x, y, z) as a Blender vector. The exporter turns it back."""
    return Vector((-x, -z, y))


# ------------------------------------------------------------------ materials

class Mat:
    """A procedural surface: what it is made of, how dirty its corners are, what shows where it is worn."""

    def __init__(self, name, base, vary=None, rough=0.4, metal=0.0, grime=(0.05, 0.04, 0.03), grimy=0.6, reach=0.05,
                 wear=None, wear_amt=0.0, wear_rough=0.45, wear_metal=0.8, wear_r=0.004, scale=9.0, bump=0.0, bump_scale=60.0,
                 rough_vary=0.14, speck=0.0, stretch=(1, 1, 1)):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        self.m = m
        nt = m.node_tree
        nt.nodes.clear()
        N, L = nt.nodes.new, nt.links.new
        coord = N("ShaderNodeTexCoord")
        mp = N("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = stretch
        L(coord.outputs["Object"], mp.inputs["Vector"])

        def tex(sc, detail=6.0, r=0.6):
            t = N("ShaderNodeTexNoise")
            t.inputs["Scale"].default_value = sc
            t.inputs["Detail"].default_value = detail
            t.inputs["Roughness"].default_value = r
            L(mp.outputs["Vector"], t.inputs["Vector"])
            return t.outputs[0]

        def math_(op, a, b=None, clamp=False):
            t = N("ShaderNodeMath")
            t.operation = op
            t.use_clamp = clamp
            for i, v in enumerate((a, b)):
                if v is None:
                    continue
                if isinstance(v, (int, float)):
                    t.inputs[i].default_value = v
                else:
                    L(v, t.inputs[i])
            return t.outputs[0]

        def ramp(v, lo, hi):
            t = N("ShaderNodeMapRange")
            t.clamp = True
            t.interpolation_type = "SMOOTHSTEP"
            L(v, t.inputs[0])
            t.inputs[1].default_value, t.inputs[2].default_value = lo, hi
            return t.outputs[0]

        def mix(f, a, b):
            t = N("ShaderNodeMix")
            t.data_type = "RGBA"
            if isinstance(f, (int, float)):
                t.inputs[0].default_value = f
            else:
                L(f, t.inputs[0])
            for i, v in ((6, a), (7, b)):
                if isinstance(v, tuple):
                    t.inputs[i].default_value = (*v, 1)
                else:
                    L(v, t.inputs[i])
            return t.outputs[2]

        vary = vary or tuple(c * 0.78 for c in base)
        big, fine = tex(scale), tex(scale * 7, 8)
        col = mix(ramp(big, 0.35, 0.7), base, vary)
        ao = N("ShaderNodeAmbientOcclusion")
        ao.samples = 16
        ao.inputs["Distance"].default_value = reach
        shut = math_("SUBTRACT", 1.0, ao.outputs["AO"])
        # Dirt sits in the corners, and thinly, in patches, everywhere else.
        dirt = math_("MULTIPLY", ramp(math_("ADD", shut, math_("MULTIPLY", math_("SUBTRACT", fine, 0.5), 0.6)), 0.12, 0.75), grimy, True)
        film = math_("MULTIPLY", ramp(tex(scale * 0.55, 8, 0.7), 0.52, 0.8), grimy * 0.35)
        dirt = math_("MAXIMUM", dirt, film)
        rough_s = math_("ADD", rough, math_("MULTIPLY", math_("SUBTRACT", fine, 0.5), rough_vary * 2), True)
        rough_s = math_("ADD", rough_s, math_("MULTIPLY", dirt, 0.35), True)
        metal_s = math_("MULTIPLY", math_("SUBTRACT", 1.0, math_("MULTIPLY", dirt, 0.7)), metal)

        bev = N("ShaderNodeBevel")
        bev.samples = 8
        bev.inputs["Radius"].default_value = wear_r
        if wear is not None:
            geo = N("ShaderNodeNewGeometry")
            dot = N("ShaderNodeVectorMath")
            dot.operation = "DOT_PRODUCT"
            L(bev.outputs[0], dot.inputs[0])
            L(geo.outputs["Normal"], dot.inputs[1])
            edge = ramp(math_("SUBTRACT", 1.0, dot.outputs["Value"]), 0.0, 0.16)
            chips = ramp(math_("ADD", math_("MULTIPLY", edge, 0.42), tex(scale * 4.5, 8, 0.72)), 0.86 - 0.28 * wear_amt, 0.93 - 0.28 * wear_amt)
            chips = math_("MULTIPLY", chips, ramp(ao.outputs["AO"], 0.35, 0.7))
            if speck > 0:
                chips = math_("MAXIMUM", chips, ramp(tex(scale * 2.3, 10, 0.75), 0.74 - speck * 0.1, 0.77 - speck * 0.1))
            col = mix(chips, mix(dirt, col, grime), mix(ramp(fine, 0.4, 0.65), wear, tuple(c * 0.45 for c in wear)))
            rough_s = mix(chips, rough_s, (wear_rough,) * 3)
            metal_s = mix(chips, metal_s, (wear_metal,) * 3)
            height = math_("SUBTRACT", math_("MULTIPLY", tex(bump_scale, 4), bump), math_("MULTIPLY", chips, 0.6))
        else:
            col = mix(dirt, col, grime)
            height = math_("MULTIPLY", tex(bump_scale, 4), bump)
        bp = N("ShaderNodeBump")
        bp.inputs["Strength"].default_value = 0.35
        bp.inputs["Distance"].default_value = 0.0012
        L(height, bp.inputs["Height"])
        L(bev.outputs[0], bp.inputs["Normal"])

        big_ao = N("ShaderNodeAmbientOcclusion")
        big_ao.samples = 32
        big_ao.inputs["Distance"].default_value = max(reach * 3, 0.12)
        orm = N("ShaderNodeCombineColor")
        L(big_ao.outputs["AO"], orm.inputs[0])
        L(rough_s, orm.inputs[1])
        L(metal_s, orm.inputs[2])
        self.em, self.bsdf, self.out = N("ShaderNodeEmission"), N("ShaderNodeBsdfPrincipled"), N("ShaderNodeOutputMaterial")
        L(bp.outputs[0], self.bsdf.inputs["Normal"])
        self.col, self.orm = col, orm.outputs[0]
        self.img = N("ShaderNodeTexImage")
        nt.nodes.active = self.img
        ALL[name] = self

    def aim(self, what, image):
        nt = self.m.node_tree
        self.img.image = image
        nt.nodes.active = self.img
        if what == "normal":
            nt.links.new(self.bsdf.outputs[0], self.out.inputs[0])
        else:
            nt.links.new(self.col if what == "base" else self.orm, self.em.inputs[0])
            nt.links.new(self.em.outputs[0], self.out.inputs[0])


ALL = {}


def plain(name):
    """A slot the game fills with its own material: glass, glow, cloth."""
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    return m


def surfaces():
    steel, rust = (0.34, 0.34, 0.35), (0.16, 0.07, 0.03)
    Mat("enamel", (0.66, 0.66, 0.58), (0.58, 0.56, 0.45), rough=0.24, grime=(0.17, 0.12, 0.06), grimy=0.75, wear=rust, wear_amt=0.75, wear_rough=0.8, wear_metal=0.15, scale=5, speck=0.25, bump=0.15, bump_scale=30)
    Mat("liner", (0.68, 0.70, 0.66), (0.60, 0.60, 0.52), rough=0.32, grime=(0.22, 0.17, 0.09), grimy=0.55, reach=0.08, scale=4)
    Mat("porcelain", (0.72, 0.70, 0.63), (0.67, 0.64, 0.55), rough=0.13, grime=(0.28, 0.2, 0.11), grimy=0.3, reach=0.02, scale=14, rough_vary=0.05)
    Mat("mug", (0.68, 0.67, 0.60), (0.62, 0.60, 0.50), rough=0.18, grime=(0.2, 0.13, 0.06), grimy=0.5, reach=0.02, wear=(0.03, 0.03, 0.035), wear_amt=0.75, wear_rough=0.5, wear_metal=0.4, wear_r=0.002, scale=24, speck=0.2)
    Mat("blue_rim", (0.02, 0.035, 0.10), rough=0.22, grimy=0.2, wear=(0.05, 0.04, 0.04), wear_amt=0.9, wear_r=0.002, scale=30)
    Mat("chrome", (0.62, 0.62, 0.62), (0.5, 0.5, 0.5), rough=0.2, metal=1.0, grime=(0.1, 0.07, 0.04), grimy=0.6, reach=0.02, scale=20, wear=rust, wear_amt=0.35, wear_rough=0.75, wear_metal=0.3)
    Mat("steel", steel, (0.26, 0.26, 0.27), rough=0.36, metal=0.95, grime=(0.06, 0.05, 0.04), grimy=0.7, reach=0.03, scale=12, bump=0.1, stretch=(1, 1, 3))
    Mat("iron", (0.075, 0.08, 0.08), (0.05, 0.05, 0.052), rough=0.5, metal=0.75, grime=(0.09, 0.045, 0.02), grimy=0.7, wear=(0.3, 0.3, 0.3), wear_amt=0.8, wear_rough=0.35, wear_metal=1.0, scale=10, bump=0.5, speck=0.1)
    Mat("brass", (0.50, 0.34, 0.13), (0.36, 0.23, 0.08), rough=0.28, metal=1.0, grime=(0.05, 0.035, 0.015), grimy=0.85, reach=0.015, scale=22, wear=(0.72, 0.53, 0.24), wear_amt=0.8, wear_rough=0.2, wear_metal=1.0, wear_r=0.0025)
    Mat("plate_brass", (0.62, 0.44, 0.18), (0.47, 0.31, 0.12), rough=0.30, metal=0.85, grime=(0.055, 0.05, 0.026), grimy=1.0, reach=0.008, scale=26, wear=(0.82, 0.64, 0.33), wear_amt=0.85, wear_rough=0.2, wear_metal=1.0, wear_r=0.0012)
    Mat("plate_field", (0.016, 0.015, 0.014), (0.034, 0.030, 0.024), rough=0.52, grime=(0.11, 0.085, 0.054), grimy=1.0, reach=0.012, scale=24, rough_vary=0.2, wear=(0.36, 0.25, 0.11), wear_amt=0.6, wear_rough=0.5, wear_metal=0.8, speck=0.75, bump=0.35, bump_scale=90)
    Mat("rubber", (0.02, 0.02, 0.022), (0.035, 0.033, 0.03), rough=0.75, grimy=0.35, scale=20, bump=0.3)
    Mat("bakelite", (0.022, 0.014, 0.011), (0.035, 0.02, 0.014), rough=0.25, grime=(0.12, 0.1, 0.08), grimy=0.35, reach=0.02, wear=(0.1, 0.065, 0.045), wear_amt=0.6, wear_rough=0.6, wear_metal=0.0, scale=16)
    Mat("red_bakelite", (0.30, 0.02, 0.014), (0.2, 0.014, 0.01), rough=0.28, grimy=0.5, reach=0.02, wear=(0.09, 0.03, 0.025), wear_amt=0.8, wear_rough=0.6, wear_metal=0.0, scale=16)
    Mat("green_paint", (0.085, 0.115, 0.085), (0.062, 0.086, 0.064), rough=0.42, grime=(0.04, 0.03, 0.02), grimy=0.7, wear=(0.26, 0.2, 0.16), wear_amt=0.9, wear_rough=0.6, wear_metal=0.5, scale=8, speck=0.3, bump=0.3)
    Mat("paper", (0.62, 0.56, 0.42), (0.52, 0.45, 0.31), rough=0.85, grime=(0.2, 0.13, 0.06), grimy=0.5, reach=0.01, scale=26, bump=0.2)
    Mat("red_print", (0.36, 0.045, 0.03), (0.28, 0.04, 0.025), rough=0.8, grimy=0.4, reach=0.01, scale=26)
    Mat("blue_print", (0.05, 0.10, 0.19), (0.04, 0.08, 0.15), rough=0.8, grimy=0.4, reach=0.01, scale=26)
    Mat("vinyl", (0.095, 0.115, 0.092), (0.066, 0.082, 0.065), rough=0.42, grime=(0.04, 0.03, 0.02), grimy=0.75, reach=0.04, wear=(0.36, 0.31, 0.22), wear_amt=0.65, wear_rough=0.85, wear_metal=0.0, wear_r=0.008, scale=7, bump=0.9, bump_scale=120)
    Mat("leather", (0.115, 0.05, 0.024), (0.07, 0.03, 0.015), rough=0.5, grimy=0.6, reach=0.02, wear=(0.28, 0.16, 0.085), wear_amt=0.85, wear_rough=0.75, wear_metal=0.0, wear_r=0.003, scale=16, bump=0.8, bump_scale=160)
    Mat("door_oak", (0.115, 0.052, 0.026), (0.070, 0.031, 0.016), rough=0.40, grime=(0.03, 0.02, 0.012), grimy=0.7, reach=0.02, wear=(0.27, 0.15, 0.08), wear_amt=0.75, wear_rough=0.7, wear_metal=0.0, wear_r=0.003, scale=9, stretch=(7, 7, 0.8), bump=0.6, bump_scale=40)
    Mat("desk_wood", (0.135, 0.062, 0.030), (0.085, 0.038, 0.019), rough=0.36, grime=(0.035, 0.022, 0.013), grimy=0.75, reach=0.025, wear=(0.30, 0.17, 0.09), wear_amt=0.6, wear_rough=0.65, wear_metal=0.0, wear_r=0.003, scale=8, stretch=(6, 6, 0.9), bump=0.5, bump_scale=40)
    Mat("grey_plastic", (0.30, 0.295, 0.265), (0.25, 0.24, 0.21), rough=0.5, grime=(0.08, 0.06, 0.04), grimy=0.6, reach=0.012, wear=(0.42, 0.41, 0.37), wear_amt=0.5, wear_rough=0.7, wear_metal=0.0, scale=18, bump=0.7, bump_scale=220)
    Mat("baize", (0.030, 0.075, 0.045), (0.022, 0.058, 0.034), rough=0.95, grimy=0.4, scale=20, bump=0.8, bump_scale=260)
    Mat("ribbon", (0.30, 0.02, 0.02), rough=0.6, grimy=0.3, scale=30)
    Mat("speaker_cloth", (0.20, 0.155, 0.095), (0.15, 0.115, 0.07), rough=0.9, grime=(0.05, 0.035, 0.02), grimy=0.7, reach=0.02, scale=10, bump=1.0, bump_scale=320)
    # Out of doors: painted cement render, the grey stone of steps and copings, and what thirty winters do to both.
    Mat("render", (0.43, 0.42, 0.385), (0.33, 0.325, 0.29), rough=0.86, grime=(0.075, 0.068, 0.052), grimy=1.0, reach=0.22, scale=2.4, bump=0.55, bump_scale=70, rough_vary=0.08,
        wear=(0.21, 0.20, 0.185), wear_amt=0.55, wear_rough=0.95, wear_metal=0.0, wear_r=0.012, speck=0.2)
    Mat("granite", (0.275, 0.272, 0.262), (0.20, 0.198, 0.19), rough=0.66, grime=(0.06, 0.058, 0.044), grimy=0.95, reach=0.14, scale=6, bump=0.45, bump_scale=160, rough_vary=0.12,
        wear=(0.40, 0.395, 0.38), wear_amt=0.55, wear_rough=0.5, wear_metal=0.0, wear_r=0.014, speck=0.55)
    Mat("zinc", (0.20, 0.215, 0.215), (0.15, 0.16, 0.16), rough=0.5, metal=0.55, grime=(0.12, 0.07, 0.035), grimy=0.9, reach=0.05, scale=7, wear=(0.2, 0.1, 0.05), wear_amt=0.65, wear_rough=0.85, wear_metal=0.1, speck=0.4, bump=0.3)
    Mat("soil", (0.050, 0.038, 0.026), (0.028, 0.022, 0.016), rough=0.96, grimy=0.3, scale=5, bump=1.0, bump_scale=38, rough_vary=0.04)
    Mat("sign_white", (0.56, 0.54, 0.47), (0.46, 0.44, 0.36), rough=0.5, grime=(0.13, 0.10, 0.06), grimy=0.95, reach=0.05, scale=5, wear=(0.17, 0.11, 0.065), wear_amt=0.7, wear_rough=0.85, wear_metal=0.0, wear_r=0.004, speck=0.3, stretch=(1, 1, 5), bump=0.3)
    Mat("sign_edge", (0.07, 0.035, 0.02), (0.045, 0.024, 0.014), rough=0.5, grimy=0.7, reach=0.02, wear=(0.22, 0.14, 0.08), wear_amt=0.7, wear_rough=0.8, wear_metal=0.0, wear_r=0.003, scale=12, stretch=(6, 6, 1))
    Mat("sign_ink", (0.014, 0.013, 0.012), (0.03, 0.028, 0.025), rough=0.42, grimy=0.4, reach=0.01, wear=(0.42, 0.40, 0.34), wear_amt=0.45, wear_rough=0.7, wear_metal=0.0, wear_r=0.002, scale=20)
    Mat("wood", (0.17, 0.085, 0.04), (0.10, 0.05, 0.024), rough=0.45, grimy=0.6, reach=0.01, wear=(0.3, 0.18, 0.1), wear_amt=0.7, wear_rough=0.7, wear_metal=0.0, wear_r=0.002, scale=14, stretch=(6, 6, 1), bump=0.5)


# ------------------------------------------------------------------ shapes

def finish(name, bm, mat, smooth=40.0):
    me = bpy.data.meshes.new(name)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    me.materials.append(ALL[mat].m if mat in ALL else plain(mat))
    for p in me.polygons:
        p.use_smooth = True
    only(ob)
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(smooth))
    return ob


def only(*obs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]


def box(size, at, mat, bevel=0.003, seg=2, rot=None, name="part"):
    """Size and centre in Unity axes. rot: (axis, degrees) about its own centre."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = U(-v.co.x * size[0], v.co.z * size[1], v.co.y * size[2])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bevel = min(bevel, min(size) * 0.45)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=seg, profile=0.5, affect="EDGES", clamp_overlap=True)
    if rot:
        ax = {"x": U(1, 0, 0), "y": U(0, 1, 0), "z": U(0, 0, 1)}[rot[0]]
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(rot[1]), 3, ax))
    bmesh.ops.translate(bm, verts=bm.verts, vec=U(*at))
    return finish(name, bm, mat, 50)


def lathe(profile, mat, at=(0, 0, 0), seg=40, axis="y", name="part", squash=(1, 1), smooth=38.0, wave=None):
    """Turns (radius, height) pairs round an axis. A radius of 0 closes the end."""
    bm = bmesh.new()
    rings = []
    for r, h in profile:
        ring = []
        for i in range(seg if r > 1e-6 else 1):
            a = TAU * i / seg
            k = r * (1 + (wave(a, h) if wave else 0))
            x, z = math.cos(a) * k * squash[0], math.sin(a) * k * squash[1]
            p = {"y": (x, h, z), "z": (x, z, h), "x": (h, x, z)}[axis]
            ring.append(bm.verts.new(U(p[0] + at[0], p[1] + at[1], p[2] + at[2])))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            if len(a) == 1 and len(b) == 1:
                continue
            if len(a) == 1:
                bm.faces.new((a[0], b[i], b[j]))
            elif len(b) == 1:
                bm.faces.new((a[i], a[j], b[0]))
            else:
                bm.faces.new((a[i], a[j], b[j], b[i]))
    return finish(name, bm, mat, smooth)


def tube(points, radius, mat, seg=10, closed=False, name="part", caps=True, flat=1.0):
    """A round bar along a path given in Unity coordinates."""
    pts = [U(*p) for p in points]
    bm = bmesh.new()
    rings = []
    n = len(pts)
    up = None
    for i, p in enumerate(pts):
        a = pts[(i - 1) % n] if closed or i > 0 else p
        b = pts[(i + 1) % n] if closed or i < n - 1 else p
        d = (b - a).normalized()
        if up is None:
            up = d.orthogonal().normalized()
        up = (up - d * up.dot(d)).normalized()
        side = d.cross(up)
        r = radius[i] if isinstance(radius, (list, tuple)) else radius
        rings.append([bm.verts.new(p + (up * math.cos(TAU * k / seg) * flat + side * math.sin(TAU * k / seg)) * r) for k in range(seg)])
    for i in range(n if closed else n - 1):
        a, b = rings[i], rings[(i + 1) % n]
        for k in range(seg):
            j = (k + 1) % seg
            bm.faces.new((a[k], a[j], b[j], b[k]))
    if caps and not closed:
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1])
    return finish(name, bm, mat, 45)


def curve(ctrl, n=24):
    """Catmull-Rom through the control points."""
    c = [Vector(p) for p in ctrl]
    c = [c[0] * 2 - c[1]] + c + [c[-1] * 2 - c[-2]]
    out = []
    for i in range(1, len(c) - 2):
        for k in range(n):
            t = k / n
            p0, p1, p2, p3 = c[i - 1:i + 3]
            out.append(tuple(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3)))
    out.append(tuple(c[-2]))
    return out


def rr(hx, hz, r, n=6):
    """A rounded rectangle, anticlockwise from +X."""
    r = min(r, hx, hz)
    pts = []
    for cx, cz, a0 in ((hx - r, hz - r, 0), (-hx + r, hz - r, 90), (-hx + r, -hz + r, 180), (hx - r, -hz + r, 270)):
        for k in range(n + 1):
            a = math.radians(a0 + 90 * k / n)
            pts.append((cx + math.cos(a) * r, cz + math.sin(a) * r))
    return pts


def loft(loops, mat, axis="y", at=(0, 0, 0), name="part", caps=(True, True), smooth=40.0, n=6, jitter=None):
    """Rounded rectangles (half width, half depth, corner radius, height) joined in order."""
    bm = bmesh.new()
    rings = []
    for hx, hz, r, h in loops:
        ring = []
        for x, z in rr(hx, hz, r, n):
            p = {"y": (x, h, z), "z": (x, z, h)}[axis]
            p = (p[0] + at[0], p[1] + at[1], p[2] + at[2])
            ring.append(bm.verts.new(U(*p)))
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for i in range(len(a)):
            j = (i + 1) % len(a)
            bm.faces.new((a[i], a[j], b[j], b[i]))
    if caps[0]:
        bm.faces.new(rings[0])
    if caps[1]:
        bm.faces.new(rings[-1])
    return finish(name, bm, mat, smooth)


def outline(points, thick, mat, at=(0, 0, 0), bevel=0.0006, name="part"):
    """A flat shape in XZ given a thickness in Y."""
    bm = bmesh.new()
    vs = [bm.verts.new(U(x + at[0], at[1], z + at[2])) for x, z in points]
    f = bm.faces.new(vs)
    top = bmesh.ops.extrude_face_region(bm, geom=[f])
    bmesh.ops.translate(bm, verts=[v for v in top["geom"] if isinstance(v, bmesh.types.BMVert)], vec=U(0, thick, 0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
    return finish(name, bm, mat, 40)


def cut(ob, cutter, bevel=0.0):
    """Take one solid out of another and soften the new edges."""
    only(ob)
    m = ob.modifiers.new("cut", "BOOLEAN")
    m.object, m.operation, m.solver = cutter, "DIFFERENCE", "EXACT"
    bpy.ops.object.modifier_apply(modifier="cut")
    bpy.data.objects.remove(cutter)
    if bevel:
        m = ob.modifiers.new("b", "BEVEL")
        m.width, m.segments, m.limit_method, m.angle_limit = bevel, 2, "ANGLE", math.radians(50)
        bpy.ops.object.modifier_apply(modifier="b")
    for p in ob.data.polygons:
        p.use_smooth = True
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(40))
    return ob


def join(name, parts, density=1.0):
    parts = [p for p in parts if p is not None]
    only(*parts)
    if len(parts) > 1:
        bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = ob.data.name = name
    ob["density"] = density
    return ob


def screw(at, axis="z", r=0.006, mat="steel"):
    h = 0.0025
    parts = lathe([(r, 0), (r, h * 0.6), (r * 0.7, h), (0, h * 1.1)], mat, at, 14, axis)
    return parts


# ------------------------------------------------------------------ the sets

def cold_cabinet():
    """A ward refrigerator of the sixties: enamelled steel, a glazed door, a compressor under it."""
    body = box((0.72, 1.80, 0.50), (0, 0.96, 0), "enamel", 0.028, 4)
    body = cut(body, box((0.60, 1.17, 0.50), (0, 1.02, 0.07), "liner", 0.02, 3), 0.004)
    # The cavity is lined with another enamel: give those faces their own slot.
    body.data.materials.append(ALL["liner"].m)
    for p in body.data.polygons:
        c = p.center
        ux, uy, uz = -c.x, c.z, -c.y
        if abs(ux) < 0.3015 and 0.434 < uy < 1.606 and uz < 0.243:
            p.material_index = 1
    parts = [body]
    for x in (-0.29, 0.29):
        for z in (-0.18, 0.18):
            parts.append(lathe([(0, 0), (0.02, 0), (0.022, 0.006), (0.014, 0.02), (0.014, 0.065)], "rubber", (x, 0, z), 18))
    # Compressor grille.
    parts.append(box((0.56, 0.235, 0.008), (0, 0.245, 0.250), "iron", 0.003))
    for i in range(9):
        parts.append(box((0.53, 0.019, 0.004), (0, 0.150 + i * 0.0238, 0.259), "enamel", 0.0015, rot=("x", -32)))
    for s in (-1, 1):
        parts.append(box((0.016, 0.235, 0.014), (s * 0.275, 0.245, 0.256), "enamel", 0.004))
        parts.append(box((0.56, 0.014, 0.014), (0, 0.245 + s * 0.112, 0.256), "enamel", 0.004))
    # The plate the name goes on, held by four screws, and the dial beside it.
    parts.append(box((0.44, 0.112, 0.005), (0.06, 1.735, 0.2525), "liner", 0.002))
    for x in (-0.145, 0.265):
        for y in (1.692, 1.778):
            parts.append(screw((x, y, 0.2545)))
    parts.append(lathe([(0.052, 0.0), (0.052, 0.010), (0.047, 0.015), (0.043, 0.013), (0.043, 0.006), (0, 0.006)], "chrome", (-0.262, 1.735, 0.249), 36, "z"))
    parts.append(lathe([(0.042, 0.0), (0, 0.0005)], "paper", (-0.262, 1.735, 0.2565), 36, "z"))
    for i in range(9):
        a = math.radians(225 - i * 33.75)
        parts.append(box((0.0016, 0.006, 0.0006), (-0.262 + math.cos(a) * 0.034, 1.735 + math.sin(a) * 0.034, 0.2576), "blue_print", 0, rot=("z", math.degrees(a) - 90)))
    parts.append(box((0.0022, 0.034, 0.0008), (-0.270, 1.747, 0.2582), "red_print", 0, rot=("z", 34)))
    # Door catch and hinges.
    parts.append(box((0.018, 0.06, 0.02), (-0.342, 1.03, 0.255), "chrome", 0.004))
    for y in (0.52, 1.52):
        parts.append(lathe([(0, 0), (0.0085, 0), (0.0085, 0.05), (0, 0.05)], "chrome", (0.346, y - 0.025, 0.262), 16))
        parts.append(box((0.03, 0.044, 0.006), (0.334, y, 0.252), "chrome", 0.002))
    # Evaporator under the roof, and the housing of the tube.
    parts.append(box((0.46, 0.07, 0.17), (0, 1.555, -0.085), "steel", 0.008, 3))
    for i in range(18):
        parts.append(box((0.003, 0.055, 0.006), (-0.2 + i * 0.0235, 1.555, 0.003), "steel", 0.001, 1))
    parts.append(box((0.52, 0.022, 0.05), (0, 1.594, 0.16), "liner", 0.006))
    # Shelves of plated wire.
    for y in (0.735, 1.055):
        loop = [(-0.292, y, -0.165), (0.292, y, -0.165), (0.292, y, 0.205), (-0.292, y, 0.205)]
        ring = []
        for (a, b) in zip(loop, loop[1:] + loop[:1]):
            for k in range(8):
                t = 0.06 + 0.88 * k / 7
                ring.append(tuple(a[i] + (b[i] - a[i]) * t for i in range(3)))
        parts.append(tube(ring, 0.0035, "chrome", 8, True))
        for i in range(21):
            x = -0.27 + i * 0.027
            parts.append(tube([(x, y + 0.003, -0.165), (x, y + 0.003, 0.2), (x, y - 0.004, 0.206)], 0.0017, "chrome", 5))
        parts.append(tube([(-0.292, y, 0.02), (0.292, y, 0.02)], 0.003, "chrome", 6))
        for x in (-0.2955, 0.2955):
            for z in (-0.12, 0.16):
                parts.append(box((0.012, 0.012, 0.02), (x, y - 0.008, z), "chrome", 0.003))
    join("Cabinet", parts)

    tubes = [lathe([(0, -0.23), (0.0125, -0.23), (0.0125, 0.23), (0, 0.23)], "glow", (0, 1.576, 0.16), 16, "x")]
    join("Tube", tubes)

    # The door. Its origin is the hinge: centre of the leaf is at -0.341, 1.02.
    cx, cy = -0.341, 1.02
    leaf = box((0.676, 1.236, 0.042), (cx, cy, 0.024), "enamel", 0.014, 4)
    leaf = cut(leaf, loft([(0.262, 0.540, 0.035, -0.1), (0.262, 0.540, 0.035, 0.1)], "enamel", "z", (cx, cy, 0.02)), 0.004)
    d = [leaf]
    gasket = [(x + cx, y + cy, 0.0) for x, y in rr(0.302, 0.582, 0.03)]
    d.append(tube(gasket, 0.008, "rubber", 8, True, flat=0.8))
    bead = [(x + cx, y + cy, 0.034) for x, y in rr(0.2615, 0.5395, 0.036)]
    d.append(tube(bead, 0.0055, "chrome", 8, True))
    hx = cx - 0.302
    d.append(box((0.034, 0.17, 0.008), (hx, 1.03, 0.047), "chrome", 0.0035, 3))
    lever = curve([(hx, 1.085, 0.050), (hx, 1.085, 0.078), (hx, 1.055, 0.088), (hx, 0.985, 0.088), (hx, 0.955, 0.082)], 8)
    d.append(tube(lever, [0.0085 + 0.002 * math.sin(math.pi * i / (len(lever) - 1)) for i in range(len(lever))], "chrome", 12))
    for y in (0.957, 1.103):
        d.append(screw((hx, y, 0.051), "z", 0.0045))
    join("Door", d)
    join("DoorGlass", [box((0.532, 1.088, 0.004), (cx, cy, 0.026), "glass", 0.0)])


def medicine():
    """What stands in it: the ampoule, empty vials, cartons, a brown bottle, an enamel dish."""
    r = 0.0125
    prof = [(0, 0), (r * 0.9, 0), (r, 0.0015), (r, 0.058), (r * 0.85, 0.064), (r * 0.36, 0.070), (r * 0.33, 0.073), (r * 0.46, 0.078), (r * 0.42, 0.094), (r * 0.2, 0.1015), (0, 0.103)]
    join("AmpouleGlass", [lathe(prof, "glass", seg=24)])
    liquid = [(0, 0.0015), (r * 0.82, 0.002), (r * 0.86, 0.05), (0, 0.0505)]
    join("AmpouleLiquid", [lathe(liquid, "liquid", seg=24)])
    lab = [lathe([(r + 0.0002, 0.014), (r + 0.0004, 0.0142), (r + 0.0004, 0.046), (r + 0.0002, 0.0462)], "paper", seg=24),
           lathe([(r + 0.0004, 0.037), (r + 0.0006, 0.0371), (r + 0.0006, 0.0428), (r + 0.0004, 0.0429)], "red_print", seg=24)]
    for i in range(3):
        lab.append(lathe([(r + 0.0004, 0.019 + i * 0.005), (r + 0.0005, 0.0191 + i * 0.005), (r + 0.0005, 0.0202 + i * 0.005), (r + 0.0004, 0.0203 + i * 0.005)], "blue_print", seg=24))
    lab.append(lathe([(r * 0.36, 0.0712), (r * 0.40, 0.0715), (r * 0.40, 0.0735), (r * 0.36, 0.0738)], "blue_print", seg=16))
    join("AmpouleLabel", lab, 5.0)

    v = 0.0115
    join("VialGlass", [lathe([(0, 0), (v * 0.9, 0), (v, 0.001), (v, 0.034), (v * 0.9, 0.0385), (v * 0.58, 0.042), (v * 0.58, 0.046)], "glass", seg=20)])
    join("VialLiquid", [lathe([(0, 0.001), (v * 0.86, 0.0015), (v * 0.88, 0.028), (0, 0.0285)], "liquid", seg=20)])
    join("VialCap", [lathe([(v * 0.6, 0.0435), (v * 0.78, 0.0436), (v * 0.8, 0.0440), (v * 0.8, 0.0515), (v * 0.74, 0.0525), (v * 0.4, 0.0525)], "steel", seg=20),
                     lathe([(v * 0.42, 0.0522), (v * 0.38, 0.0532), (0, 0.0533)], "rubber", seg=16)], 5.0)

    def carton(name, w, h, d, ink):
        join(name, [box((w, h, d), (0, h / 2, 0), "paper", 0.0012, 1),
                    box((w * 1.002, h * 0.28, d * 1.004), (0, h * 0.74, 0), ink, 0.0008, 1),
                    box((w * 0.62, 0.0022, d * 1.006), (-w * 0.1, h * 0.40, 0), ink, 0, 1),
                    box((w * 0.46, 0.0022, d * 1.006), (-w * 0.18, h * 0.30, 0), ink, 0, 1),
                    box((w * 0.54, 0.0022, d * 1.006), (-w * 0.14, h * 0.20, 0), ink, 0, 1)], 2.2)
    carton("CartonRed", 0.105, 0.072, 0.045, "red_print")
    carton("CartonBlue", 0.078, 0.115, 0.048, "blue_print")

    b = 0.036
    join("BottleGlass", [lathe([(0, 0), (b * 0.93, 0), (b, 0.004), (b, 0.098), (b * 0.86, 0.116), (b * 0.42, 0.130), (b * 0.40, 0.146), (b * 0.52, 0.148), (b * 0.52, 0.153), (b * 0.36, 0.154)], "glass", seg=32)])
    join("BottleTrim", [lathe([(b + 0.0002, 0.026), (b + 0.0006, 0.0263), (b + 0.0006, 0.082), (b + 0.0002, 0.0823)], "paper", seg=32),
                        lathe([(b + 0.0006, 0.066), (b + 0.0009, 0.0661), (b + 0.0009, 0.076), (b + 0.0006, 0.0761)], "blue_print", seg=32),
                        lathe([(b * 0.33, 0.150), (b * 0.36, 0.158), (b * 0.5, 0.160), (b * 0.5, 0.170), (b * 0.44, 0.174), (0, 0.174)], "bakelite", seg=24)], 2.2)
    join("Dish", [loft([(0.070, 0.036, 0.016, 0.0015), (0.082, 0.047, 0.020, 0.002), (0.090, 0.055, 0.024, 0.016), (0.094, 0.059, 0.027, 0.018), (0.094, 0.059, 0.027, 0.0195), (0.089, 0.054, 0.023, 0.018), (0.080, 0.045, 0.019, 0.0045)], "mug"),
                  tube([(x, 0.0182, z) for x, z in rr(0.0935, 0.0585, 0.0268)], 0.0017, "blue_rim", 6, True)], 1.6)


def tableware():
    def plate(name, R, mat="porcelain"):
        join(name, [lathe([(0, 0.004), (R * 0.50, 0.004), (R * 0.54, 0.0), (R * 0.58, 0.0), (R * 0.60, 0.0045), (R * 0.72, 0.0105), (R * 0.97, 0.0185), (R, 0.0195), (R * 0.995, 0.0215), (R * 0.95, 0.0208),
                          (R * 0.73, 0.0142), (R * 0.64, 0.0085), (R * 0.58, 0.0072), (0, 0.0068)], mat, seg=56),
                    lathe([(R * 0.90, 0.0196), (R * 0.905, 0.0202), (R * 0.93, 0.0209), (R * 0.935, 0.0205)], "blue_print", seg=56)], 1.3)
    plate("Plate", 0.112)
    plate("DinnerPlate", 0.128)
    R = 0.068
    join("Saucer", [lathe([(0, 0.003), (R * 0.45, 0.003), (R * 0.49, 0), (R * 0.54, 0), (R * 0.57, 0.004), (R * 0.97, 0.0135), (R, 0.0148), (R * 0.98, 0.0162), (R * 0.60, 0.0078), (R * 0.46, 0.0065), (R * 0.42, 0.0052), (0, 0.0052)], "porcelain", seg=48)], 1.4)
    c = 0.041
    cup = [lathe([(0, 0.004), (c * 0.46, 0.004), (c * 0.50, 0.0), (c * 0.55, 0.0), (c * 0.56, 0.005), (c * 0.80, 0.017), (c * 0.94, 0.036), (c, 0.060), (c * 0.995, 0.0625), (c * 0.95, 0.0615),
                  (c * 0.89, 0.037), (c * 0.74, 0.019), (c * 0.48, 0.009), (0, 0.0075)], "porcelain", seg=48)]
    cup.append(tube(curve([(c * 0.93, 0.053, 0), (c * 1.35, 0.055, 0), (c * 1.55, 0.041, 0), (c * 1.32, 0.026, 0), (c * 0.86, 0.022, 0)], 7), 0.0031, "porcelain", 10, flat=1.4))
    join("Teacup", cup, 1.6)
    join("TeacupDrink", [lathe([(0, 0.0535), (c * 0.925, 0.0535), (c * 0.93, 0.0528)], "drink", seg=40)])
    # An enamelled mug: what staff are given.
    m = 0.041
    mug = [lathe([(0, 0.0025), (m * 0.86, 0.0025), (m * 0.90, 0), (m * 0.95, 0.0015), (m * 0.985, 0.006), (m, 0.012), (m, 0.079), (m * 0.965, 0.079), (m * 0.96, 0.010), (m * 0.90, 0.0045), (0, 0.004)], "mug", seg=44),
           lathe([(m * 0.965, 0.0785), (m * 0.955, 0.0805), (m * 0.985, 0.0825), (m * 1.02, 0.0815), (m * 1.022, 0.0795), (m * 1.0, 0.0780)], "blue_rim", seg=44)]
    mug.append(tube(curve([(0, 0.066, m * 0.98), (0, 0.068, m * 1.4), (0, 0.054, m * 1.66), (0, 0.030, m * 1.52), (0, 0.018, m * 0.98)], 7), 0.0040, "blue_rim", 8, flat=0.6))
    join("Mug", mug, 1.7)
    join("MugDrink", [lathe([(0, 0.066), (m * 0.955, 0.066), (m * 0.96, 0.0652)], "drink", seg=40)])
    # A tin tray with a rolled edge.
    tray = [loft([(0.200, 0.130, 0.022, 0.0012), (0.206, 0.136, 0.026, 0.0012), (0.222, 0.152, 0.032, 0.0185), (0.2285, 0.1585, 0.036, 0.0200), (0.2300, 0.1600, 0.037, 0.0225), (0.2280, 0.1580, 0.036, 0.0240),
                  (0.2230, 0.1530, 0.033, 0.0215), (0.2075, 0.1375, 0.027, 0.0045), (0.200, 0.130, 0.022, 0.0032)], "iron", n=8),
            tube([(x, 0.0034, z) for x, z in rr(0.186, 0.116, 0.018, 8)], 0.0011, "iron", 5, True)]
    join("Tray", tray)
    # A card folded over, propped on the tray.
    join("TrayCard", [box((0.078, 0.0012, 0.040), (0, 0.0006, 0), "paper", 0.0003, 1)], 2.0)
    # Knife and fork.
    blade = [(-0.0095, 0.005), (0.0085, 0.0), (0.0095, 0.02), (0.0100, 0.09), (0.0085, 0.113), (0.0040, 0.122), (-0.0030, 0.112), (-0.0085, 0.085)]
    grip = [(0.0095, 0.0055, 0.004, -0.092), (0.0115, 0.0068, 0.005, -0.084), (0.0098, 0.0060, 0.005, -0.045), (0.0082, 0.0052, 0.004, -0.004), (0.0070, 0.0046, 0.003, 0.003)]
    join("Knife", [outline(blade, 0.0016, "steel", (0, 0.0048, 0)), loft(grip, "wood", "z", (0, 0.0062, 0), n=4),
                   lathe([(0.0022, 0), (0.0022, 0.0012), (0, 0.0014)], "brass", (0, 0.0118, -0.030), 10), lathe([(0.0022, 0), (0.0022, 0.0012), (0, 0.0014)], "brass", (0, 0.0120, -0.066), 10)], 2.2)
    tines = []
    w, g = 0.0030, 0.0027
    xs = [-(1.5 * g + 2 * w) + i * (w + g) for i in range(4)]
    for x in xs:
        tines += [(x, 0.050 if x != xs[0] else 0.044), (x + 0.0006, 0.096), (x + w - 0.0006, 0.096), (x + w, 0.050 if x != xs[-1] else 0.044)]
    shape = [(-0.0030, -0.02)] + [(-0.0036, 0.012), (-0.0100, 0.030)] + tines + [(0.0100, 0.030), (0.0036, 0.012), (0.0030, -0.02)]
    join("Fork", [outline(shape, 0.0016, "steel", (0, 0.0048, 0)), loft([(a, b, c_, h - 0.016) for a, b, c_, h in grip], "wood", "z", (0, 0.0062, 0), n=4)], 2.2)
    join("WineGlass", [lathe([(0, 0.0012), (0.030, 0.0), (0.032, 0.0012), (0.030, 0.0026), (0.010, 0.0050), (0.0040, 0.012), (0.0035, 0.060), (0.0060, 0.068), (0.022, 0.080), (0.0325, 0.102), (0.0330, 0.125), (0.0290, 0.150),
                              (0.0278, 0.150), (0.0318, 0.125), (0.0312, 0.103), (0.021, 0.0825), (0, 0.0715)], "glass", seg=40)])
    join("Wine", [lathe([(0, 0.0722), (0.0205, 0.0830), (0.0306, 0.1030), (0.0311, 0.112), (0, 0.112)], "wine", seg=36)])
    join("Sauce", [lathe([(0.061, 0.0088), (0.058, 0.0100), (0.035, 0.0106), (0, 0.0102)], "sauce", seg=48, wave=lambda a, h: 0.09 * math.sin(a * 2 + 1) + 0.06 * math.sin(a * 5) + 0.03 * math.sin(a * 11 + 2))])


def shade(name, r0, r1, h, y, pleats=0, at=(0, 0, 0), bulb_at=None):
    """Open top and bottom. UV: u round it, v up it."""
    seg = max(48, pleats * 4)
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    rows = 10
    grid = []
    for j in range(rows + 1):
        t = j / rows
        ring = []
        for i in range(seg + 1):
            a = TAU * i / seg
            # Slightly waisted, the way cloth pulls in between two wires.
            r = r0 + (r1 - r0) * t - 0.035 * (r0 + r1) * 0.5 * math.sin(math.pi * t)
            if pleats:
                r *= 1 + 0.022 * math.cos(a * pleats)
            ring.append(bm.verts.new(U(at[0] + math.cos(a) * r, at[1] + y + h * t, at[2] + math.sin(a) * r)))
        grid.append(ring)
    for j in range(rows):
        for i in range(seg):
            f = bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
            for lp, (s, t) in zip(f.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))):
                lp[uv].uv = (s / seg, t / rows)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    me.materials.append(plain("shade"))
    for p in me.polygons:
        p.use_smooth = True
    ob["density"] = 1.0
    if bulb_at:
        b = bulb(*bulb_at)
        layer = b.data.uv_layers.get("UVMap") or b.data.uv_layers.new(name="UVMap")
        for d in layer.data:
            d.uv = (0.5, 0.40)
        only(ob, b)
        bpy.ops.object.join()
    return ob


def trim(r, y, at=(0, 0, 0), t=0.0022, mat="brass"):
    return tube([(at[0] + math.cos(TAU * i / 48) * r, at[1] + y, at[2] + math.sin(TAU * i / 48) * r) for i in range(48)], t, mat, 6, True)


def spider(r, y, at=(0, 0, 0)):
    """Three wires from the stem to the shade."""
    return [tube([(at[0], at[1] + y, at[2]), (at[0] + math.cos(a) * r, at[1] + y, at[2] + math.sin(a) * r)], 0.0012, "brass", 5) for a in (0.4, 0.4 + TAU / 3, 0.4 + TAU * 2 / 3)]


def bulb(at, k=1.0):
    return lathe([(0.012 * k, -0.030 * k), (0.013 * k, -0.018 * k), (0.026 * k, 0.010 * k), (0.030 * k, 0.026 * k), (0.026 * k, 0.044 * k), (0.014 * k, 0.054 * k), (0, 0.056 * k)], "shade", at, 24)


def lamps():
    turned = [(0, 0), (0.066, 0), (0.068, 0.004), (0.066, 0.009), (0.058, 0.012), (0.056, 0.016), (0.040, 0.021), (0.022, 0.030), (0.013, 0.042), (0.011, 0.052), (0.019, 0.058), (0.020, 0.063), (0.012, 0.070),
              (0.016, 0.085), (0.024, 0.106), (0.026, 0.122), (0.020, 0.146), (0.010, 0.166), (0.009, 0.174), (0.015, 0.179), (0.015, 0.184), (0.007, 0.190), (0.006, 0.232), (0.014, 0.236), (0.015, 0.262), (0.011, 0.268), (0, 0.269)]
    join("BedsideLamp", [lathe(turned, "brass", seg=40), trim(0.122, 0.222), trim(0.072, 0.392), tube([(0.0, 0.25, 0.015), (0.0, 0.25, 0.028), (0.0, 0.246, 0.034), (0.0, 0.205, 0.036)], 0.0009, "brass", 5),
                         lathe([(0, 0.196), (0.0035, 0.198), (0.004, 0.204), (0, 0.207)], "brass", (0, 0, 0.036), 10)] + spider(0.074, 0.388) + [tube([(0, 0.268, 0.0), (0.030, 0.300, 0), (0.034, 0.345, 0), (0.0, 0.388, 0)], 0.0012, "brass", 5), tube([(0, 0.268, 0.0), (-0.030, 0.300, 0), (-0.034, 0.345, 0), (0.0, 0.388, 0)], 0.0012, "brass", 5)], 1.2)
    shade("BedsideShade", 0.122, 0.072, 0.170, 0.222, 36, bulb_at=((0, 0.298, 0),))

    foot = [(0, 0), (0.148, 0), (0.152, 0.005), (0.150, 0.012), (0.132, 0.018), (0.126, 0.026), (0.070, 0.036), (0.030, 0.050), (0.018, 0.070), (0.026, 0.080), (0.026, 0.088), (0.014, 0.098), (0.012, 0.30), (0.012, 0.62),
            (0.021, 0.632), (0.024, 0.645), (0.021, 0.658), (0.012, 0.670), (0.011, 1.30), (0.018, 1.310), (0.019, 1.322), (0.009, 1.335), (0.009, 1.372), (0.016, 1.376), (0.017, 1.405), (0.012, 1.412), (0, 1.413)]
    join("StandingLamp", [lathe(foot, "brass", seg=44), trim(0.205, 1.345), trim(0.120, 1.625)] + spider(0.122, 1.62) + [tube([(0, 1.41, 0), (s * 0.045, 1.46, 0), (s * 0.05, 1.55, 0), (0, 1.62, 0)], 0.0014, "brass", 5) for s in (-1, 1)]
         + [lathe([(0.0, 1.618), (0.006, 1.620), (0.008, 1.628), (0.004, 1.636), (0.007, 1.644), (0, 1.652)], "brass", seg=16)], 0.8)
    shade("StandingShade", 0.205, 0.120, 0.280, 1.345, 48, bulb_at=((0, 1.442, 0), 1.2))

    # The wall bracket in every corridor: plate, swan-neck arm, cup, shade. The wall is at z 0.
    plate = [lathe([(0.048, 0), (0.050, 0.004), (0.046, 0.009), (0.036, 0.011), (0.033, 0.016), (0.018, 0.020), (0.012, 0.030), (0, 0.031)], "brass", (0, -0.06, 0), 40, "z", squash=(0.82, 1.9))]
    s = (0, 0, 0.150)
    arm = curve([(0, -0.060, 0.022), (0, -0.098, 0.052), (0, -0.118, 0.100), (0, -0.098, 0.142), (0, -0.062, 0.150)], 9)
    plate.append(tube(arm, [0.0062 - 0.0014 * i / len(arm) for i in range(len(arm))], "brass", 12))
    curl = [(0, -0.072 - 0.020 * (1 - t) * math.cos(t * 7.2) + 0.0, 0.062 + 0.020 * (1 - t) * math.sin(t * 7.2)) for t in [i / 26 for i in range(26)]]
    plate.append(tube(curl, 0.0030, "brass", 8))
    plate.append(lathe([(0, -0.066), (0.010, -0.066), (0.026, -0.058), (0.030, -0.050), (0.028, -0.047), (0.012, -0.050), (0.0105, -0.046), (0.0105, -0.008), (0.012, -0.006), (0, -0.005)], "brass", s, 30))
    plate += [trim(0.098, -0.036, s), trim(0.056, 0.116, s)] + spider(0.058, 0.110, s)
    plate += [tube([(0, -0.008, 0.150), (k * 0.026, 0.02, 0.150), (k * 0.028, 0.07, 0.150), (0, 0.110, 0.150)], 0.0011, "brass", 5) for k in (-1, 1)]
    for y in (-0.118, -0.002):
        plate.append(screw((0, y, 0.0085), "z", 0.004, "brass"))
    join("Sconce", plate, 1.3)
    shade("SconceShade", 0.098, 0.056, 0.152, -0.036, 28, s, ((0, 0.024, 0.150), 0.8))


def fittings():
    # A china-based knife switch. Wall side at z 0, front towards +Z.
    b = [box((0.088, 0.190, 0.022), (0, 0, 0.011), "porcelain", 0.006, 3), box((0.070, 0.034, 0.014), (0, 0.066, 0.027), "porcelain", 0.005), box((0.070, 0.034, 0.014), (0, -0.066, 0.027), "porcelain", 0.005)]
    for x in (-0.021, 0.021):
        for y in (0.066, -0.066):
            for k in (-0.0045, 0.0045):
                b.append(box((0.0022, 0.022, 0.024), (x + k, y, 0.044), "brass", 0.0008, 1))
            b.append(box((0.016, 0.026, 0.003), (x, y, 0.0345), "brass", 0.001))
            b.append(screw((x, y + (0.020 if y > 0 else -0.020), 0.022), "z", 0.0048, "brass"))
    for y in (0.084, -0.084):
        b.append(screw((0, y, 0.022), "z", 0.0042))
    join("SwitchBase", b, 1.3)
    for name, mat in (("SwitchBlack", "bakelite"), ("SwitchRed", "red_bakelite")):
        # The blades and the handle across them; origin at the hinge, blades up.
        h = [box((0.0052, 0.150, 0.015), (x, 0.066, 0.0), "brass", 0.001) for x in (-0.021, 0.021)]
        h.append(box((0.064, 0.020, 0.016), (0, 0.096, 0.012), mat, 0.004, 3))
        h.append(lathe([(0.0, 0.012), (0.0085, 0.013), (0.0075, 0.024), (0.0095, 0.040), (0.0120, 0.052), (0.0105, 0.061), (0, 0.065)], mat, (0, 0.096, 0), 20, "z"))
        h.append(lathe([(0, -0.029), (0.003, -0.029), (0.003, 0.029), (0, 0.029)], "steel", (0, 0, 0), 10, "x"))
        join(name, h, 1.3)
    board = [box((0.90, 0.300, 0.022), (0, 0, 0.011), "bakelite", 0.004)]
    for s in (-1, 1):
        board.append(box((0.94, 0.026, 0.034), (0, s * 0.156, 0.015), "green_paint", 0.004))
        board.append(box((0.026, 0.338, 0.034), (s * 0.457, 0, 0.015), "green_paint", 0.004))
        for x in (-0.457, -0.15, 0.15, 0.457):
            board.append(screw((x, s * 0.156, 0.032), "z", 0.0065))
    for i in range(6):
        board.append(box((0.074, 0.024, 0.0018), (-0.35 + i * 0.14, -0.122, 0.0228), "brass", 0.0006, 1))
    join("SwitchBoard", board)

    # The plate in the linen room's floor: chequered, with a ring to lift it by.
    h = []
    for s in (-1, 1):
        h.append(box((0.90, 0.016, 0.045), (0, 0.006, s * 0.4275), "iron", 0.003))
        h.append(box((0.045, 0.016, 0.81), (s * 0.4275, 0.006, 0), "iron", 0.003))
    h.append(box((0.802, 0.012, 0.802), (0, 0.006, 0), "iron", 0.003))
    bm = bmesh.new()
    step = 0.034
    for i in range(23):
        for j in range(23):
            x, z = (i - 11) * step, (j - 11) * step
            if abs(x - 0.27) < 0.045 and abs(z) < 0.085:
                continue
            along = (i + j) % 2
            a, c = (0.0135, 0.0042)
            ux, uz = (a, c) if along else (c, a)
            t = 0.0118
            vs = [bm.verts.new(U(x + ux, t, z)), bm.verts.new(U(x, t, z + uz)), bm.verts.new(U(x - ux, t, z)), bm.verts.new(U(x, t, z - uz))]
            k = 0.45
            vt = [bm.verts.new(U(x + ux * k, t + 0.0024, z)), bm.verts.new(U(x, t + 0.0024, z + uz * k)), bm.verts.new(U(x - ux * k, t + 0.0024, z)), bm.verts.new(U(x, t + 0.0024, z - uz * k))]
            bm.faces.new(vt)
            for q in range(4):
                bm.faces.new((vs[q], vs[(q + 1) % 4], vt[(q + 1) % 4], vt[q]))
    h.append(finish("studs", bm, "iron", 70))
    h.append(loft([(0.034, 0.074, 0.02, 0.0115), (0.034, 0.074, 0.02, 0.0145), (0.028, 0.068, 0.016, 0.0145), (0.026, 0.066, 0.015, 0.0125)], "iron", at=(0.27, 0, 0)))
    h.append(tube([(0.27 + math.cos(a) * 0.018, 0.0175, math.sin(a) * 0.046) for a in [TAU * i / 32 for i in range(32)]], 0.0055, "steel", 10, True))
    h.append(box((0.034, 0.012, 0.018), (0.252, 0.018, 0), "iron", 0.004))
    for z in (-0.26, 0.26):
        h.append(tube([(-0.405, 0.016, z - 0.06), (-0.405, 0.016, z + 0.06)], 0.009, "steel", 12))
        h.append(box((0.075, 0.005, 0.10), (-0.355, 0.0145, z), "iron", 0.0015))
        for k in (-0.03, 0.03):
            h.append(screw((-0.340, 0.017, z + k), "y", 0.007))
    join("Hatch", h)

    # Call plate of the goods lift. Wall at z 0.
    p = [box((0.135, 0.250, 0.030), (0, 0, 0.015), "green_paint", 0.006, 3), box((0.108, 0.034, 0.003), (0, 0.088, 0.0312), "brass", 0.001)]
    for x in (-0.055, 0.055):
        for y in (-0.112, 0.112):
            p.append(screw((x, y, 0.030), "z", 0.0048))
    for y, mat in ((0.030, "bakelite"), (-0.055, "red_bakelite")):
        p.append(lathe([(0.030, 0), (0.030, 0.006), (0.026, 0.010), (0.022, 0.009), (0.022, 0.003)], "chrome", (0, y, 0.030), 32, "z"))
        p.append(lathe([(0.020, 0.0), (0.020, 0.013), (0.018, 0.018), (0.010, 0.0205), (0, 0.021)], mat, (0, y, 0.030), 32, "z"))
    p.append(tube([(0, 0.125, 0.014), (0, 1.36, 0.014)], 0.0085, "steel", 12))
    join("LiftPanel", p)

    # The magnetic lock's box.
    k = [box((0.100, 0.165, 0.042), (0, 0, 0.021), "green_paint", 0.007, 3), box((0.072, 0.030, 0.002), (0, -0.045, 0.0425), "brass", 0.0007, 1)]
    for x in (-0.039, 0.039):
        for y in (-0.071, 0.071):
            k.append(screw((x, y, 0.042), "z", 0.0042))
    k.append(lathe([(0.021, 0), (0.021, 0.005), (0.017, 0.008), (0.0145, 0.006), (0.0145, 0)], "chrome", (0, 0.030, 0.042), 28, "z"))
    k.append(tube([(0, 0.080, 0.018), (0, 1.02, 0.018)], 0.0075, "steel", 12))
    join("LockBox", k)
    join("LockLens", [lathe([(0.0145, 0.0), (0.0140, 0.006), (0.0095, 0.0115), (0, 0.0135)], "glow", (0, 0.030, 0.044), 24, "z")])

    # Shutter of the goods lift: rolled slats, side channels, a bottom bar.
    sl = []
    bm = bmesh.new()
    n = 27
    pitch = 2.02 / n
    prof = [(0.000, 0.004), (0.10, 0.0125), (0.35, 0.0165), (0.65, 0.0165), (0.88, 0.0125), (0.94, 0.0035), (1.0, 0.004)]
    prev = None
    for i in range(n):
        for t, z in prof[:-1] if i < n - 1 else prof:
            y = 0.06 + (i + t) * pitch
            cur = [bm.verts.new(U(x, y, z)) for x in (-1.05, 1.05)]
            if prev:
                bm.faces.new((prev[0], prev[1], cur[1], cur[0]))
            prev = cur
    slats = finish("slats", bm, "green_paint", 34)
    # An open sheet has no inside: turn it to face the room.
    if sum(p.normal.y * p.area for p in slats.data.polygons) > 0:
        slats.data.flip_normals()
    sl.append(slats)
    sl.append(box((2.10, 0.075, 0.034), (0, 0.040, 0.012), "steel", 0.006))
    for s in (-1, 1):
        sl.append(box((0.085, 2.20, 0.075), (s * 1.085, 1.10, 0.020), "iron", 0.006))
        for i in range(8):
            sl.append(screw((s * 1.085, 0.16 + i * 0.275, 0.0575), "z", 0.011, "iron"))
        sl.append(tube(curve([(s * 0.16, 0.052, 0.028), (s * 0.16, 0.052, 0.062), (s * 0.10, 0.052, 0.070), (0, 0.052, 0.070)], 6), 0.0085, "steel", 10))
    sl.append(box((2.34, 0.30, 0.20), (0, 2.23, 0.075), "green_paint", 0.012, 3))
    for i in range(5):
        sl.append(screw((-1.0 + i * 0.5, 2.12, 0.175), "z", 0.010, "iron"))
    join("Shutter", sl, 0.6)


def brassware():
    """What hands close on: door furniture, the wardrobe's pulls, a padlock and the service key."""
    # The long plate behind a door's lever. Leaf side at z 0; origin 2 cm under the spindle.
    plate = loft([(0.0205, 0.098, 0.0205, 0.0), (0.0215, 0.099, 0.0215, 0.0015), (0.0215, 0.099, 0.0215, 0.0035), (0.0185, 0.096, 0.0185, 0.0055), (0.0175, 0.095, 0.0175, 0.0055)], "brass", "z", n=10)
    cut(plate, lathe([(0, -0.01), (0.0042, -0.01), (0.0042, 0.02), (0, 0.02)], "brass", (0, -0.036, 0), 20, "z"))
    cut(plate, box((0.0042, 0.018, 0.03), (0, -0.046, 0.005), "brass", 0))
    rose = [plate, box((0.016, 0.034, 0.001), (0, -0.044, 0.0010), "rubber", 0),
            lathe([(0.0150, 0.004), (0.0150, 0.008), (0.0128, 0.0105), (0.0110, 0.0110), (0.0110, 0.0135), (0, 0.0135)], "brass", (0, 0.02, 0), 32, "z")]
    for y in (0.080, -0.080):
        rose.append(screw((0, y, 0.0050), "z", 0.0042, "brass"))
    join("DoorRose", rose, 1.0)

    # The lever, for either hand. Origin on the spindle at the leaf's surface.
    for name, k in (("DoorLeverL", -1), ("DoorLeverR", 1)):
        path = curve([(0, 0, 0.044), (k * 0.016, 0.0005, 0.0500), (k * 0.045, 0.0020, 0.0500), (k * 0.080, -0.0015, 0.0495), (k * 0.104, -0.0040, 0.0480), (k * 0.113, 0.0000, 0.0440)], 10)
        n = len(path)
        fat = [0.0078 + 0.0020 * math.sin(min(1, i / n * 1.25) * math.pi) - 0.0012 * (i / n) for i in range(n)]
        join(name, [lathe([(0, 0.008), (0.0090, 0.008), (0.0090, 0.016), (0.0076, 0.019), (0.0076, 0.036), (0.0092, 0.040), (0.0098, 0.047), (0.0082, 0.0530), (0.0040, 0.0560), (0, 0.0565)], "brass", seg=28, axis="z"),
                    tube(path, fat, "brass", 16),
                    lathe([(0, -0.0075), (0.0050, -0.0062), (0.0074, 0), (0.0050, 0.0062), (0, 0.0075)], "brass", (k * 0.114, 0.0015, 0.0425), 18)], 1.2)

    # A bail to pull a wardrobe open by. Wood at z 0, hangs about its middle.
    pull = [loft([(0.0085, 0.052, 0.0085, 0.0), (0.0090, 0.0525, 0.0090, 0.0012), (0.0078, 0.0512, 0.0078, 0.0024)], "brass", "z")]
    for y in (0.034, -0.034):
        pull.append(lathe([(0.0062, 0.002), (0.0062, 0.0045), (0.0042, 0.0065), (0.0042, 0.013), (0.0056, 0.0165), (0.0044, 0.0200), (0, 0.0208)], "brass", (0, y, 0), 18, "z"))
    path = curve([(0, 0.034, 0.015), (0, 0.030, 0.0215), (0, 0.014, 0.0262), (0, -0.014, 0.0262), (0, -0.030, 0.0215), (0, -0.034, 0.015)], 8)
    pull.append(tube(path, [0.0030 + 0.0014 * math.sin(i / (len(path) - 1) * math.pi) for i in range(len(path))], "brass", 12))
    join("Pull", pull, 1.4)

    # The padlock on the gate, centred on its body; the shackle goes up through the chain.
    body = loft([(0.034, 0.039, 0.012, -0.0165), (0.037, 0.042, 0.014, -0.0135), (0.037, 0.042, 0.014, 0.0135), (0.034, 0.039, 0.012, 0.0165)], "brass", "z", (0, -0.008, 0), n=8)
    shackle = tube(curve([(-0.022, 0.028, 0), (-0.022, 0.060, 0), (-0.016, 0.078, 0), (0, 0.086, 0), (0.016, 0.078, 0), (0.022, 0.060, 0), (0.022, 0.028, 0)], 8), 0.0052, "steel", 14)
    join("Padlock", [body, shackle, loft([(0.009, 0.013, 0.009, 0.0165), (0.009, 0.013, 0.009, 0.0180), (0.0078, 0.0118, 0.0078, 0.0188)], "steel", "z", (0, -0.012, 0)),
                     box((0.0026, 0.011, 0.001), (0, -0.014, 0.0190), "rubber", 0)]
         + [lathe([(0.0030, 0.0165), (0.0026, 0.0176), (0, 0.0180)], "brass", (x, y, 0), 12, "z") for x in (-0.026, 0.026) for y in (0.022, -0.038)], 1.2)

    # One link of the chain, standing along Y.
    link = [(math.copysign(0.0075, math.cos(a)) * min(1, abs(math.cos(a)) * 1.6) , math.sin(a) * 0.0085 + math.copysign(0.0185, math.sin(a)), 0) for a in [TAU * (i + 0.5) / 28 for i in range(28)]]
    join("ChainLink", [tube(link, 0.0034, "iron", 10, closed=True)], 1.0)

    # The service key, lying flat, the bit towards +Z; and the paper tag tied to it.
    y = 0.0042
    ring = [(-0.016 + math.cos(a) * 0.0175, y, math.sin(a) * 0.0145) for a in [TAU * i / 40 for i in range(40)]]
    key = [tube(ring, 0.0028, "brass", 12, closed=True),
           tube([(-0.001, y, 0), (0.073, y, 0)], 0.0033, "brass", 14)]
    for x, r in ((0.002, 0.0054), (0.007, 0.0042), (0.011, 0.0050), (0.050, 0.0042)):
        key.append(lathe([(0, -0.0016), (r * 0.8, -0.0016), (r, 0), (r * 0.8, 0.0016), (0, 0.0016)], "brass", (x, y, 0), 18, "x"))
    key += [box((0.0040, 0.0030, 0.016), (0.0570, y, 0.0095), "brass", 0.0005, 1), box((0.0040, 0.0030, 0.012), (0.0620, y, 0.0075), "brass", 0.0005, 1),
            box((0.0040, 0.0030, 0.016), (0.0670, y, 0.0095), "brass", 0.0005, 1), box((0.0130, 0.0030, 0.0055), (0.0620, y, 0.0045), "brass", 0.0005, 1),
            box((0.0035, 0.0030, 0.0030), (0.0600, y, 0.0165), "brass", 0.0005, 1)]
    join("Key", key, 1.6)
    card = outline([(-0.0425, -0.025), (0.030, -0.025), (0.0425, -0.013), (0.0425, 0.013), (0.030, 0.025), (-0.0425, 0.025)], 0.0011, "paper", (-0.075, 0.0016, 0.02), 0.0003)
    cut(card, lathe([(0, -0.01), (0.0024, -0.01), (0.0024, 0.02), (0, 0.02)], "paper", (-0.041, 0, 0.02), 16))
    eye = tube([(-0.041 + math.cos(a) * 0.0034, 0.0027, 0.02 + math.sin(a) * 0.0034) for a in [TAU * i / 20 for i in range(20)]], 0.0007, "brass", 6, closed=True)
    string = [tube(curve([(-0.041, 0.0022, 0.02), (-0.0375, 0.0040, 0.0155 + d), (-0.0345, 0.0058, 0.007 + d), (-0.0310, 0.0072, 0.001), (-0.0290, 0.0016, -0.001)], 6), 0.0007, "leather", 6) for d in (0, 0.0035)]
    rules = [box((0.044, 0.0002, 0.0006), (-0.086, 0.00275, z), "blue_print", 0) for z in (0.010, 0.018, 0.026, 0.034)]
    join("KeyTag", [card, eye] + string + rules, 1.6)


def couch():
    """The pad of an examination couch and the strap that goes over it. Long side along X, underside at y 0."""
    hx, hz, h = 0.93, 0.40, 0.115
    bm = bmesh.new()
    nx, nz = 70, 32
    random.seed(4)

    def top(x, z):
        ex, ez = 1 - (abs(x) / hx) ** 10, 1 - (abs(z) / hz) ** 6
        crown = 0.016 * max(0.0, ex) ** 0.5 * max(0.0, ez) ** 0.5
        # Where people have lain.
        dip = -0.020 * math.exp(-((x + 0.1) / 0.45) ** 2 - (z / 0.2) ** 2) - 0.010 * math.exp(-((x + 0.68) / 0.13) ** 2 - (z / 0.13) ** 2)
        wr = 0.0035 * noise.noise(Vector((x * 5, z * 11, 1.3))) + 0.0018 * noise.noise(Vector((x * 17, z * 23, 5)))
        seam = 0
        for sx in (-0.45, 0.45):
            seam -= 0.0075 * math.exp(-((x - sx) / 0.007) ** 2) + 0.004 * math.exp(-((x - sx) / 0.03) ** 2)
        return h + crown + dip + wr + seam
    vs = [[None] * (nz + 1) for _ in range(nx + 1)]
    for i in range(nx + 1):
        for j in range(nz + 1):
            a, b = -1 + 2 * i / nx, -1 + 2 * j / nz
            # Crowd the rows towards the edges, and round the corners.
            a, b = math.copysign(1 - (1 - abs(a)) ** 1.25, a), math.copysign(1 - (1 - abs(b)) ** 1.25, b)
            x, z = a * hx, b * hz
            cr = 0.045
            dx, dz = abs(x) - (hx - cr), abs(z) - (hz - cr)
            if dx > 0 and dz > 0:
                d = math.hypot(dx, dz)
                if d > cr:
                    x = math.copysign(hx - cr + dx * cr / d, x)
                    z = math.copysign(hz - cr + dz * cr / d, z)
            vs[i][j] = bm.verts.new(U(x, top(x, z), z))
    for i in range(nx):
        for j in range(nz):
            bm.faces.new((vs[i][j], vs[i + 1][j], vs[i + 1][j + 1], vs[i][j + 1]))
    rim = [vs[i][0] for i in range(nx + 1)] + [vs[nx][j] for j in range(1, nz + 1)] + [vs[i][nz] for i in range(nx - 1, -1, -1)] + [vs[0][j] for j in range(nz - 1, 0, -1)]
    prev = rim
    for k, (y, out) in enumerate(((h - 0.012, 0.006), (h * 0.5, 0.010), (0.012, 0.006), (0.0, 0.0))):
        ring = []
        for v in rim:
            c = v.co.copy()
            d = Vector((c.x / hx ** 2, c.y / hz ** 2, 0)).normalized()
            ring.append(bm.verts.new(Vector((c.x, c.y, y)) + d * (out + 0.0012 * noise.noise(c * 14 + Vector((0, 0, k))))))
        for a in range(len(rim)):
            b = (a + 1) % len(rim)
            bm.faces.new((prev[a], prev[b], ring[b], ring[a]))
        prev = ring
    bm.faces.new(prev)
    pad = [finish("pad", bm, "vinyl", 60)]
    for y in (h - 0.004, 0.006):
        pad.append(tube([(x * 1.007, y, z * 1.012) for x, z in rr(hx, hz, 0.045, 6)], 0.0052, "vinyl", 8, True))
    join("CouchPad", pad)

    # The strap: up one side, across, down the other.
    path = [(-0.10, 0.425), (0.02, 0.424), (0.085, 0.419), (0.117, 0.402), (0.128, 0.375), (0.130, 0.20), (0.127, 0.0), (0.130, -0.20), (0.128, -0.375), (0.117, -0.402), (0.085, -0.419), (0.02, -0.424), (-0.10, -0.425)]
    c3 = curve([(0, y, z) for y, z in path], 5)
    bm = bmesh.new()
    prev = None
    for i, p in enumerate(c3):
        a, b = Vector(c3[max(0, i - 1)]), Vector(c3[min(len(c3) - 1, i + 1)])
        d = (b - a).normalized()
        nrm = Vector((0, -d.z, d.y))
        if nrm.y < 0 or abs(nrm.y) < 1e-4 and nrm.z * p[2] < 0:
            nrm = -nrm
        q = []
        for x, t in ((-0.0275, 0.0), (-0.0275, 0.0030), (-0.0250, 0.0042), (0.0250, 0.0042), (0.0275, 0.0030), (0.0275, 0.0)):
            w = Vector(p) + nrm * t
            q.append(bm.verts.new(U(x, w.y, w.z)))
        if prev:
            for k in range(6):
                m = (k + 1) % 6
                bm.faces.new((prev[k], prev[m], q[m], q[k]))
        prev = q
    st = [finish("strap", bm, "leather", 50)]
    zb, yb = 0.16, 0.1375
    st.append(tube([(x, yb, zb + z) for x, z in rr(0.036, 0.026, 0.008, 4)], 0.0034, "steel", 8, True))
    st.append(tube([(-0.034, yb, zb), (0.034, yb, zb)], 0.0030, "steel", 8))
    st.append(tube([(0, yb + 0.003, zb), (0, yb + 0.0045, zb + 0.029)], 0.0024, "steel", 8))
    st.append(box((0.060, 0.0038, 0.15), (0, yb - 0.0005, zb - 0.095), "leather", 0.0012))
    st.append(box((0.064, 0.0075, 0.016), (0, yb + 0.0005, zb - 0.075), "leather", 0.002))
    for i in range(4):
        st.append(lathe([(0.0034, 0), (0.0036, 0.0012), (0.0022, 0.0014), (0.002, 0)], "brass", (0, yb + 0.0013, zb - 0.105 - i * 0.018), 12))
    join("Strap", st, 1.4)


# ------------------------------------------------------------------ cloth (tiling weave, no bake)

def grid_cloth(name, rows, mat, thick=0.0, uv_scale=1.0):
    """rows[j][i] = ((x, y, z), (u, v)) in Unity axes."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    vs = [[bm.verts.new(U(*p)) for p, _ in r] for r in rows]
    for j in range(len(rows) - 1):
        for i in range(len(rows[0]) - 1):
            f = bm.faces.new((vs[j][i], vs[j][i + 1], vs[j + 1][i + 1], vs[j + 1][i]))
            for lp, (a, b) in zip(f.loops, ((j, i), (j, i + 1), (j + 1, i + 1), (j + 1, i))):
                lp[uv].uv = rows[a][b][1]
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    me.materials.append(plain(mat))
    for p in me.polygons:
        p.use_smooth = True
    if thick:
        only(ob)
        m = ob.modifiers.new("s", "SOLIDIFY")
        m.thickness, m.offset, m.use_even_offset = thick, 0.0, False
        bpy.ops.object.modifier_apply(modifier="s")
    return ob


def drape(name, width, pleats, tied, seed):
    """One curtain, 2.36 m long, hanging from y 2.46: gathered at the top, falling into the floor's direction unevenly."""
    rnd = random.Random(seed)
    nu, nv = pleats * 14, 40
    top, bottom = 2.455, 0.035
    phase = [rnd.uniform(-0.5, 0.5) for _ in range(pleats + 2)]
    amp = [rnd.uniform(0.75, 1.25) for _ in range(pleats + 2)]
    rows = []
    for j in range(nv + 1):
        t = j / nv
        y = top + (bottom - top) * t
        row, run, last = [], 0.0, None
        for i in range(nu + 1):
            s = i / nu
            k = s * pleats
            a, f = int(min(k, pleats - 1)), k - int(min(k, pleats - 1))
            wander = (phase[a] * (1 - f) + phase[a + 1] * f) * min(1.0, t * 1.6)
            size = amp[a] * (1 - f) + amp[a + 1] * f
            depth = (0.016 + 0.030 * min(1.0, t * 2.2) + 0.010 * t) * size
            th = TAU * k + wander * 2.2
            # Sharper crests than a sine: cloth folds, it does not ripple.
            z = depth * (math.sin(th) + 0.22 * math.sin(2 * th + 0.6 + wander))
            x = (s - 0.5) * width * (1 + 0.05 * t) + 0.35 * depth * math.cos(th) * 0.5
            if tied:
                # Held back at hip height: the cloth narrows to the cord and opens again below it.
                d = math.exp(-((y - 1.02) / 0.34) ** 2)
                x = x * (1 - 0.56 * d) + 0.30 * width * d * tied
                z = z * (1 - 0.35 * d)
            z += 0.008 * noise.noise(Vector((x * 4, y * 2.2, seed)))
            y2 = y + (0.010 * math.sin(th * 0.5 + seed) if j == nv else 0)
            p = (x, y2, z)
            if last is not None:
                run += math.dist(p, last)
            last = p
            row.append((p, (run, y2)))
        rows.append(row)
    cloth = grid_cloth("cloth", rows, "curtain", 0.004)
    parts = [cloth]
    # Heading tape.
    join(name, parts)
    if tied:
        w = width * 0.44 * 0.5 + 0.012
        cx = 0.30 * width * tied
        loop = [(cx + math.cos(a) * w, 1.02 + 0.02 * math.cos(a) * tied, math.sin(a) * 0.052) for a in [TAU * i / 36 for i in range(36)]]
        join(name + "Tie", [tube(loop, 0.0075, "cord", 8, True), tube([(cx + w * 0.3, 1.01, 0.05), (cx + w * 0.3, 0.93, 0.062), (cx + w * 0.3, 0.86, 0.058)], [0.006, 0.010, 0.016], "cord", 10)])
        metric_uv(bpy.data.objects[name + "Tie"])


def metric_uv(ob):
    """Box-projected UVs in metres, for parts that take a tiling texture."""
    me = ob.data
    uv = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        n = p.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in p.loop_indices:
            c = me.vertices[me.loops[li].vertex_index].co
            uv.data[li].uv = [(c.y, c.z), (c.x, c.z), (c.x, c.y)][ax]


def curtains():
    # Two for a window drawn open, one for a window kept shut; left and right are mirrored in the game.
    drape("CurtainNarrow", 0.30, 5, 1, 3)
    drape("CurtainHalf", 0.46, 7, 1, 8)
    drape("CurtainShut", 0.80, 10, 0, 12)
    rod = [lathe([(0, -0.90), (0.010, -0.897), (0.021, -0.880), (0.024, -0.862), (0.019, -0.846), (0.011, -0.838), (0.016, -0.832), (0.016, -0.826), (0.0115, -0.822), (0.0115, 0.822), (0.016, 0.826), (0.016, 0.832), (0.011, 0.838),
                  (0.019, 0.846), (0.024, 0.862), (0.021, 0.880), (0.010, 0.897), (0, 0.90)], "rod", (0, 2.495, 0), 18, "x")]
    for x in (-0.74, 0.74):
        rod.append(tube(curve([(x, 2.44, -0.084), (x, 2.45, -0.03), (x, 2.478, -0.002)], 6), 0.005, "rod", 8))
        rod.append(lathe([(0.020, -0.090), (0.020, -0.084), (0.012, -0.080), (0, -0.080)], "rod", (x, 2.44, 0), 16, "z"))
    ob = join("CurtainRod", rod)
    metric_uv(ob)
    ob = join("CurtainRing", [tube([(0.0, 2.492 + math.cos(a) * 0.019, math.sin(a) * 0.019) for a in [TAU * i / 20 for i in range(20)]], 0.0022, "rod", 6, True)])
    metric_uv(ob)


def simulate(ob, frames, **kw):
    sc = bpy.context.scene
    only(ob)
    m = ob.modifiers.new("Cloth", "CLOTH")
    s = m.settings
    s.quality = 10
    for k, v in kw.items():
        if hasattr(s, k):
            setattr(s, k, v)
    c = m.collision_settings
    c.distance_min = 0.004
    c.use_self_collision = True
    c.self_distance_min = 0.004
    c.collision_quality = 4
    m.point_cache.frame_start, m.point_cache.frame_end = 1, frames
    for f in range(1, frames + 1):
        sc.frame_set(f)
    only(ob)
    bpy.ops.object.modifier_apply(modifier="Cloth")
    sc.frame_set(1)


def collider(ob):
    only(ob)
    bpy.ops.object.modifier_add(type="COLLISION")
    ob.collision.thickness_outer = 0.004
    ob.collision.cloth_friction = 25
    return ob


def bedding():
    """For an iron bedstead: mattress underside at y 0, head towards -X."""
    hx, hz, h = 0.92, 0.385, 0.13
    # Mattress: ticking with a welt round both edges, hollowed in the middle.
    n = []
    for k in range(13):
        t = k / 12
        y = h * t
        bulge = 0.016 * math.sin(math.pi * t) ** 0.6 if 0 < t < 1 else 0
        n.append((hx - 0.014 + bulge, hz - 0.014 + bulge, 0.05, y))
    m = loft(n, "ticking", n=6, smooth=70)
    only(m)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.quads_convert_to_tris()
    bpy.ops.mesh.subdivide(number_cuts=1)
    bpy.ops.object.mode_set(mode="OBJECT")
    parts = [m]
    for y in (0.004, h - 0.002):
        parts.append(tube([(x, y, z) for x, z in rr(hx - 0.006, hz - 0.006, 0.05, 6)], 0.0055, "ticking", 8, True))
    mattress = join("Mattress", parts)
    metric_uv(mattress)

    hard = collider(box((hx * 2, h, hz * 2), (0, h / 2, 0), "ticking", 0.03, 3, name="hard"))
    floor = collider(box((3, 0.05, 3), (0, -0.30, 0), "ticking", 0, name="floor"))

    # The pillow: thick in the middle, drawn in between its corners, dented by a head.
    px, pz, thick = 0.20, 0.30, 0.125
    sides = []
    for s in (1, -1):
        rows = []
        for i in range(45):
            row = []
            for j in range(61):
                a, b = -1 + 2 * i / 44, -1 + 2 * j / 60
                a, b = math.sin(a * math.pi / 2), math.sin(b * math.pi / 2)
                full = max(0.0, (1 - abs(a) ** 2.6)) ** 0.55 * max(0.0, (1 - abs(b) ** 2.6)) ** 0.55
                x = a * px * (1 - 0.075 * (1 - b * b) * abs(a) ** 3)
                z = b * pz * (1 - 0.045 * (1 - a * a) * abs(b) ** 3)
                near = 1 - full
                # Creases run in from the seam and die out over the filling.
                pucker = 0.013 * near * full ** 0.35 * (noise.noise(Vector((x * 46, z * 7, s * 3))) * abs(b) ** 2 + noise.noise(Vector((x * 7, z * 46, s * 3 + 9))) * abs(a) ** 2)
                soft = 0.006 * noise.noise(Vector((x * 9, z * 8, s)))
                dent = 0.030 * math.exp(-((x - 0.01) / 0.085) ** 2 - ((z + 0.02) / 0.11) ** 2) if s > 0 else 0
                y = thick * (0.30 + (0.70 * full if s > 0 else -0.28 * full)) + (soft + pucker if s > 0 else 0) * min(1, full * 3) - dent
                row.append(((-0.66 + x, h - 0.006 + y, z), (x + s, z)))
            rows.append(row)
        sides.append(grid_cloth("side", rows if s > 0 else [r[::-1] for r in rows], "linen"))
    pillow = join("Pillow", sides)
    only(pillow)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=0.0004)
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")

    # A grey-green army blanket, thrown over and turned back at the top.
    nx, nz, x0, x1, w = 84, 84, -0.34, 1.00, 1.16
    rows = []
    for i in range(nx + 1):
        rows.append([((x0 + (x1 - x0) * i / nx + 0.018 * math.sin(j / nz * 5), h + 0.03 + 0.012 * noise.noise(Vector((i * 0.12, j * 0.12, 2))), (j / nz - 0.5) * w + 0.02 * math.sin(i / nx * 4)), (i / nx * (x1 - x0), j / nz * w)) for j in range(nz + 1)])
    blanket = grid_cloth("Blanket", rows, "blanket")
    simulate(blanket, 70, mass=0.45, bending_stiffness=1.2, tension_stiffness=25, compression_stiffness=25, shear_stiffness=8, air_damping=2)
    only(blanket)
    for kind, kw in (("SOLIDIFY", dict(thickness=0.007, offset=1.0)), ("SUBSURF", dict(levels=1))):
        mm = blanket.modifiers.new("m", kind)
        for k, v in kw.items():
            setattr(mm, k, v)
        bpy.ops.object.modifier_apply(modifier="m")
    # Wool that has been slept under: long shallow creases the cloth solver is too stiff for.
    for v in blanket.data.vertices:
        c = v.co
        v.co += v.normal * (0.0055 * noise.noise(Vector((c.x * 3.0 + c.y * 2.0, c.y * 9.0, c.z * 5))) + 0.0025 * noise.noise(Vector((c.x * 14, c.y * 6, c.z * 9))))
    thin(blanket, 16000)

    # The sheet turned down over its top edge.
    rows = []
    for j in range(61):
        z = (j / 60 - 0.5) * 2
        side = max(0.0, abs(z) * 0.56 - 0.375)
        zz = math.copysign(min(abs(z) * 0.56, 0.375 + 0.055 * math.sin(min(side / 0.055, 1.35))), z)
        dropy = -max(0.0, side - 0.02)
        row = []
        for i in range(19):
            t = i / 18
            x = -0.405 + 0.185 * t + 0.010 * noise.noise(Vector((z * 3, t, 4)))
            lift = 0.016 + 0.014 * math.sin(math.pi * min(1, t * 1.0)) ** 0.5 + 0.006 * noise.noise(Vector((z * 6, t * 3, 9)))
            row.append(((x, h + lift + dropy, zz + (0.010 * math.copysign(1, z) if side > 0.02 else 0)), (t * 0.185, j / 60 * 1.12)))
        rows.append(row)
    grid_cloth("SheetFold", rows, "linen", 0.010)
    for o in (hard, floor):
        bpy.data.objects.remove(o)

    # Folded sheets, four to a pile; each is its own few layers with a round fold to the front.
    rnd = random.Random(6)
    for k in range(3):
        bm = bmesh.new()
        layers = 2
        y = 0.0
        pieces = []
        for q in range(layers):
            t = 0.0212
            jx, jz = rnd.uniform(-0.004, 0.004), rnd.uniform(-0.004, 0.004)
            nx_, nz_ = 16, 12
            hx_, hz_ = 0.205 + rnd.uniform(-0.003, 0.003), 0.145 + rnd.uniform(-0.003, 0.003)
            seed = k * 10 + q
            pr = []
            for (dy, ins) in ((0.0, 0.011), (t * 0.14, 0.0032), (t * 0.5, 0.0), (t * 0.86, 0.0032), (t, 0.011)):
                pr.append((hx_ - ins, hz_ - ins, 0.010, dy))
            piece = loft([(a_, b_, c_, y + d_) for a_, b_, c_, d_ in pr], "linen", at=(jx, 0, jz), n=3, smooth=75)
            for v in piece.data.vertices:
                c = v.co
                v.co.z += 0.0022 * noise.noise(Vector((c.x * 9, c.y * 9, seed))) * (1 if q else 0.4)
                v.co.x += 0.0018 * noise.noise(Vector((c.y * 14, seed, c.z * 30)))
                v.co.y += 0.0018 * noise.noise(Vector((c.x * 14, c.z * 30, seed)))
            pieces.append(piece)
            y += t * 0.97
        bm.free()
        ob = join("Linen%d" % k, pieces)
        metric_uv(ob)


def thin(ob, tris):
    n = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if n <= tris:
        return
    only(ob)
    m = ob.modifiers.new("d", "DECIMATE")
    m.ratio = tris / n
    bpy.ops.object.modifier_apply(modifier="d")


# ------------------------------------------------------------------ the front hall

def panel(hx, hy, at, mat, proud=0.010, inset=0.016, back=False):
    """A raised field in a door or a desk front: a chamfer up to a flat."""
    s = -1 if back else 1
    z = at[2]
    return loft([(hx, hy, 0.002, z), (hx - 0.004, hy - 0.004, 0.002, z + s * proud * 0.35), (hx - inset - 0.020, hy - inset - 0.020, 0.002, z + s * proud), (hx - inset - 0.024, hy - inset - 0.024, 0.002, z + s * proud)], mat, "z", (at[0], at[1], 0), n=2, smooth=20)


def frontdoor():
    """The way out: a heavy double door with wired glass, what locks it, and what unlocks it."""
    W, TALL, D = 0.925, 2.26, 0.052
    # A leaf, hinged on x 0, running to +X. The same from both faces, so its twin is it turned round.
    p = []
    stile, z = 0.135, 0.0
    for x in (stile / 2, W - stile / 2):
        p.append(box((stile, TALL, D), (x, TALL / 2 + 0.004, z), "door_oak", 0.004, 2))
    rails = ((0.15, 0.30), (0.965, 0.17), (2.18, 0.16))
    for y, h in rails:
        p.append(box((W - stile * 2 + 0.004, h, D), (W / 2, y, z), "door_oak", 0.004, 2))
    for s in (1, -1):
        p.append(panel((W - stile * 2) / 2, (0.880 - 0.300) / 2, (W / 2, 0.590, s * 0.010), "door_oak", 0.012, back=s < 0))
    p.append(box((W - stile * 2, 0.60, 0.014), (W / 2, 0.59, 0), "door_oak", 0))
    # Glazing bars, and the bead that holds each pane.
    gy0, gy1 = 1.05, 2.10
    gx0, gx1 = stile, W - stile
    p.append(box((0.030, gy1 - gy0, 0.034), (W / 2, (gy0 + gy1) / 2, 0), "door_oak", 0.005, 2))
    for k in (1, 2):
        p.append(box((gx1 - gx0, 0.030, 0.034), (W / 2, gy0 + (gy1 - gy0) * k / 3, 0), "door_oak", 0.005, 2))
    for s in (1, -1):
        for y in (gy0 + 0.006, gy1 - 0.006):
            p.append(box((gx1 - gx0, 0.014, 0.012), (W / 2, y, s * 0.017), "door_oak", 0.004, 2))
        for x in (gx0 + 0.006, gx1 - 0.006):
            p.append(box((0.014, gy1 - gy0, 0.012), (x, (gy0 + gy1) / 2, s * 0.017), "door_oak", 0.004, 2))
        # Kicked for forty years: a brass plate along the foot.
        p.append(box((W - 0.09, 0.215, 0.0022), (W / 2, 0.135, s * (D / 2 + 0.0008)), "brass", 0.0008, 1))
        for x in (0.07, W / 2, W - 0.07):
            for y in (0.045, 0.225):
                p.append(screw((x, y, s * (D / 2 + 0.0018)), "z", 0.0042, "brass"))
        # A bar to lean on.
        bz = s * (D / 2 + 0.058)
        p.append(tube([(0.150, 1.012, bz), (W - 0.095, 1.012, bz)], 0.0135, "brass", 18))
        for x in (0.165, W - 0.110):
            p.append(lathe([(0.026, 0.0), (0.026, 0.005), (0.018, 0.009), (0.0105, 0.015), (0.0095, 0.046), (0.0125, 0.052), (0.0125, 0.060), (0, 0.062)] if s > 0 else
                           [(0.026, 0.0), (0.026, -0.005), (0.018, -0.009), (0.0105, -0.015), (0.0095, -0.046), (0.0125, -0.052), (0.0125, -0.060), (0, -0.062)], "brass", (x, 1.012, s * D / 2), 26, "z"))
    for y in (0.28, 1.15, 2.02):
        p.append(tube([(-0.004, y - 0.055, D / 2 + 0.004), (-0.004, y + 0.055, D / 2 + 0.004)], 0.0085, "brass", 14))
    join("FrontLeaf", p, 0.62)
    g = [box((gx1 - gx0, gy1 - gy0, 0.006), (W / 2, (gy0 + gy1) / 2, 0), "glass", 0)]
    join("FrontGlass", g)
    wire = []
    step = 0.0375
    n = int((gx1 - gx0) / step)
    for i in range(1, n + 1):
        wire.append(box((0.0011, gy1 - gy0 - 0.02, 0.0011), (gx0 + i * step - 0.01, (gy0 + gy1) / 2, 0), "steel", 0))
    for i in range(1, int((gy1 - gy0) / step) + 1):
        wire.append(box((gx1 - gx0 - 0.02, 0.0011, 0.0011), (W / 2, gy0 + i * step - 0.008, 0), "steel", 0))
    join("FrontWire", wire, 0.12)

    # Two magnets under the head of the frame. Back (against the head's face) at z 0, hangs down from y 0.
    m = []
    for x in (-0.335, 0.335):
        m.append(box((0.56, 0.066, 0.050), (x, -0.036, 0.027), "steel", 0.005, 3))
        m.append(box((0.50, 0.046, 0.006), (x, -0.036, 0.0035), "iron", 0.001))
        for k in (-0.245, 0.245):
            m.append(screw((x + k, -0.036, 0.052), "z", 0.0062))
        m.append(box((0.10, 0.030, 0.0016), (x, -0.036, 0.0526), "brass", 0.0005, 1))
    m.append(box((0.092, 0.092, 0.058), (0, -0.040, 0.030), "green_paint", 0.008, 3))
    m.append(lathe([(0.020, 0), (0.020, 0.005), (0.0165, 0.008), (0.0140, 0.006), (0.0140, 0)], "chrome", (0, -0.040, 0.059), 28, "z"))
    for s in (-1, 1):
        m.append(tube(curve([(s * 0.045, -0.018, 0.030), (s * 0.058, -0.012, 0.030), (s * 0.075, -0.020, 0.030)], 6), 0.006, "rubber", 10))
    join("MagBar", m, 1.0)
    # The plate on each leaf that the magnet holds.
    a = [box((0.44, 0.056, 0.014), (0, 0, 0.007), "steel", 0.003, 2)]
    for k in (-0.17, 0, 0.17):
        a.append(screw((k, 0, 0.014), "z", 0.0075))
    join("Armature", a, 1.0)

    # Motor bolts: a long rod on the meeting edge, with its box of works.
    b = [box((0.074, 0.235, 0.046), (0, 0, 0.023), "green_paint", 0.007, 3), box((0.050, 0.026, 0.002), (0, 0.062, 0.0465), "brass", 0.0006, 1)]
    for x in (-0.028, 0.028):
        for y in (-0.105, 0.105):
            b.append(screw((x, y, 0.046), "z", 0.0042))
    for y in (-0.36, -0.60, 0.36, 0.60):
        b.append(box((0.046, 0.030, 0.030), (0, y, 0.015), "iron", 0.004, 2))
    join("BoltBox", b, 1.1)
    join("BoltRod", [tube([(0, 0.112, 0.016), (0, 0.80, 0.016)], 0.0088, "steel", 14), lathe([(0, 0.800), (0.0088, 0.800), (0.0060, 0.812), (0, 0.814)], "steel", (0, 0, 0.016), 14)], 1.0)

    # The reader by the door. Wall at z 0; the card goes down through the slot on its right side.
    r = [loft([(0.058, 0.098, 0.010, 0.0), (0.060, 0.100, 0.012, 0.003), (0.060, 0.100, 0.012, 0.040), (0.054, 0.094, 0.010, 0.0475), (0.050, 0.090, 0.008, 0.0485)], "grey_plastic", "z", n=6)]
    cut(r[0], box((0.0055, 0.30, 0.030), (0.038, 0, 0.046), "rubber", 0), 0.0012)
    r.append(box((0.064, 0.040, 0.0016), (-0.016, -0.052, 0.0490), "brass", 0.0006, 1))
    r.append(box((0.064, 0.036, 0.0020), (-0.016, 0.052, 0.0488), "bakelite", 0.0008, 1))
    for x in (-0.034, 0.002):
        r.append(lathe([(0.0100, 0), (0.0100, 0.003), (0.0085, 0.005), (0.0070, 0.004), (0.0070, 0)], "chrome", (x, 0.052, 0.0495), 24, "z"))
    for y in (0.086, -0.086):
        r.append(screw((-0.016, y, 0.0482), "z", 0.0036))
    r.append(tube([(0, 0.098, 0.018), (0, 1.02, 0.018)], 0.0075, "steel", 12))
    join("Reader", r, 1.5)
    join("ReaderLens", [lathe([(0.0070, 0.0), (0.0068, 0.003), (0.0046, 0.0056), (0, 0.0066)], "glow", (0, 0, 0), 20, "z")])

    # The cash box the card is kept in, its lid apart. Origin at the middle of its foot.
    c = [box((0.300, 0.004, 0.220), (0, 0.004, 0), "green_paint", 0.0015)]
    for s in (-1, 1):
        c.append(box((0.300, 0.072, 0.004), (0, 0.040, s * 0.108), "green_paint", 0.0015))
        c.append(box((0.004, 0.072, 0.212), (s * 0.148, 0.040, 0), "green_paint", 0.0015))
    c.append(box((0.288, 0.010, 0.208), (0, 0.011, 0), "baize", 0.002))
    c.append(box((0.034, 0.030, 0.006), (0, 0.056, 0.112), "steel", 0.0015))
    c.append(lathe([(0.0050, 0), (0.0050, 0.002), (0, 0.0022)], "brass", (0, 0.056, 0.115), 18, "z"))
    join("CashBox", c, 1.2)
    k = [box((0.306, 0.004, 0.226), (0, 0.016, 0.113), "green_paint", 0.0015)]
    for s in (-1, 1):
        k.append(box((0.306, 0.018, 0.004), (0, 0.008, 0.113 + s * 0.111), "green_paint", 0.0015))
        k.append(box((0.004, 0.018, 0.218), (s * 0.151, 0.008, 0.113), "green_paint", 0.0015))
    k.append(tube(curve([(-0.045, 0.018, 0.113), (-0.045, 0.034, 0.113), (-0.036, 0.040, 0.113), (0.036, 0.040, 0.113), (0.045, 0.034, 0.113), (0.045, 0.018, 0.113)], 6), 0.0042, "steel", 12))
    join("CashLid", k, 1.2)


def lobby():
    """What stands on and behind the front desk."""
    # The bell.
    join("DeskBell", [lathe([(0, 0), (0.044, 0), (0.046, 0.003), (0.046, 0.008), (0.040, 0.012), (0.034, 0.013), (0, 0.013)], "wood", seg=48),
                      lathe([(0.0385, 0.017), (0.0395, 0.0185), (0.0375, 0.030), (0.0300, 0.0410), (0.0170, 0.0475), (0.0065, 0.0492), (0.0060, 0.0480), (0.0165, 0.0462), (0.0290, 0.0398), (0.0362, 0.0295), (0.0380, 0.0178)], "chrome", seg=56),
                      lathe([(0.0045, 0.0485), (0.0045, 0.0555), (0.0085, 0.0570), (0.0090, 0.0600), (0.0060, 0.0625), (0, 0.0632)], "brass", seg=28)], 1.6)

    # The register, lying open. Origin at the middle of its foot, the reader at -Z. The written sheets are laid on it in the game.
    hw, hd = 0.225, 0.158
    b = []
    for s in (-1, 1):
        b.append(box((hw + 0.008, 0.004, hd * 2 + 0.016), (s * (hw / 2 + 0.006), 0.002, 0), "leather", 0.0012, 1))
        prof = [(0.004, 0.006), (0.010, 0.0175), (0.030, 0.0235), (0.075, 0.0245), (0.140, 0.0210), (0.200, 0.0170), (hw - 0.003, 0.0150)]
        pts = curve([(x, y, 0) for x, y in prof], 5)
        bm = bmesh.new()
        rows = []
        for z in (-hd, hd):
            rows.append(([bm.verts.new(U(s * x, y, z)) for x, y, _ in pts], [bm.verts.new(U(s * x, 0.004, z)) for x, y, _ in pts]))
        n = len(pts)
        for i in range(n - 1):
            (t0, b0), (t1, b1) = rows
            bm.faces.new((t0[i], t0[i + 1], t1[i + 1], t1[i]))
            bm.faces.new((b0[i], t0[i], t0[i + 1], b0[i + 1])[::-1])
            bm.faces.new((b1[i], t1[i], t1[i + 1], b1[i + 1]))
        bm.faces.new((rows[0][0][-1], rows[1][0][-1], rows[1][1][-1], rows[0][1][-1]))
        b.append(finish("pages", bm, "paper", 60))
    b.append(tube([(0, 0.004, -hd - 0.006), (0, 0.004, hd + 0.006)], 0.0065, "leather", 12))
    for s in (-1, 1):
        for z in (-1, 1):
            b.append(outline([(s * (hw + 0.0155), z * (hd + 0.0090)), (s * (hw - 0.026), z * (hd + 0.0090)), (s * (hw + 0.0155), z * (hd - 0.034))], 0.0008, "brass", (0, 0.0040, 0), 0.0002))
    b.append(tube(curve([(0.02, 0.0255, -hd + 0.02), (0.018, 0.0250, -hd - 0.002), (0.016, 0.012, -hd - 0.012), (0.024, 0.0015, -hd - 0.04), (0.020, 0.0012, -hd - 0.075)], 6), 0.0022, "ribbon", 6, flat=0.25))
    join("Register", b, 1.3)

    # The key board: five across, three down. Back at z 0, centred.
    k = [box((0.92, 0.64, 0.016), (0, 0, 0.008), "wood", 0.002)]
    for s in (-1, 1):
        k.append(box((0.98, 0.034, 0.032), (0, s * 0.318, 0.016), "wood", 0.006, 3))
        k.append(box((0.034, 0.640, 0.032), (s * 0.473, 0, 0.016), "wood", 0.006, 3))
    for i in range(5):
        for j in range(3):
            x, y = -0.348 + i * 0.174, 0.205 - j * 0.195
            k.append(box((0.060, 0.026, 0.0016), (x, y + 0.040, 0.0168), "brass", 0.0005, 1))
            k.append(lathe([(0.0090, 0), (0.0090, 0.0016), (0.0040, 0.0028), (0, 0.0030)], "brass", (x, y, 0.0165), 18, "z"))
            k.append(tube(curve([(x, y, 0.017), (x, y, 0.030), (x, y - 0.004, 0.037), (x, y + 0.004, 0.044), (x, y + 0.013, 0.045)], 5), 0.0019, "brass", 8))
    join("KeyBoard", k, 1.0)

    # The desk lamp: a brass stem and a green glass trough.
    l = [lathe([(0, 0), (0.078, 0), (0.080, 0.004), (0.079, 0.012), (0.066, 0.019), (0.040, 0.025), (0.020, 0.034), (0.0130, 0.050), (0.0105, 0.085), (0.0130, 0.110), (0.0180, 0.118), (0.0130, 0.126), (0.0085, 0.150), (0.0075, 0.270), (0.0110, 0.292), (0.0060, 0.300), (0, 0.302)], "brass", seg=44),
         tube(curve([(0, 0.292, 0), (0, 0.330, -0.004), (0, 0.364, -0.014), (0, 0.372, 0.004)], 8), 0.0058, "brass", 14),
         tube(curve([(0.02, 0.004, -0.075), (0.02, 0.0045, -0.12), (0.07, 0.0045, -0.20), (0.03, 0.0045, -0.28)], 8), 0.0032, "rubber", 8),
         tube([(-0.118, 0.349, 0.004), (0.118, 0.349, 0.004)], 0.0040, "brass", 12),
         lathe([(0, 0.0), (0.0046, 0.0), (0.0050, -0.006), (0.0036, -0.010), (0, -0.011)], "brass", (0.052, 0.268, 0.004), 14)]
    l.append(tube([(0.052, 0.346, 0.004), (0.052, 0.266, 0.004)], 0.0010, "brass", 6))
    for s in (-1, 1):
        l.append(lathe([(0, 0.0), (0.0085, 0.0), (0.0085, s * 0.004), (0.0050, s * 0.010), (0, s * 0.011)], "brass", (s * 0.118, 0.349, 0.004), 18, "x"))
    join("BankerLamp", l, 1.2)
    bm = bmesh.new()
    arcs = []
    for x, w in ((-0.114, 0.94), (-0.110, 1.0), (0.110, 1.0), (0.114, 0.94)):
        arcs.append([bm.verts.new(U(x, 0.318 + math.sin(a) * 0.058 * w, 0.004 - math.cos(a) * 0.072 * w)) for a in [math.radians(-14 + 208 * i / 24) for i in range(25)]])
    for a, c in zip(arcs, arcs[1:]):
        for i in range(24):
            bm.faces.new((a[i], a[i + 1], c[i + 1], c[i]))
    for a in (arcs[0], arcs[-1]):
        bm.faces.new(a)
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for q in f.loops:
            q[uv].uv = (0.5 - q.vert.co.x * 2, q.vert.co.z * 2)
    join("BankerShade", [finish("shade", bm, "shade_glass", 50)])
    join("BankerBulb", [tube([(-0.060, 0.330, 0.004), (0.060, 0.330, 0.004)], 0.011, "glow", 14)])

    # The hall clock: case and hands; the dial is printed. Back at z 0, centred.
    c = [lathe([(0, 0.0), (0.176, 0.0), (0.188, 0.006), (0.192, 0.018), (0.190, 0.034), (0.180, 0.046), (0.168, 0.050), (0.162, 0.047), (0.160, 0.036), (0.158, 0.026), (0, 0.026)], "wood", seg=72, axis="z"),
         lathe([(0.1605, 0.040), (0.1640, 0.0485), (0.1600, 0.0525), (0.1560, 0.0485), (0.1560, 0.036)], "brass", seg=72, axis="z")]
    join("ClockCase", c, 1.1)
    join("ClockGlass", [lathe([(0, 0.0500), (0.06, 0.0492), (0.12, 0.0465), (0.157, 0.0430)], "glass", seg=56, axis="z")])
    for name, length, w0, w1, z in (("HandHour", 0.088, 0.0062, 0.0030, 0.0295), ("HandMinute", 0.134, 0.0048, 0.0020, 0.0325)):
        h = outline([(-w0 * 0.6, -0.026), (w0 * 0.6, -0.026), (w0, 0.0), (w0 * 0.7, length * 0.55), (w0 * 1.5, length * 0.66), (w1, length * 0.80), (0, length), (-w1, length * 0.80), (-w0 * 1.5, length * 0.66), (-w0 * 0.7, length * 0.55), (-w0, 0.0)], 0.0012, "iron", (0, z, 0), 0.0003)
        # Cut flat on the bench, then stood up against the dial.
        for v in h.data.vertices:
            x, y, t = -v.co.x, v.co.z, -v.co.y
            v.co = U(x, t, y)
        h.data.flip_normals()  # standing it up mirrored it
        join(name, [h, lathe([(0.0095, z), (0.0095, z + 0.0016), (0, z + 0.0020)], "iron", seg=24, axis="z")], 1.6)
    join("HandSecond", [box((0.0016, 0.165, 0.0008), (0, 0.052, 0.0352), "red_bakelite", 0), lathe([(0.0060, 0.0345), (0.0060, 0.0365), (0, 0.0372)], "brass", seg=20, axis="z")], 1.6)

    # The house loudspeaker: a wooden box with a cloth front. Back at z 0.
    s = [box((0.34, 0.25, 0.020), (0, 0, 0.010), "wood", 0.003)]
    for q in (-1, 1):
        s.append(box((0.34, 0.020, 0.135), (0, q * 0.115, 0.068), "wood", 0.005, 3))
        s.append(box((0.020, 0.214, 0.135), (q * 0.160, 0, 0.068), "wood", 0.005, 3))
        s.append(box((0.30, 0.012, 0.010), (0, q * 0.036, 0.127), "wood", 0.003, 2))
    s.append(box((0.300, 0.210, 0.006), (0, 0, 0.116), "speaker_cloth", 0.001))
    s.append(box((0.070, 0.020, 0.0016), (0, -0.115, 0.1358), "brass", 0.0005, 1))
    join("Speaker", s, 1.0)

    # A porcelain cartridge fuse, lying along X.
    join("Fuse", [lathe([(0, -0.030), (0.0105, -0.030), (0.0115, -0.026), (0.0125, 0.0), (0.0115, 0.026), (0.0105, 0.030), (0, 0.030)], "porcelain", (0, 0.013, 0), 28, "x"),
                  lathe([(0, -0.041), (0.0100, -0.041), (0.0112, -0.039), (0.0112, -0.024), (0, -0.024)], "brass", (0, 0.013, 0), 28, "x"),
                  lathe([(0, 0.024), (0.0112, 0.024), (0.0112, 0.039), (0.0100, 0.041), (0, 0.041)], "brass", (0, 0.013, 0), 28, "x"),
                  box((0.024, 0.0005, 0.011), (0, 0.0256, 0), "red_print", 0)], 2.2)

    # One bay of the front desk, 0.88 wide, its face at z 0, the clerk behind it at -Z.
    w, h = 0.88, 1.02
    d = [box((w, h, 0.028), (0, h / 2, -0.016), "desk_wood", 0)]
    for x in (-w / 2 + 0.045, w / 2 - 0.045):
        d.append(box((0.090, h - 0.10, 0.020), (x, h / 2 + 0.05, 0.006), "desk_wood", 0.003, 2))
    for y, t in ((0.155, 0.110), (0.700, 0.070), (h - 0.040, 0.080)):
        d.append(box((w - 0.18, t, 0.020), (0, y, 0.006), "desk_wood", 0.003, 2))
    for x in (-0.175, 0.175):
        d.append(panel(0.173, 0.2275, (x, 0.4375, -0.002), "desk_wood", 0.015))
    d.append(box((0.030, 0.455, 0.020), (0, 0.4375, 0.006), "desk_wood", 0.003, 2))
    d.append(panel(0.348, 0.1225, (0, 0.8575, -0.002), "desk_wood", 0.012))
    d.append(box((w, 0.100, 0.034), (0, 0.050, 0.013), "desk_wood", 0.002, 2))
    d.append(loft([(w / 2, 0.018, 0.001, 0.100), (w / 2, 0.016, 0.001, 0.106), (w / 2, 0.010, 0.001, 0.116), (w / 2, 0.006, 0.001, 0.118)], "desk_wood", "y", (0, 0, 0.012), n=1))
    d.append(tube([(-w / 2, 0.175, 0.095), (w / 2, 0.175, 0.095)], 0.016, "brass", 18, caps=False))
    d.append(lathe([(0.026, 0.016), (0.026, 0.022), (0.016, 0.030), (0.011, 0.040), (0.010, 0.078), (0.017, 0.086), (0.0175, 0.095)], "brass", (0, 0.175, 0), 24, "z"))
    join("CounterBay", d, 0.55)


def lift():
    """The goods lift: what is seen of it from a landing, and what it is like to stand in it."""
    OW, OH = 1.40, 2.12
    # One of the two panels that part. Face at z 0 towards the landing, centred on x, foot at y 0.
    w = 0.715
    p = [box((w, OH + 0.03, 0.030), (0, (OH + 0.03) / 2, -0.016), "green_paint", 0.002)]
    for i in range(5):
        p.append(loft([(0.030, 0.800, 0.026, 0.0), (0.027, 0.797, 0.024, 0.005), (0.021, 0.790, 0.020, 0.0075), (0.018, 0.786, 0.018, 0.0075)], "green_paint", "z", (-0.254 + i * 0.127, 1.215, 0), n=5))
    p.append(box((w - 0.03, 0.265, 0.0030), (0, 0.160, 0.0008), "steel", 0.001, 1))
    for x in (-0.320, 0, 0.320):
        for y in (0.052, 0.268):
            p.append(screw((x, y, 0.0022), "z", 0.0055))
    p.append(box((0.018, OH, 0.044), (w / 2 - 0.009, OH / 2 + 0.01, -0.012), "rubber", 0.004, 2))
    join("LiftPanelDoor", p, 0.62)
    # The surround, with the arc the arrow runs on. Opening centred, wall face at z 0.
    f = []
    for s in (-1, 1):
        f.append(box((0.085, OH + 0.085, 0.034), (s * (OW / 2 + 0.0425), (OH + 0.085) / 2, 0.012), "iron", 0.005, 2))
        for i in range(6):
            f.append(screw((s * (OW / 2 + 0.0425), 0.12 + i * 0.395, 0.029), "z", 0.0085, "iron"))
    f.append(box((OW + 0.17, 0.095, 0.034), (0, OH + 0.0475, 0.012), "iron", 0.005, 2))
    f.append(box((OW, 0.020, 0.16), (0, 0.004, -0.06), "steel", 0.003))
    cy = OH + 0.170
    arc = [(math.cos(a) * 0.215, math.sin(a) * 0.215) for a in [math.pi * i / 28 for i in range(29)]]
    plate = outline([(-0.235, -0.045)] + [(0.235, -0.045)] + [(x * 1.093, y * 1.093) for x, y in arc], 0.012, "brass", (0, 0, 0), 0.002)
    for v in plate.data.vertices:
        x, t, y = -v.co.x, v.co.z, -v.co.y
        v.co = U(x, y + cy, t)
    plate.data.flip_normals()  # standing it up mirrored it: unflipped, its face is culled and its back fights the wall
    f.append(plate)
    f.append(tube([(x, y + cy, 0.014) for x, y in arc], 0.0045, "steel", 8))
    for i in range(3):
        a = math.radians(150 - i * 60)
        f.append(lathe([(0.0240, 0.012), (0.0240, 0.0145), (0.0215, 0.0155), (0, 0.0155)], "enamel", (math.cos(a) * 0.168, cy + math.sin(a) * 0.168, 0), 26, "z"))
    f.append(lathe([(0.018, 0.012), (0.018, 0.017), (0.010, 0.021), (0, 0.022)], "steel", (0, cy, 0), 24, "z"))
    join("LiftFrame", f, 0.9)
    n = outline([(-0.0065, -0.030), (0.0065, -0.030), (0.0050, 0.085), (0.0125, 0.085), (0, 0.128), (-0.0125, 0.085), (-0.0050, 0.085)], 0.0016, "red_bakelite", (0, 0, 0), 0.0004)
    for v in n.data.vertices:
        x, t, y = -v.co.x, v.co.z, -v.co.y
        v.co = U(x, y, t + 0.019)
    n.data.flip_normals()
    join("LiftNeedle", [n], 1.4)

    # The cabin, seen from inside. Door side is +Z at z 0; floor at y 0; runs back to z -1.62.
    hw, deep, tall = 0.86, 1.62, 2.22
    c = [box((hw * 2, 0.030, deep), (0, -0.015, -deep / 2), "iron", 0)]
    bm = bmesh.new()
    st = 0.048
    for i in range(int(hw * 2 / st) - 1):
        for j in range(int(deep / st) - 1):
            x, z = -hw + st * (i + 1), -deep + st * (j + 1)
            ux, uz = (0.019, 0.0050) if (i + j) % 2 else (0.0050, 0.019)
            vs = [bm.verts.new(U(x + ux, 0, z)), bm.verts.new(U(x, 0, z + uz)), bm.verts.new(U(x - ux, 0, z)), bm.verts.new(U(x, 0, z - uz))]
            vt = [bm.verts.new(U(x + ux * .5, 0.0026, z)), bm.verts.new(U(x, 0.0026, z + uz * .5)), bm.verts.new(U(x - ux * .5, 0.0026, z)), bm.verts.new(U(x, 0.0026, z - uz * .5))]
            bm.faces.new(vt)
            for q in range(4):
                bm.faces.new((vs[q], vs[(q + 1) % 4], vt[(q + 1) % 4], vt[q]))
    c.append(finish("tread", bm, "iron", 70))
    def sheet(x0, x1, axis, at):
        """Riveted steel to shoulder height, painted board above it."""
        n_ = max(1, round((x1 - x0) / 0.56))
        for i in range(n_):
            a, b_ = x0 + (x1 - x0) * i / n_, x0 + (x1 - x0) * (i + 1) / n_
            mid, ww = (a + b_) / 2, b_ - a - 0.006
            for y0, y1, mat in ((0.02, 1.02, "steel"), (1.06, tall - 0.01, "green_paint")):
                size = (ww, y1 - y0, 0.014) if axis == "x" else (0.014, y1 - y0, ww)
                pos = (mid, (y0 + y1) / 2, at) if axis == "x" else (at, (y0 + y1) / 2, mid)
                c.append(box(size, pos, mat, 0.003, 2))
            for y in (0.06, 0.54, 0.98):
                for e in (a + 0.030, b_ - 0.030):
                    inward = 1 if (axis == "x" or at < 0) else -1
                    pos = (e, y, at + 0.007) if axis == "x" else (at + inward * 0.007, y, e)
                    r_ = [(0.0075, 0), (0.0070, inward * 0.0022), (0.0040, inward * 0.0040), (0, inward * 0.0044)]
                    c.append(lathe(r_, "steel", pos, 10, "z" if axis == "x" else "x"))
        size, pos = ((x1 - x0, 0.048, 0.030), ((x0 + x1) / 2, 1.04, at)) if axis == "x" else ((0.030, 0.048, x1 - x0), (at, 1.04, (x0 + x1) / 2))
        c.append(box(size, pos, "iron", 0.004, 2))
    sheet(-hw, hw, "x", -deep)
    sheet(-deep, 0.0, "z", -hw)
    sheet(-deep, 0.0, "z", hw)
    for s in (-1, 1):
        # The two posts beside the opening.
        c.append(box((hw - OW / 2 + 0.01, tall, 0.030), (s * (hw + OW / 2) / 2, tall / 2, -0.012), "green_paint", 0.003, 2))
        x = s * (hw - 0.060)
        c.append(tube([(x, 0.90, -deep + 0.14), (x, 0.90, -0.16)], 0.0145, "steel", 14))
        for z in (-deep + 0.22, -0.24):
            c.append(tube([(x, 0.90, z), (s * (hw - 0.006), 0.90, z)], 0.0085, "steel", 10))
    c.append(box((OW + 0.02, tall - OH, 0.030), (0, (tall + OH) / 2, -0.012), "green_paint", 0.003, 2))
    roof = box((hw * 2, 0.020, deep), (0, tall + 0.010, -deep / 2), "iron", 0)
    c.append(roof)
    for i in range(9):
        c.append(box((0.016, 0.026, 0.62), (-0.24 + i * 0.06, tall - 0.013, -deep / 2), "iron", 0.002, 1))
    for s in (-1, 1):
        c.append(box((0.56, 0.030, 0.020), (0, tall - 0.014, -deep / 2 + s * 0.31), "iron", 0.002, 1))
    join("LiftCab", c, 0.42)
    join("LiftTube", [tube([(-0.17, tall - 0.005, -deep / 2 + 0.06), (0.17, tall - 0.005, -deep / 2 + 0.06)], 0.018, "glow", 12)])
    # The plate with three buttons, on a side wall; face towards +Z.
    b = [box((0.145, 0.420, 0.012), (0, 0, 0.006), "brass", 0.004, 2)]
    for x in (-0.058, 0.058):
        for y in (-0.195, 0.195):
            b.append(screw((x, y, 0.012), "z", 0.0048, "brass"))
    for i in range(3):
        b.append(lathe([(0.029, 0), (0.029, 0.005), (0.025, 0.008), (0.022, 0.007), (0.022, 0.002)], "chrome", (-0.020, 0.115 - i * 0.115, 0.012), 30, "z"))
        b.append(box((0.034, 0.034, 0.0014), (0.041, 0.115 - i * 0.115, 0.0125), "enamel", 0.0005, 1))
    join("CabPlate", b, 1.4)
    join("CabButton", [lathe([(0.0205, 0.0), (0.0205, 0.009), (0.0185, 0.0125), (0.0100, 0.0145), (0, 0.0150)], "bakelite", seg=28, axis="z")], 1.6)


# ------------------------------------------------------------------ bake and write

PLATES = [("002", "002"), ("005", "005"), ("006", "006"), ("008", "008"), ("009", "009"), ("Dorm", "员工宿舍"), ("Stairs", "楼梯间"), ("Pantry", "备餐间"), ("Linen", "布草间"), ("Archive", "档案室"),
          ("Dining", "餐厅"), ("Treatment", "疗程室"), ("Tools", "工具间"), ("Power", "配电室"), ("Stores", "储藏室"), ("Reception", "前台"), ("BackOffice", "办公室"), ("Office", "管家办公室")]


def scooped(hx, hy, r, d, n=8):
    """A plate with its corners scooped out, drawn in by d all round; the scoops keep their centres."""
    R, pts = r + d, []
    a0 = math.asin(d / R)
    for sx, sy, rev in ((1, 1, False), (-1, 1, True), (-1, -1, False), (1, -1, True)):
        arc = []
        for k in range(n + 1):
            a = a0 + (math.pi / 2 - 2 * a0) * k / n
            arc.append((sx * (hx - math.sin(a) * R), sy * (hy - math.cos(a) * R)))
        # Anticlockwise: in along the right-hand scoop, across the top, out along the left one.
        pts += arc[::-1] if rev else arc
    return pts


def fronted(ob):
    """An open shell has no inside to tell its normals by: turn it so that most of it looks off the door."""
    if sum(p.normal.y * p.area for p in ob.data.polygons) > 0:
        ob.data.flip_normals()
    return ob


def ring(hx, hy, r, steps, mat, fill=False):
    """Steps of (drawn in by, height off the door) round such a plate, joined in order."""
    bm = bmesh.new()
    rings = [[bm.verts.new(U(x, y, z)) for x, y in scooped(hx, hy, r, d)] for d, z in steps]
    for a, b in zip(rings, rings[1:]):
        for i in range(len(a)):
            j = (i + 1) % len(a)
            bm.faces.new((a[i], a[j], b[j], b[i]))
    if fill:
        bm.faces.new(rings[-1])
    return fronted(finish("part", bm, mat, 45))


def letters(text, wide, tall, spacing, z0, z1, mat, fat):
    """Raised letters, from a real typeface. Serif hairlines are too thin to cast, so they are fattened a little.
    Sized to fit: so tall, or so wide, whichever is reached first."""
    font = bpy.data.fonts.load(os.path.join(HERE, "..", "..", "Assets", "ThirdParty", "Fonts", "SourceHanSerifCN-Regular.otf"), check_existing=True)
    cu = bpy.data.curves.new("text", "FONT")
    cu.body, cu.font, cu.size, cu.space_character = text, font, 1.0, spacing
    cu.align_x = "CENTER"
    probe = bpy.data.objects.new("probe", cu)
    bpy.context.collection.objects.link(probe)
    bpy.context.view_layer.update()
    cu.size = min(wide / probe.dimensions.x, tall / probe.dimensions.y)
    bpy.data.objects.remove(probe)
    cu.resolution_u, cu.offset = 10 if text.isdigit() else 4, fat
    cu.bevel_depth, cu.bevel_resolution = 0.00035, 1
    cu.extrude = (z1 - z0) / 2 - cu.bevel_depth
    ob = bpy.data.objects.new("text", cu)
    bpy.context.collection.objects.link(ob)
    only(ob)
    bpy.ops.object.convert(target="MESH")
    ob = bpy.context.view_layer.objects.active
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bpy.data.objects.remove(ob)
    lo, hi = [f(v.co.y for v in bm.verts) for f in (min, max)]
    left, right = [f(v.co.x for v in bm.verts) for f in (min, max)]
    back = min(v.co.z for v in bm.verts)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v.co.z < back + 1e-5 for v in f.verts)], context="FACES")
    for v in bm.verts:
        x, y, z = v.co
        # As read from in front of the door, which looks along -Z.
        v.co = U(-(x - (left + right) / 2), y - (lo + hi) / 2, z + (z0 + z1) / 2)
    return fronted(finish("part", bm, mat, 35))


def doorplates():
    """Cast brass plates for the doors: a rolled rim, a sunk black field, the number standing up out of it. Door at z 0, centred."""
    for name, text in PLATES:
        digits = text.isdigit()
        hy = 0.047
        hx = 0.090 if digits else 0.030 + 0.0235 * len(text)
        r = 0.013
        parts = [ring(hx, hy, r, [(0, 0), (0, 0.0030), (0.0006, 0.0040), (0.0018, 0.0047), (0.0032, 0.0047), (0.0044, 0.0040), (0.0052, 0.0022)], "plate_brass"),
                 ring(hx, hy, r, [(0.0052, 0.0022), (0.0086, 0.0020)], "plate_field"),
                 ring(hx, hy, r, [(0.0086, 0.0018), (0.0088, 0.0028), (0.0094, 0.0031), (0.0100, 0.0028), (0.0102, 0.0018)], "plate_brass"),
                 ring(hx, hy, r, [(0.0102, 0.0020), (0.0125, 0.0020)], "plate_field", True),
                 letters(text, 0.112 if digits else 0.0455 * len(text) - 0.009, 0.046 if digits else 0.040, 1.06 if digits else 1.16, 0.0016, 0.0046, "plate_brass", 0.0007 if digits else 0.0004)]
        for s in (1, -1):
            at = (s * (hx - 0.0185), 0, 0.0019)
            head = lathe([(0.0046, 0), (0.0046, 0.0006), (0.0038, 0.0016), (0.0020, 0.0022), (0, 0.0023)], "plate_brass", at, 18, "z")
            slot = box((0.0011, 0.0110, 0.0020), (at[0], 0, at[2] + 0.0022), "plate_field", 0, rot=("z", 24 * s + hash_(name) * 60))
            parts.append(cut(head, slot))
        join("Plate_" + name, parts, 1.0)


def hash_(s):
    return (sum(ord(c) * (i + 3) for i, c in enumerate(s)) % 97) / 97.0


def baked_objects():
    names = {m.m.name for m in ALL.values()}
    return [o for o in bpy.data.objects if o.type == "MESH" and any(s.material and s.material.name in names for s in o.material_slots)]


def bake(set_name, res):
    obs = baked_objects()
    if not obs:
        return
    for o in obs:
        while o.data.uv_layers:
            o.data.uv_layers.remove(o.data.uv_layers[0])
        o.data.uv_layers.new(name="UVMap")
    only(*obs)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.0, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    # smart_project packs each selection together; bring every object back to one texel density, times its own factor.
    for o in obs:
        uv = np.empty(len(o.data.loops) * 2, np.float32)
        o.data.uv_layers[0].data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
        a3 = sum(p.area for p in o.data.polygons)
        a2 = 0.0
        for p in o.data.polygons:
            q = uv[p.loop_start:p.loop_start + p.loop_total]
            a2 += 0.5 * abs(np.dot(q[:, 0], np.roll(q[:, 1], 1)) - np.dot(q[:, 1], np.roll(q[:, 0], 1)))
        uv *= math.sqrt(a3 / max(a2, 1e-12)) * o.get("density", 1.0)
        o.data.uv_layers[0].data.foreach_set("uv", uv.ravel())
    only(*obs)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method="FRACTION", margin=2.5 / res, shape_method="AABB" if set_name in ("fittings", "lift", "frontdoor", "doorplates", "porch", "facade", "yard") else "CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")

    # Bake from copies standing apart, so that a cup does not darken its saucer for ever.
    copies = []
    # Far enough apart for the widest of them: a flight of steps is not a cup.
    gap = max(4.0, max(max(o.dimensions) for o in obs) * 1.6)
    for i, o in enumerate(obs):
        c = o.copy()
        c.data = o.data.copy()
        c.location.x += i * gap
        bpy.context.collection.objects.link(c)
        copies.append(c)
    for o in bpy.data.objects:
        o.hide_render = o not in copies
    bpy.context.view_layer.update()
    only(*copies)
    bpy.ops.object.transform_apply(location=True, rotation=False, scale=False)
    bpy.ops.object.join()
    one = bpy.context.view_layer.objects.active
    out = {}
    for what in ("base", "orm", "normal"):
        img = bpy.data.images.new(set_name + "_" + what, res, res, alpha=False, float_buffer=False)
        img.colorspace_settings.name = "sRGB" if what == "base" else "Non-Color"
        for m in ALL.values():
            m.aim(what, img)
        only(one)
        bpy.context.scene.cycles.samples = {"base": 48, "orm": 64, "normal": 24}[what]
        bpy.ops.object.bake(type="NORMAL" if what == "normal" else "EMIT", margin=6, use_clear=True, normal_space="TANGENT")
        px = np.empty(res * res * 4, np.float32)
        img.pixels.foreach_get(px)
        out[what] = px.reshape(res, res, 4)
        if what != "orm":
            save(img, os.path.join(OUT, set_name, "%s_%s.%s" % (set_name, what, "jpg" if what == "base" else "png")))
    o = out["orm"]
    # The house has no reflection probes: a polished metal would mirror nothing and go black.
    # So metal keeps some of its own colour and a broader shine.
    metal, smooth = o[..., 2], 1.0 - o[..., 1]
    smooth = smooth * (1 - metal) + np.minimum(smooth, 0.60) * metal
    mask = np.dstack([metal * 0.8, o[..., 0], np.zeros_like(metal), smooth])
    img = bpy.data.images.new(set_name + "_mask", res, res, alpha=True)
    img.colorspace_settings.name = "Non-Color"
    img.alpha_mode = "CHANNEL_PACKED"
    img.pixels.foreach_set(mask.astype(np.float32).ravel())
    save(img, os.path.join(OUT, set_name, set_name + "_mask.png"))
    bpy.data.objects.remove(one)

    atlas = plain("baked")
    names = {m.m.name for m in ALL.values()}
    for ob in obs:
        assert all(s.material.name in names for s in ob.material_slots), ob.name + " mixes baked and game materials"
        ob.data.materials.clear()
        ob.data.materials.append(atlas)
        for p in ob.data.polygons:
            p.material_index = 0


def save(img, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    img.filepath_raw = path
    img.file_format = "JPEG" if path.endswith(".jpg") else "PNG"
    if path.endswith(".jpg"):
        img.save(filepath=path, quality=92)
    else:
        img.save()


def write(set_name):
    obs = [o for o in bpy.data.objects if o.type == "MESH"]
    total = 0
    for o in obs:
        t = sum(len(p.vertices) - 2 for p in o.data.polygons)
        total += t
        d = o.dimensions
        print("    %-16s %6d tris  %.3f x %.3f x %.3f" % (o.name, t, d.x, d.z, d.y))
    print("  %s: %d meshes, %d tris" % (set_name, len(obs), total))
    only(*obs)
    path = os.path.join(OUT, set_name, set_name + ".fbx")
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
                             mesh_smooth_type="OFF", use_tspace=False, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")


# ------------------------------------------------------------------ out of doors

def prism(profile, a, b, mat, along="x", smooth=30.0, name="part"):
    """An outline run straight along X (given as (z, y) pairs) or along Z (given as (x, y) pairs)."""
    bm = bmesh.new()
    at = (lambda t, p: U(t, p[1], p[0])) if along == "x" else (lambda t, p: U(p[0], p[1], t))
    lo = [bm.verts.new(at(a, p)) for p in profile]
    hi = [bm.verts.new(at(b, p)) for p in profile]
    n = len(profile)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bm.faces.new(lo)
    bm.faces.new(hi[::-1])
    return finish(name, bm, mat, smooth)


def shift(ob, by):
    d = U(*by)
    for v in ob.data.vertices:
        v.co += d
    return ob


def ball(r, at, mat, seg=28):
    n = 12
    return lathe([(math.sin(math.pi * i / n) * r, -math.cos(math.pi * i / n) * r) for i in range(n + 1)], mat, at, seg)


def square(steps, mat, at=(0, 0, 0), caps=(True, True), n=1, r=0.004):
    """Squares (half side, height) one on another: a pier, its cap, or the corner of a moulding."""
    return loft([(h, h, r, y) for h, y in steps], mat, "y", at, caps=caps, n=n, smooth=32)


# What a cornice, a band and a plinth are in section: (how far out of the wall, how high), from the foot up.
CORNICE = [(0.0, 0.0), (0.045, 0.0), (0.045, 0.055), (0.085, 0.095), (0.085, 0.185), (0.125, 0.205), (0.215, 0.235), (0.285, 0.290), (0.315, 0.300), (0.315, 0.395), (0.350, 0.412), (0.378, 0.452), (0.385, 0.500), (0.0, 0.500)]
BAND = [(0.0, 0.0), (0.030, 0.0), (0.048, 0.030), (0.048, 0.150), (0.075, 0.172), (0.075, 0.232), (0.0, 0.250)]
PLINTH = [(0.0, 0.0), (0.075, 0.0), (0.075, 0.640), (0.045, 0.700), (0.045, 0.730), (0.0, 0.750)]
COPING = [(-0.235, 0.0), (0.235, 0.0), (0.235, 0.045), (0.215, 0.050), (0.215, 0.062), (0.0, 0.112), (-0.215, 0.062), (-0.215, 0.050), (-0.235, 0.045)]


def blind(w, h, pitch, mat="green_paint"):
    """A rolling steel blind let down: its head at y 0, hanging to -h, the street side towards +Z. It is seen from the room as well."""
    n = int(round((h - 0.07) / pitch))
    pitch = (h - 0.07) / n
    prof = [(0.000, 0.0030), (0.12, 0.0105), (0.36, 0.0140), (0.64, 0.0140), (0.88, 0.0105), (0.95, 0.0030), (1.0, 0.0030)]
    out = []
    for street in (True, False):
        bm = bmesh.new()
        prev = None
        for i in range(n):
            for t, z in prof[:-1] if i < n - 1 else prof:
                y = -(i + t) * pitch
                cur = [bm.verts.new(U(x, y, z if street else z - 0.0016)) for x in (-w / 2, w / 2)]
                if prev:
                    bm.faces.new((prev[0], prev[1], cur[1], cur[0]))
                prev = cur
        slats = finish("slats", bm, mat, 34)
        # An open sheet has no inside to tell its normals by.
        if (sum(p.normal.y * p.area for p in slats.data.polygons) > 0) == street:
            slats.data.flip_normals()
        out.append(slats)
    out.append(box((w, 0.07, 0.030), (0, -h + 0.035, 0.006), "steel", 0.006))
    return out


def porch():
    """The way in from the drive: four steps between two cheeks, a roof on two piers, the door's stone surround."""
    G = -0.60  # the drive, below the threshold
    # ---- steps. Origin: the middle of the threshold on the wall's face. The landing is y 0; +Z is down the steps.
    W, LAND, GO, RISE = 4.40, 2.00, 0.34, 0.15
    s = [box((W, -G - 0.05, LAND), (0, (G - 0.05) / 2, LAND / 2), "granite", 0.006, 1),
         box((W + 0.02, 0.055, LAND + 0.03), (0, -0.0275, LAND / 2 + 0.015), "granite", 0.014, 3)]
    for k in range(1, 4):
        top = -RISE * k
        z0 = LAND + GO * (k - 1)
        s.append(box((W, top - G - 0.05, GO), (0, (G + top - 0.05) / 2, z0 + GO / 2), "granite", 0.004, 1))
        s.append(box((W + 0.02, 0.055, GO + 0.03), (0, top - 0.0275, z0 + GO / 2 + 0.015), "granite", 0.014, 3))
    # A brass strip let into each nosing, worn through in the middle.
    for k in range(0, 4):
        s.append(box((W - 0.5, 0.004, 0.035), (0, -RISE * k + 0.001, LAND + GO * (k - 1) + GO - 0.045 if k else LAND - 0.045), "brass", 0.001, 1))
    for d in (-1, 1):
        x = d * (W / 2 + 0.17)
        cheek = [(0.0, G), (3.16, G), (3.16, -0.14), (2.12, 0.36), (0.0, 0.36)]
        s.append(prism([(z, y) for z, y in cheek], x - 0.15, x + 0.15, "render", smooth=20))
        s.append(box((0.38, 0.06, 2.20), (x, 0.39, 1.08), "granite", 0.012, 2))
        slope = math.degrees(math.atan2(0.50, 1.04))
        s.append(box((0.38, 0.06, 1.20), (x, 0.39 - 0.25 + 0.012, 2.12 + 0.52), "granite", 0.012, 2, rot=("x", -slope)))
        # The pedestal the cheek runs down into, with a stone ball on it.
        s.append(square([(0.30, G), (0.30, G + 0.10), (0.27, G + 0.13), (0.27, 0.10), (0.30, 0.13), (0.33, 0.16), (0.33, 0.21), (0.29, 0.24), (0.10, 0.27), (0.085, 0.31)], "granite", (x, 0, 3.44), n=2, r=0.01))
        s.append(ball(0.185, (x, 0.31 + 0.170, 3.44), "granite"))
    join("PorchSteps", s, 1.0)

    # ---- a pier. Origin: the middle of its foot.
    def pier(deep):
        k = deep / 0.46
        loops = [(0.29, 0.00), (0.29, 0.26), (0.275, 0.285), (0.245, 0.30), (0.245, 0.33), (0.23, 0.345), (0.23, 2.52), (0.245, 2.535), (0.245, 2.585), (0.23, 2.60), (0.23, 2.66),
                 (0.25, 2.69), (0.285, 2.73), (0.31, 2.74), (0.31, 2.82), (0.325, 2.835), (0.325, 2.90)]
        body = loft([(h, h * k, 0.012, y) for h, y in loops], "render", "y", n=2, smooth=32)
        parts = [body]
        # A sunk field in each face that shows.
        faces = [(0, 1), (0, -1), (1, 0), (-1, 0)] if deep > 0.4 else [(0, 1)]
        for fx, fz in faces:
            if fz:
                parts.append(box((0.30, 1.86, 0.012), (0, 1.43, fz * (0.23 * k + 0.004)), "render", 0.005, 1))
            else:
                parts.append(box((0.012, 1.86, 0.30 * k), (fx * 0.234, 1.43, 0), "render", 0.005, 1))
        return parts
    join("PorchPier", pier(0.46), 1.0)
    join("PorchPilaster", [shift(p, (0, 0, 0.115)) for p in pier(0.23)], 0.9)

    # ---- the roof they carry. Origin: on the wall's face, at its underside.
    HX, HZ = 2.34, 1.17
    c = [loft([(HX, HZ, 0.01, 0.0), (HX, HZ, 0.01, 0.30), (HX + 0.02, HZ + 0.02, 0.01, 0.32), (HX + 0.02, HZ + 0.02, 0.01, 0.345), (HX + 0.05, HZ + 0.05, 0.012, 0.385), (HX + 0.05, HZ + 0.05, 0.012, 0.455),
               (HX + 0.085, HZ + 0.085, 0.014, 0.475), (HX + 0.16, HZ + 0.16, 0.016, 0.50), (HX + 0.215, HZ + 0.215, 0.018, 0.545), (HX + 0.235, HZ + 0.235, 0.018, 0.555), (HX + 0.235, HZ + 0.235, 0.018, 0.645),
               (HX + 0.27, HZ + 0.27, 0.02, 0.665), (HX + 0.29, HZ + 0.29, 0.02, 0.71), (HX + 0.29, HZ + 0.29, 0.02, 0.735), (HX + 0.05, HZ + 0.05, 0.02, 0.80), (HX - 0.5, HZ - 0.5, 0.02, 0.83)], "render", "y", (0, 0, HZ), n=2, smooth=28)]
    # Blocks under the shelf, all the way round the three sides that show.
    x = -HX - 0.02
    while x < HX + 0.03:
        c.append(box((0.07, 0.065, 0.055), (x, 0.42, HZ * 2 + 0.078), "render", 0.006, 1))
        x += 0.142
    z = 0.10
    while z < HZ * 2 + 0.03:
        for d in (-1, 1):
            c.append(box((0.055, 0.065, 0.07), (d * (HX + 0.078), 0.42, z), "render", 0.006, 1))
        z += 0.142
    # The soffit: three bays between beams.
    c.append(box((HX * 2 - 0.5, 0.012, HZ * 2 - 0.42), (0, 0.008, HZ + 0.02), "render", 0.004, 1))
    for xb in (-0.78, 0.78):
        c.append(box((0.14, 0.085, HZ * 2 - 0.30), (xb, -0.040, HZ + 0.02), "render", 0.012, 2))
    # The name of the place, in metal letters on the front.
    name = letters("谷口静养楼", 2.35, 0.20, 1.5, 0.0, 0.022, "brass", 0.004)
    c.append(shift(name, (0, 0.152, HZ * 2 + 0.006)))
    join("PorchCanopy", c, 0.85)

    # ---- the door's surround. Origin: the middle of the threshold, on the wall's face. Opening 2.00 by 2.36.
    d = []
    for sx in (-1, 1):
        x = sx * 1.235
        d.append(loft([(0.185, 0.075, 0.008, 0.0), (0.185, 0.075, 0.008, 0.24), (0.165, 0.062, 0.008, 0.27), (0.165, 0.062, 0.008, 2.36), (0.185, 0.075, 0.008, 2.39), (0.185, 0.075, 0.008, 2.47)], "render", "y", (x, 0, 0.075), n=2, smooth=30))
        d.append(box((0.19, 1.62, 0.012), (x, 1.33, 0.137 + 0.004), "render", 0.005, 1))
    hood = [(0.0, 2.47), (0.15, 2.47), (0.15, 2.70), (0.175, 2.72), (0.175, 2.755), (0.235, 2.80), (0.265, 2.81), (0.265, 2.885), (0.29, 2.90), (0.29, 2.93), (0.0, 2.99)]
    d.append(prism(hood, -1.46, 1.46, "render", smooth=25))
    d.append(box((2.48, 0.012, 0.012), (0, 2.585, 0.150 + 0.004), "render", 0.004, 1))
    # The lining of the opening itself, and a keystone.
    for sx in (-1, 1):
        d.append(box((0.05, 2.36, 0.16), (sx * 1.025, 1.18, 0.06), "render", 0.008, 1))
    d.append(box((2.10, 0.11, 0.16), (0, 2.415, 0.06), "render", 0.008, 1))
    d.append(loft([(0.075, 0.09, 0.006, 2.42), (0.115, 0.115, 0.006, 2.78)], "render", "y", (0, 0, 0.10), n=1, smooth=20))
    join("DoorSurround", d, 1.0)


def facade():
    """What the walls of the house are dressed with, by the piece: window surrounds and their steel blinds, cornice, band, plinth, rainwater pipe."""
    # ---- a window. Origin: the middle of its sill line on the wall's face. Opening 1.10 by 1.35.
    w = []
    sill = [(0.0, -0.105), (0.115, -0.105), (0.115, -0.085), (0.135, -0.085), (0.135, -0.105), (0.175, -0.105), (0.175, -0.035), (0.150, 0.000), (0.0, 0.022)]
    w.append(prism(sill, -0.74, 0.74, "render", smooth=25))
    for sx in (-1, 1):
        w.append(loft([(0.070, 0.036, 0.006, 0.0), (0.070, 0.036, 0.006, 1.35)], "render", "y", (sx * 0.665, 0, 0.036), caps=(False, False), n=1, smooth=20))
        w.append(box((0.035, 1.35, 0.045), (sx * 0.5725, 0.675, 0.0225), "green_paint", 0.004, 1))
    # The steel box the blind is rolled up in, and the stone label over it.
    w.append(box((1.36, 0.215, 0.165), (0, 1.4575, 0.0825), "green_paint", 0.010, 2))
    for sx in (-1, 1):
        w.append(box((0.018, 0.235, 0.180), (sx * 0.689, 1.4575, 0.086), "green_paint", 0.004, 1))
        for y in (1.39, 1.525):
            w.append(screw((sx * 0.55, y, 0.165), "z", 0.008, "iron"))
    w.append(screw((0, 1.39, 0.165), "z", 0.008, "iron"))
    w.append(screw((0, 1.525, 0.165), "z", 0.008, "iron"))
    label = [(0.0, 1.565), (0.19, 1.565), (0.19, 1.600), (0.225, 1.630), (0.225, 1.672), (0.0, 1.715)]
    w.append(prism(label, -0.81, 0.81, "render", smooth=25))
    for sx in (-1, 1):
        w.append(box((0.10, 0.20, 0.20), (sx * 0.76, 1.47, 0.095), "render", 0.012, 2))
    join("WindowSurround", w, 1.0)
    join("WindowBlind", blind(1.10, 1.37, 0.066), 0.9)

    # ---- mouldings, 1.2 m at a time, and the corner each turns on. Origin: on the wall's face, at the moulding's foot.
    def run(name, section, extra=None, density=1.0):
        parts = [prism(section, -0.6, 0.6, "render", smooth=28)] + (extra or [])
        join(name + "Run", parts, density)
        out = max(z for z, _ in section)
        join(name + "Corner", [square([(max(z, 0.002), y) for z, y in section if z > 0 or y in (section[0][1], section[-1][1])], "render", n=1)], density)

    dentils = [box((0.065, 0.075, 0.05), (-0.54 + i * 0.12, 0.142, 0.110), "render", 0.005, 1) for i in range(10)]
    run("Cornice", CORNICE, dentils)
    run("Band", BAND)
    # Laid in two stones to the length: a joint in the middle, and half of one at either end.
    base = prism(PLINTH, -0.6, 0.6, "granite", smooth=25)
    for x in (-0.6, 0.0, 0.6):
        base = cut(base, box((0.016, 0.66, 0.024), (x, 0.31, 0.075), "granite", 0), 0.0)
    join("PlinthRun", [base], 0.9)
    join("PlinthCorner", [square([(max(z, 0.002), y) for z, y in PLINTH], "granite", n=1)], 0.9)
    join("CopingRun", [prism([(z, y) for z, y in COPING], -0.6, 0.6, "granite", smooth=25)], 0.9)

    # ---- the rainwater pipe, eaves to ground. Origin: on the wall's face, at the level of the hall floor.
    p = [tube([(0, 6.30, 0.095), (0, -0.42, 0.095), (0, -0.50, 0.115), (0, -0.55, 0.20)], 0.052, "zinc", 14, caps=True)]
    p.append(loft([(0.07, 0.055, 0.01, 6.28), (0.15, 0.095, 0.012, 6.46), (0.15, 0.095, 0.012, 6.56), (0.165, 0.105, 0.012, 6.575), (0.165, 0.105, 0.012, 6.60)], "zinc", "y", (0, 0, 0.105), caps=(True, True), n=2, smooth=28))
    for y in (-0.30, 1.30, 2.90, 4.50, 6.05):
        p.append(tube([(math.sin(a) * 0.058, y, 0.095 + math.cos(a) * 0.058) for a in [TAU * i / 16 for i in range(16)]], 0.007, "zinc", 6, closed=True))
        p.append(box((0.20, 0.035, 0.008), (0, y, 0.004), "iron", 0.002, 1))
        for sx in (-1, 1):
            p.append(box((0.008, 0.035, 0.095), (sx * 0.058, y, 0.048), "iron", 0.002, 1))
            p.append(screw((sx * 0.085, y, 0.008), "z", 0.007, "iron"))
    join("Downpipe", p, 0.8)


def yard():
    """What stands in front of the house: the gate's piers, the wall and its railings, the round bed and the pole in it, the board with the name on."""
    # ---- a gate pier. Origin: the middle of its foot.
    g = [square([(0.44, 0.0), (0.44, 0.30), (0.41, 0.335), (0.375, 0.36)], "granite", n=2, r=0.012)]
    y = 0.36
    for i in range(6):
        g.append(square([(0.362, y + 0.012), (0.372, y + 0.030), (0.372, y + 0.372), (0.362, y + 0.390)], "render", n=2, r=0.012))
        g.append(square([(0.350, y), (0.350, y + 0.402)], "render", caps=(False, False), n=1))
        y += 0.402
    g.append(square([(0.36, y), (0.36, y + 0.05), (0.40, y + 0.09), (0.455, y + 0.12), (0.48, y + 0.13), (0.48, y + 0.21), (0.50, y + 0.225), (0.50, y + 0.26), (0.34, y + 0.34), (0.11, y + 0.43), (0.095, y + 0.50)], "granite", n=2, r=0.012))
    g.append(ball(0.20, (0, y + 0.50 + 0.185, 0), "granite"))
    join("GatePier", g, 1.0)

    # ---- the wall, 2.4 m at a time: low and rendered, iron above. Origin: the middle of its foot. And the post between lengths.
    L = 2.40
    wl = [box((L, 0.80, 0.34), (0, 0.40, 0), "render", 0.006, 1), prism([(z, y + 0.14) for z, y in [(-0.20, 0.0), (0.20, 0.0), (0.20, 0.03), (0.17, 0.06), (-0.17, 0.06), (-0.20, 0.03)]], -L / 2, L / 2, "granite", smooth=25),
          shift(prism([(z, y) for z, y in COPING], -L / 2, L / 2, "granite", smooth=25), (0, 0.80, 0))]
    for yb in (0.99, 1.92):
        wl.append(box((L, 0.045, 0.014), (0, yb, 0), "iron", 0.003, 1))
    n = 17
    for i in range(n):
        x = -L / 2 + (i + 0.5) * L / n
        tall = 2.16 if i % 2 == 0 else 2.06
        wl.append(tube([(x, 0.89, 0), (x, tall, 0)], 0.0095, "iron", 6, caps=False))
        wl.append(lathe([(0.0095, 0.0), (0.021, 0.022), (0.016, 0.060), (0.0, 0.135)], "iron", (x, tall, 0), 8))
    join("WallRun", wl, 0.9)
    join("WallPost", [square([(0.28, 0.0), (0.28, 0.20), (0.255, 0.23), (0.255, 2.05), (0.28, 2.08), (0.315, 2.10), (0.315, 2.17), (0.21, 2.25), (0.0, 2.33)], "render", n=2, r=0.012)], 0.8)

    # ---- the round bed in the middle of the drive. Origin: its centre, on the ground.
    R = 2.30
    kerb = lathe([(R - 0.30, 0.0), (R - 0.30, 0.34), (R - 0.285, 0.375), (R - 0.25, 0.395), (R - 0.05, 0.395), (R - 0.015, 0.375), (R, 0.34), (R, 0.06), (R + 0.03, 0.03), (R + 0.03, 0.0)], "granite", seg=72, smooth=30)
    soil = lathe([(0, 0.335), (R - 0.80, 0.33), (R - 0.30, 0.30)], "soil", seg=48, smooth=60,
                 wave=lambda a, h: 0.0)
    join("Planter", [kerb, soil], 0.75)

    # ---- the pole. Origin: its foot.
    f = [square([(0.42, 0.0), (0.42, 0.16), (0.39, 0.19), (0.30, 0.20), (0.30, 0.38), (0.27, 0.41), (0.16, 0.44)], "granite", n=2, r=0.012),
         lathe([(0.075, 0.42), (0.075, 0.52), (0.058, 0.56), (0.052, 0.60), (0.050, 3.0), (0.040, 6.6), (0.030, 8.60), (0.034, 8.62), (0.034, 8.66), (0.012, 8.69), (0.0, 8.69)], "zinc", seg=16),
         ball(0.075, (0, 8.76, 0), "brass", 16),
         box((0.012, 0.10, 0.05), (0.058, 1.30, 0), "iron", 0.003, 1),
         tube([(0.066, 1.34, 0), (0.060, 4.0, 0), (0.050, 8.55, 0)], 0.004, "rubber", 5, caps=False)]
    join("Flagpole", f, 0.7)

    # ---- the board with the name on it, hung upright the way such boards are. Origin: the middle of its back.
    BW, BH = 0.40, 2.16
    b = [box((BW, BH, 0.030), (0, 0, 0.015), "sign_white", 0.004, 1)]
    for sx in (-1, 1):
        b.append(box((0.022, BH + 0.02, 0.040), (sx * (BW / 2 - 0.004), 0, 0.020), "sign_edge", 0.004, 1))
    for sy in (-1, 1):
        b.append(box((BW, 0.022, 0.040), (0, sy * (BH / 2 - 0.004), 0.020), "sign_edge", 0.004, 1))
    for i, ch in enumerate("谷口静养楼"):
        b.append(shift(letters(ch, 0.27, 0.30, 1.0, 0.0, 0.006, "sign_ink", 0.003), (0, 0.80 - i * 0.40, 0.031)))
    for sx in (-1, 1):
        b.append(tube(curve([(sx * 0.11, BH / 2 - 0.01, 0.0), (sx * 0.11, BH / 2 + 0.05, 0.004), (sx * 0.11, BH / 2 + 0.075, 0.022), (sx * 0.11, BH / 2 + 0.05, 0.040), (sx * 0.11, BH / 2 + 0.012, 0.036)], 5), 0.0055, "iron", 6))
    join("SignBoard", b, 1.6)


SETS = {"cold_cabinet": (cold_cabinet, 2048), "medicine": (medicine, 1024), "tableware": (tableware, 2048), "lamps": (lamps, 1024), "fittings": (fittings, 2048), "brassware": (brassware, 1024), "couch": (couch, 2048), "curtains": (curtains, 0), "bedding": (bedding, 0),
        "frontdoor": (frontdoor, 2048), "lobby": (lobby, 2048), "lift": (lift, 2048), "doorplates": (doorplates, 2048),
        "porch": (porch, 4096), "facade": (facade, 2048), "yard": (yard, 2048)}


def preview(set_name):
    """A row of everything in the set, for judging shapes before the game sees them."""
    sc = bpy.context.scene
    obs = [o for o in bpy.data.objects if o.type == "MESH"]
    look = {"glass": (0.5, 0.35, 0.2, 0.2), "liquid": (0.8, 0.3, 0.02, 1), "drink": (0.06, 0.02, 0.01, 1), "wine": (0.1, 0.0, 0.01, 1), "sauce": (0.25, 0.01, 0.01, 1), "shade": (0.8, 0.7, 0.5, 1), "bulb": (0.9, 0.85, 0.7, 1),
            "glow": (0.8, 0.95, 1, 1), "shade_glass": (0.02, 0.25, 0.12, 0.8), "curtain": (0.2, 0.02, 0.02, 1), "cord": (0.4, 0.28, 0.1, 1), "rod": (0.5, 0.35, 0.14, 1), "ticking": (0.55, 0.52, 0.45, 1), "linen": (0.7, 0.68, 0.62, 1), "blanket": (0.08, 0.1, 0.075, 1)}
    for m in bpy.data.materials:
        if m.name not in look and m.name != "baked":
            continue
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        o, b = nt.nodes.new("ShaderNodeOutputMaterial"), nt.nodes.new("ShaderNodeBsdfPrincipled")
        nt.links.new(b.outputs[0], o.inputs[0])
        if m.name == "baked":
            def im(k):
                t = nt.nodes.new("ShaderNodeTexImage")
                t.image = bpy.data.images[set_name + "_" + k]
                return t.outputs[0]
            sep = nt.nodes.new("ShaderNodeSeparateColor")
            nt.links.new(im("orm"), sep.inputs[0])
            nt.links.new(im("base"), b.inputs["Base Color"])
            nt.links.new(sep.outputs[1], b.inputs["Roughness"])
            nt.links.new(sep.outputs[2], b.inputs["Metallic"])
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nt.links.new(im("normal"), nm.inputs["Color"])
            nt.links.new(nm.outputs[0], b.inputs["Normal"])
        else:
            c = look[m.name]
            b.inputs["Base Color"].default_value = (*c[:3], 1)
            b.inputs["Alpha"].default_value = c[3]
            b.inputs["Roughness"].default_value = 0.1 if c[3] < 1 else 0.6
    x, top = 0.0, 0.0
    obs.sort(key=lambda o: -o.dimensions.z)
    for o in obs:
        o.hide_render = False
        lo = min(v.co.x for v in o.data.vertices)
        o.location.x = x - lo
        x += o.dimensions.x * 1.12 + 0.01
        top = max(top, o.dimensions.z)
    bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, min(0, min(v.co.z for o in obs for v in o.data.vertices)) - 0.001))
    w = max(x, top * 1.7)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.lens = 60
    at = Vector((x / 2, 0, top * 0.45))
    cam.location = at + Vector((-0.25, -1.0, 0.42)).normalized() * w * 1.9
    cam.rotation_euler = (at - cam.location).to_track_quat("-Z", "Y").to_euler()
    for loc, e, s in (((-1.2, -1.5, 1.6), 1.0, 0.8), ((1.6, -0.6, 0.9), 0.35, 0.5)):
        l = bpy.data.objects.new("l", bpy.data.lights.new("l", "AREA"))
        l.data.energy, l.data.size = e * w * w * 40, s * w
        sc.collection.objects.link(l)
        l.location = at + Vector(loc) * w
        l.rotation_euler = (at - l.location).to_track_quat("-Z", "Y").to_euler()
    sc.cycles.samples = 64
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    sc.render.filepath = os.path.join(os.environ["PROP_PREVIEW"], set_name + ".png")
    bpy.ops.render.render(write_still=True)


def main():
    want = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    prefs = bpy.context.preferences
    for name in want or SETS:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        ALL.clear()
        sc = bpy.context.scene
        sc.render.engine = "CYCLES"
        cp = prefs.addons["cycles"].preferences if "cycles" in prefs.addons else bpy.context.preferences.addons["cycles"].preferences
        cp.compute_device_type = "OPTIX"
        cp.get_devices()
        for d in cp.devices:
            d.use = d.type == "OPTIX" and "4080" in d.name
        sc.cycles.device = "GPU"
        surfaces()
        make, res = SETS[name]
        print("set " + name)
        make()
        if res:
            bake(name, res)
        write(name)
        if os.environ.get("PROP_PREVIEW"):
            preview(name)


main()
