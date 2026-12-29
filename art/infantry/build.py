"""Rebuild InfantryMaster.blend from the original static rifleman (Blender 4.3)."""
from hashlib import sha256
from pathlib import Path

import bpy
from mathutils import Vector

HERE = Path(__file__).resolve().parent
SOURCE = HERE.parents[1] / "assets/infantry.glb"
# The source is unrigged. Its triangle order identifies otherwise unnamed pieces.
if sha256(SOURCE.read_bytes()).hexdigest() != "a8f4dd7c6c93811492c3ad55d76eb141739aac7275640715e8afae6906eea011":
    raise ValueError("Infantry mesh changed. Review the face ranges before rebuilding.")

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=str(SOURCE))
body = bpy.data.objects["Rifleman"]
mesh = body.data
arm = bpy.data.armatures.new("Infantry")
rig = bpy.data.objects.new("Infantry Rig", arm)
bpy.context.scene.collection.objects.link(rig)
rig.show_in_front = True
arm.display_type = "OCTAHEDRAL"
bpy.context.view_layer.objects.active = rig
rig.select_set(True)
body.select_set(False)
bpy.ops.object.mode_set(mode="EDIT")


def bone(name, head, tail, parent=None, connected=False):
    joint = arm.edit_bones.new(name)
    joint.head, joint.tail = head, tail
    if parent:
        joint.parent = arm.edit_bones[parent]
        joint.use_connect = connected
    joint.use_deform = name != "Root"
    return tail


bone("Root", (0, 0, 0), (0, -.38, 0))
hip = bone("Hips", (0, 0, .76), (0, 0, .94), "Root")
neck = bone("Chest", hip, (0, 0, 1.35), "Hips", True)
bone("Head", neck, (.04, -.04, 1.74), "Chest", True)
bone("Pack", (0, .28, .98), (0, .28, 1.37), "Chest")

# Blender faces -Y. The left arm reaches farther forward to support the barrel.
for side, sign in [(".L", -1), (".R", 1)]:
    left = sign < 0
    shoulder = (.28 * sign, 0, 1.28)
    elbow = (-.28, -.28, 1.13) if left else (.41, -.17, 1.15)
    wrist = (.034, -.56, 1.29) if left else (.228, -.325, 1.29)
    grip = (.15, -.675, 1.36) if left else (.17, -.44, 1.36)
    bone("Clavicle" + side, (0, 0, 1.28), shoulder, "Chest")
    bone("Pauldron" + side, shoulder, (.47 * sign, 0, 1.22), "Clavicle" + side)
    bone("UpperArm" + side, shoulder, elbow, "Clavicle" + side, True)
    bone("Forearm" + side, elbow, wrist, "UpperArm" + side, True)
    bone("Hand" + side, wrist, grip, "Forearm" + side, True)
    knee = (.23 * sign, -.10 if left else .05, .455)
    ankle = (.28 * sign, .10 * sign, .14)
    bone("Thigh" + side, (.12 * sign, 0, .83), knee, "Hips")
    bone("Shin" + side, knee, ankle, "Thigh" + side, True)
    bone("Foot" + side, ankle, (.31 * sign, ankle[1] - .22, .06), "Shin" + side, True)
    bone("Coat" + side, (.17 * sign, 0, .878), (.35 * sign, 0, .46), "Hips")

bone("Rifle", (.17, -.415, 1.40), (.17, -1.02, 1.40), "Hand.R")
bpy.ops.object.mode_set(mode="OBJECT")
groups = {}
for joint in arm.bones:
    if joint.use_deform:
        groups[joint.name] = body.vertex_groups.new(name=joint.name)
    joint.color.palette = {".L": "THEME04", ".R": "THEME03"}.get(joint.name[-2:], "THEME09")
    rig.pose.bones[joint.name].rotation_mode = "XYZ"


def blend(first, second, factor):
    t = min(1, max(0, factor))
    return {first: 1 - t, second: t}


def weights(face, point):
    x, y, z = point
    if face < 1640:
        side = ".L" if face < 820 else ".R"
        if z < .26:
            return blend("Foot" + side, "Shin" + side, (z - .115) / .102)
        if z < .68:
            return blend("Shin" + side, "Thigh" + side, (z - .36) / .19)
        return blend("Thigh" + side, "Hips", (z - .70) / .16)
    if face < 2552:
        # Keep the belt fixed and feather both coat tails across the centre seam.
        waist = max(0, min(1, (z - .65) / .22))
        right = max(0, min(1, .5 + x / .15))
        return {"Hips": waist, "Coat.L": (1 - waist) * (1 - right),
                "Coat.R": (1 - waist) * right}
    if face < 4975:
        return blend("Hips", "Chest", (z - .94) / .10)
    if face < 5422 or 5834 <= face < 6161:
        return {"Pack": 1}
    if face < 6573:
        side = ".L" if face < 5834 else ".R"
        offset = face - (5422 if side == ".L" else 6161)
        if offset >= 216:
            return {"Pauldron" + side: 1}
        if offset >= 188:
            return {"Hand" + side: 1}
        upper = arm.bones["UpperArm" + side]
        shoulder, elbow = upper.head_local, upper.tail_local
        wrist = arm.bones["Hand" + side].head_local
        direction = (wrist - shoulder).normalized()
        bend = (point - elbow).dot(direction)
        if bend < .09:
            return blend("UpperArm" + side, "Forearm" + side, .5 + bend / .18)
        reach = (point - wrist).dot((wrist - elbow).normalized())
        return blend("Forearm" + side, "Hand" + side, .5 + reach / .12)
    if 8475 <= face < 9515:
        return blend("Chest", "Head", (z - 1.29) / .13)
    if 9515 <= face < 11211:
        return {"Rifle": 1}
    if 11211 <= face < 11523:
        return {"Pauldron.L" if face < 11367 else "Pauldron.R": 1}
    return {"Head": 1}


visited = set()
for polygon in mesh.polygons:
    for index in polygon.vertices:
        if index in visited:
            continue
        visited.add(index)
        for name, value in weights(polygon.index, mesh.vertices[index].co).items():
            if value > 0:
                groups[name].add([index], value, "REPLACE")

body.parent = rig
modifier = body.modifiers.new("Infantry", "ARMATURE")
modifier.object = rig
modifier.use_deform_preserve_volume = True
bpy.context.view_layer.objects.active = body
rig.select_set(False)
body.select_set(True)
for name in ("Rifle", "Pack"):
    before = set(bpy.data.objects)
    body.vertex_groups.active_index = groups[name].index
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="DESELECT")
    bpy.ops.object.vertex_group_select()
    bpy.ops.mesh.separate(type="SELECTED")
    bpy.ops.object.mode_set(mode="OBJECT")
    item, = set(bpy.data.objects) - before
    item.name = item.data.name = name
    item.select_set(False)

for obj in rig.children:
    print(obj.name, len(obj.data.polygons), obj.dimensions[:])
    assert all(abs(sum(g.weight for g in v.groups) - 1) < .00001 for v in obj.data.vertices)
    assert obj.data.color_attributes.get("Color")
assert sum(len(o.data.polygons) for o in rig.children) == 11609
body.select_set(False)
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="POSE")
for area in bpy.context.screen.areas:
    if area.type == "VIEW_3D":
        view = area.spaces.active
        view.shading.color_type = "VERTEX"
        view.region_3d.view_location = (0, -.13, .90)
        view.region_3d.view_distance = 3.25
        view.region_3d.view_rotation = Vector((-.55, 1, -.28)).to_track_quat("-Z", "Y")
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "InfantryMaster.blend"))
