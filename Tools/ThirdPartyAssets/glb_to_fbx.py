"""Convert the Mesh2Motion animation clips from GLB to FBX so Unity can import them as Humanoid clips.

Unity has no built-in glTF importer; Blender does the conversion. Run after
fetch_third_party.py has put the GLB files in Assets/ThirdParty/Mesh2Motion/Source~:

    blender -b --factory-startup --python Tools/ThirdPartyAssets/glb_to_fbx.py -- [--inspect]

Every clip file carries the same 66-bone rig in a T-pose and one action. One FBX per clip
(armature and baked animation, no mesh) is written next to the Source~ folder, hyphens in
the name turned into underscores. Existing FBX files are left alone.

A clip's FBX has no mesh, so the pose Unity finds in it is the clip's first frame, not the
T-pose. t_pose.fbx is the same rig standing in its rest pose with no animation: clips that
are played on a whole body (the pistol clips) take their Humanoid avatar from it, so that a
stance keeps its lean and its feet.
"""
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "ThirdParty", "Mesh2Motion"))
SRC = os.path.join(ROOT, "Source~")
INSPECT = "--inspect" in sys.argv


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def load(name):
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC, name + ".glb"))
    return [o for o in bpy.context.scene.objects if o.type == "ARMATURE"]


def describe(name):
    clear()
    arms = load(name)
    print(f"== {name}: objects {[(o.name, o.type) for o in bpy.context.scene.objects]}")
    for a in arms:
        bones = [b.name for b in a.data.bones]
        print(f"   armature {a.name}: {len(bones)} bones, scale {tuple(round(s, 3) for s in a.scale)}, rot {tuple(round(r, 3) for r in a.rotation_euler)}")
        print("   bones:", ", ".join(bones))
        act = a.animation_data.action if a.animation_data else None
        if act:
            print(f"   action {act.name}: frames {act.frame_range[0]:.0f}-{act.frame_range[1]:.0f} at {bpy.context.scene.render.fps} fps")
        hand = a.data.bones.get("hand_l")
        upper = a.data.bones.get("upperarm_l")
        if hand and upper:
            d = (hand.head_local - upper.head_local).normalized()
            print(f"   rest pose: left arm direction {tuple(round(v, 2) for v in d)} (straight out sideways = a T-pose)")
    print("   actions:", [(a.name, tuple(a.frame_range)) for a in bpy.data.actions])


def convert(name):
    out = os.path.join(ROOT, name.replace("-", "_") + ".fbx")
    if os.path.exists(out):
        print("skip", out)
        return
    clear()
    arms = load(name)
    if not arms:
        print("NO ARMATURE in", name)
        return
    arm = arms[0]
    act = arm.animation_data.action if arm.animation_data else None
    if act is not None:
        bpy.context.scene.frame_start = int(act.frame_range[0])
        bpy.context.scene.frame_end = int(act.frame_range[1])
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=out,
        use_selection=True,
        object_types={"ARMATURE"},
        add_leaf_bones=False,
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0,
        apply_scale_options="FBX_SCALE_ALL",
    )
    print("wrote", out, os.path.getsize(out))


def export_t_pose():
    out = os.path.join(ROOT, "t_pose.fbx")
    if os.path.exists(out):
        print("skip", out)
        return
    clear()
    arms = load("skeleton")
    if not arms:
        print("NO ARMATURE in skeleton")
        return
    arm = arms[0]
    arm.animation_data_clear()
    arm.data.pose_position = "REST"
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=out,
        use_selection=True,
        object_types={"ARMATURE"},
        add_leaf_bones=False,
        bake_anim=False,
        apply_scale_options="FBX_SCALE_ALL",
    )
    print("wrote", out, os.path.getsize(out))


def main():
    names = sorted(f[:-4] for f in os.listdir(SRC) if f.endswith(".glb"))
    if INSPECT:
        for n in ("skeleton", "pickup-table", "rest-pose"):
            if n in names:
                describe(n)
        return
    export_t_pose()
    for n in names:
        if n == "skeleton":
            continue
        convert(n)


main()
