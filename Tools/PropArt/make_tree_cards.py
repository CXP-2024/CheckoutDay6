"""
Pictures of whole trees for the wood round the house, made out of the scanned saplings.

A sapling is a metre high. Stood one over another, smaller as they go up, round a trunk, a dozen
of them make a fir of twelve metres that reads as one from the drive. Each is rendered square-on
with nothing behind it and written to Assets/Art/Outside/tree_<kind>_<a|b>.png; the game stands
the pictures up on crossed sheets (NightSliceBuilder.Outside.cs, PlantTrees).

    blender -b --factory-startup -P Tools/PropArt/make_tree_cards.py
"""
import bpy, os, math, random
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
LIB = os.path.join(ROOT, "Assets", "ThirdParty", "PolyHaven")
OUT = os.path.join(ROOT, "Assets", "Art", "Outside")
TALL, WIDE = 12.0, 6.0


def image(path, data=False):
    im = bpy.data.images.load(path)
    if data:
        im.colorspace_settings.name = "Non-Color"
    return im


def dress(mat, base, cut=None):
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Roughness"].default_value = 0.75
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = image(base)
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    if cut:
        a = nt.nodes.new("ShaderNodeTexImage")
        a.image = image(cut, True)
        nt.links.new(a.outputs["Color"], bsdf.inputs["Alpha"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])


def tree(kind, part, bark, twig, seed, name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    random.seed(seed)
    bpy.ops.import_scene.fbx(filepath=os.path.join(LIB, kind, kind + "_1k.fbx"))
    tex = os.path.join(LIB, kind, "textures")
    src = None
    for o in list(bpy.data.objects):
        if o.type == "MESH" and o.name.endswith(part):
            src = o
        else:
            bpy.data.objects.remove(o)
    for slot in src.material_slots:
        n = slot.material.name
        if n.endswith(twig):
            dress(slot.material, os.path.join(tex, n + "_diff_1k.png"), os.path.join(tex, n + "_alpha_1k.png"))
        else:
            dress(slot.material, os.path.join(tex, n + "_diff_1k.png"))
    # Stand it on the origin whatever the scan's own offset.
    bpy.context.view_layer.update()
    low = min((src.matrix_world @ Vector(c)).z for c in src.bound_box)
    mid = sum(((src.matrix_world @ Vector(c)) for c in src.bound_box), Vector()) / 8
    h = src.dimensions.z
    tiers = [(0.9, 4.5), (2.9, 4.0), (4.8, 3.4), (6.5, 2.7), (8.0, 2.05), (9.35, 1.5), (10.35, 1.0)]
    for z, s in [t for t in tiers for _ in (0, 1)]:
        z += random.uniform(-0.45, 0.45)
        c = src.copy()
        bpy.context.scene.collection.objects.link(c)
        s *= random.uniform(0.92, 1.08) * 1.3 / h
        c.scale = src.scale * s
        c.rotation_euler = (src.rotation_euler.x, src.rotation_euler.y, random.uniform(0, math.tau))
        c.location = (random.uniform(-0.12, 0.12), random.uniform(-0.12, 0.12), z)
    bpy.data.objects.remove(src)
    # The trunk the tiers hang on.
    bpy.ops.mesh.primitive_cone_add(vertices=14, radius1=0.17, radius2=0.03, depth=11.2, location=(0, 0, 5.6))
    trunk = bpy.context.object
    m = bpy.data.materials.new("trunk")
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.045, 0.032, 0.024, 1)
    m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.9
    trunk.data.materials.append(m)

    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "OPTIX"
    sc.cycles.device = "GPU"
    sc.cycles.samples = 64
    sc.cycles.use_denoising = False
    sc.cycles.transparent_max_bounces = 24
    sc.render.film_transparent = True
    sc.render.resolution_x, sc.render.resolution_y = 1024, 2048
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.55, 0.6, 0.66, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
    sc.world = world
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 2.2
    sun.data.angle = math.radians(12)
    sun.rotation_euler = (math.radians(52), 0, math.radians(-38))
    sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = TALL
    cam.location = (0, -30, TALL / 2)
    cam.rotation_euler = (math.radians(90), 0, 0)
    cam.data.clip_end = 100
    sc.collection.objects.link(cam)
    sc.camera = cam
    os.makedirs(OUT, exist_ok=True)
    sc.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)
    print("card", name)


tree("fir_sapling", "_a", "_branches", "_twigs", 3, "tree_fir_a")
tree("fir_sapling", "_b", "_branches", "_twigs", 11, "tree_fir_b")
tree("pine_sapling_small", "_a", "_bark", "_twig", 5, "tree_pine_a")
