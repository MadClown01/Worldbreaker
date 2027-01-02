"""Run in Blender 4.3 from the project root. Local -Y becomes Godot +Z."""
from math import cos, sin, tau
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

source = Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0


def paint(name, rgb, metal=.5, glow=False):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, 1)
    mat.use_nodes = True
    shader = mat.node_tree.nodes.get('Principled BSDF')
    shader.inputs['Base Color'].default_value = mat.diffuse_color
    shader.inputs['Metallic'].default_value = metal
    shader.inputs['Roughness'].default_value = .37
    if glow:
        shader.inputs['Emission Color'].default_value = mat.diffuse_color
        shader.inputs['Emission Strength'].default_value = 2
    return mat


armor = paint('Graphite', (.059, .071, .095))
edge = paint('Gunmetal', (.145, .167, .195))
black = paint('Recess', (.009, .013, .021))
steel = paint('Actuator', (.32, .33, .34), .72)
blue = paint('Faction', (.033, .16, .86), .18)
ivory = paint('Warheads', (.91, .78, .56), .16)
amber = paint('Optics', (1, .24, .012), 0, True)


def shell(name, rings, materials, closed=False):
    n = len(rings[0])
    faces, colors = [], []
    for i in range(len(rings) if closed else len(rings)-1):
        for j in range(n):
            a, b = i*n, (i+1) % len(rings)*n
            k = (j+1) % n
            faces.append((a+j, a+k, b+k, b+j))
            colors.append(materials(i, j))
    if not closed:
        faces.extend([list(range(n)), list(range((len(rings)-1)*n, len(rings)*n))])
        colors.extend([materials(0, 0), materials(0, 0)])
    data = bpy.data.meshes.new(name)
    data.from_pydata(sum(rings, []), [], faces)
    for color in dict.fromkeys(colors):
        data.materials.append(color)
    for face, color in zip(data.polygons, colors):
        face.material_index = data.materials.find(color.name)
    bm = bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.to_mesh(data)
    bm.free()
    obj = bpy.data.objects.new(name, data)
    bpy.context.collection.objects.link(obj)
    return obj


def tube(start, end, radius, mat, tip=None, sides=12):
    delta = Vector(end)-Vector(start)
    bpy.ops.mesh.primitive_cone_add(vertices=sides, radius1=radius,
        radius2=radius if tip is None else tip, depth=delta.length,
        location=Vector(start)+delta/2)
    obj = bpy.context.object
    obj.rotation_euler = delta.to_track_quat('Z', 'Y').to_euler()
    obj.data.materials.append(mat)


def plate(location, size, mat, bevel=.008, angle=0):
    bpy.ops.mesh.primitive_cube_add(size=1, location=location)
    obj = bpy.context.object
    obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.rotation_euler.z = angle
    obj.data.materials.append(mat)
    if bevel:
        mod = obj.modifiers.new('Chamfer', 'BEVEL')
        mod.width = bevel
        bpy.ops.object.modifier_apply(modifier=mod.name)


# Longitudinal stations describe width, crown and keel of the armoured hull.
stations = [(-.76,.035,-.028,-.078), (-.64,.092,.032,-.112),
            (-.44,.148,.106,-.13), (-.24,.189,.144,-.142),
            (.08,.212,.162,-.14), (.31,.227,.139,-.10),
            (.48,.174,.098,-.06), (.54,.129,.054,-.032)]
section = [(-1,.52),(-.78,.85),(-.45,.98),(-.13,1),(.13,1),(.45,.98),
           (.78,.85),(1,.52),(.93,.26),(.58,0),(-.58,0),(-.93,.26)]
rings = [[(x*w,y,lo+z*(hi-lo)) for x,z in section] for y,w,hi,lo in stations]
shell('Carapace', rings, lambda i,j: blue if j in (2,4) and i else
      edge if j in (0,6) else black if j in (7,11) else armor)
plate((0,-.644,.027),(.084,.035,.034),black)
plate((0,-.661,.029),(.057,.009,.017),amber,.002)
tube((0,-.66,-.093),(0,-.718,-.093),.048,black,.038)
tube((0,-.718,-.093),(0,-.73,-.093),.024,amber,.017)

for side in (-1,1):
    x, y = side*.59, .119
    # Sculpted intake lip, dark throat and lower exhaust rim.
    profile = [(.365,-.045),(.365,.055),(.346,.087),(.294,.096),
               (.276,.078),(.276,-.06),(.293,-.086),(.343,-.083)]
    rings = [[(x+r*cos(a*tau/40), y+r*sin(a*tau/40), z)
              for a in range(40)] for r,z in profile]
    shell('Duct', rings, lambda i,j: [armor,edge,armor,edge,black,edge,armor,armor][i], True)
    for k in range(4):
        a = k*tau/4
        tube((x,y,-.047),(x+.29*cos(a),y+.29*sin(a),-.047),.012,black)
    tube((x,y,-.067),(x,y,.054),.079,armor,.067,20)
    tube((x,y,.054),(x,y,.077),.067,edge,.045,20)
    tube((x,y,.077),(x,y,.08),.035,black)
    for k in range(10):
        a = k*tau/10
        plate((x+.163*cos(a),y+.163*sin(a),.009),(.208,.055,.014),edge,.005,a+side*.27)
    for dy in (-.123,.123):
        tube((side*.14,y+dy*1.7,-.02),(side*.304,y+dy,.012),.043,black)
        tube((side*.176,y+dy*1.7,.012),(side*.278,y+dy,.034),.019,steel)
    tube((side*.15,y,0),(side*.278,y,0),.087,edge)
    # Shoulder spars and three recessed missile cells on each cheek.
    tube((side*.09,-.29,-.028),(side*.34,-.324,-.022),.067,edge)
    p = side*.308
    plate((p,-.353,-.03),(.255,.31,.16),armor,.031)
    plate((p,-.493,-.03),(.235,.056,.139),edge,.019)
    plate((p,-.521,-.03),(.213,.016,.096),black)
    for offset in (-.067,0,.067):
        tube((p+offset,-.523,-.03),(p+offset,-.56,-.03),.029,ivory,.026)
        tube((p+offset,-.56,-.03),(p+offset,-.623,-.03),.026,ivory,.002)
    for k in range(4):
        plate((p,-.39+.036*k,.05),(.145,.017,.012),black,.003)
    tube((side*.081,.45,.014),(side*.081,.57,.014),.049,black,.041)

bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active = bpy.data.objects['Carapace']
bpy.ops.object.join()
bpy.context.object.name = 'Kestrel'
bpy.ops.wm.save_as_mainfile(filepath=str(source/'Kestrel.blend'))
bpy.ops.export_scene.gltf(filepath=str(source.parents[1]/'assets/kestrel.glb'), export_format='GLB')
