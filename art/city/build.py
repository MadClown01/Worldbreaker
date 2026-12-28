"""Foundry Hive, Blender 4.5. Run with blender -b --factory-startup -P build.py."""
from pathlib import Path
from math import cos, sin, pi, tau
from random import Random
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
rng = Random(231)
rand = rng.uniform
Z = Vector((0, 0, 1))
def axis(a):
    return Vector((cos(a), sin(a), 0))

# One atlas: arcaded facades, riveted roof plates, asphalt and scored concrete.
def atlas():
    R = np.random.default_rng(42)
    y, x = np.indices((1024, 1024))
    light = np.zeros((1024,1024,3))
    rgb = np.zeros_like(light)
    def paint(mask, col):
        rgb[mask] = col

    u,v = x % 32, y % 64
    wall = (x < 512) & (y < 512)
    paint(wall, [53,42,37])
    paint(wall & ((u < 4) | (v < 6)), [104,83,62])
    paint(wall & ((u == 4) | (v == 6)), [162,136,104])
    arch = wall & (abs(u-17)<10) & (v>11) & ((v<46) | ((v-46)**2+(u-17)**2<96))
    paint(arch, [16,14,16])
    windows = arch & (abs(u-17)<6) & (u!=17) & (v>15) & (v<47) & (abs(v-33)>1)
    lit = windows & (R.random((32,32))[y//32,x//32] < 0.48)
    light[lit] = [255,159,47]
    paint(lit,[241,158,58])
    light[:32,:20]=[187,92,16]
    rgb[:32,:20]=[102,52,15]
    roof = (x>=512) & (y<512)
    u,v = x%64,y%128
    paint(roof,[240,215,181])
    paint(roof & ((u<3)|(v<3)),[76,61,52])
    paint(roof & ((u==4)|(v==4)),[253,233,200])
    paint(roof & (abs(u-32)>24) & (abs(v-64)>54),[118,89,65])
    paint(roof & ((abs(u-32)-24)**2+(abs(v-64)-13)**2<4),[67,49,39])
    # Warm reflected fill keeps pale panels distinct on the night side of the globe.
    light[roof] = rgb[roof]*.37
    slots=roof & (abs(u-32)<12) & (v>83) & (v<99)
    paint(slots,[32,25,24])
    light[slots]=[0,0,0]
    light[slots & (abs(u-32)<8) & (v>86) & (v<95) & ((x//64+y//128)%3==0)]=[251,130,23]
    road = (x<512)&(y>=512)
    paint(road,[48,44,44])
    paint(road & (abs(x-256)>204),[128,109,91])
    paint(road & ((abs(abs(x-256)-190)<5)|((abs(x-256)<12)&(y%128<64))),[206,172,111])
    paint(road & (abs(x-256)>242),[32,27,24])
    light[road & (abs(x-256)<10) & (y%128<60)] = [156,99,42]
    concrete = (x>=512)&(y>=512)
    paint(concrete,[113,99,89])
    paint(concrete & ((x%64<2)|(y%64<2)),[62,55,49])
    paint(concrete & (x%128<13) & (y%128<8), [41,37,35])
    for n, amp in [(1,10),(4,5),(16,4),(64,9)]:
        rgb += R.normal(0,amp,(1024//n,1024//n,1)).repeat(n,0).repeat(n,1)
    mat = bpy.data.materials.new('Foundry')
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    shader = nodes['Principled BSDF']
    shader.inputs['Roughness'].default_value = 0.78
    shader.inputs['Emission Strength'].default_value = 1.65
    for socket, pixels, name in [('Base Color',rgb,'FoundryPlates'), ('Emission Color',light,'FoundryLights')]:
        image = bpy.data.images.new(name,1024,1024,alpha=False)
        rgba = np.ones((1024,1024,4),dtype=np.float32)
        rgba[:,:,:3] = np.clip(pixels/255,0,1)
        image.pixels.foreach_set(rgba.ravel())
        image.pack()
        tex = nodes.new('ShaderNodeTexImage')
        tex.location = (-600, 300 if socket=='Base Color' else -100)
        tex.image=image
        mat.node_tree.links.new(tex.outputs[0],shader.inputs[socket])
    return mat

material = atlas()
vertices, faces, coords, tints = [], [], [], []
def face(points, surface='iron', tone=1, uv=None):
    if uv is None:
        w = min(16, max(1,round((points[1]-points[0]).length/.022)))
        h = min(8, max(1,round((points[-1]-points[0]).length/.029)))
        if surface == 'wall':
            a,b = rng.randint(0,16-w)*32, 0
            c,d = a+w*32,h*64
        elif surface == 'roof':
            a,b = 512+rng.randint(0,3)*64,0
            c,d = min(1024,a+64*max(2,w)),128*min(4,h)
        else:
            a,b,c,d = 535,542,745,739
            tone *= {'iron':.19,'bronze':.76,'trim':2.75,'shadow':.05}[surface]
        uv = [(a+1,b+1),(c-1,b+1),(c-1,d-1),(a+1,d-1)]
        if len(points)>4:
            uv=[(a+100+90*cos(i*tau/len(points)),b+100+90*sin(i*tau/len(points))) for i in range(len(points))]
    faces.append(tuple(range(len(vertices),len(vertices)+len(points))))
    vertices.extend(points)
    coords.extend([(u/1024,v/1024) for u,v in uv[:len(points)]])
    tints.append(tone)

def solid(bottom, top, wall='wall', cap='roof', tint=1):
    for i in range(len(top)):
        face([bottom[i-1],bottom[i],top[i],top[i-1]],wall,tint)
    face(top,cap,tint)

def box(p,x,y,h,wall='iron',cap='bronze',tint=1):
    base = [p-x-y,p+x-y,p+x+y,p-x+y]
    solid(base,[q+Z*h for q in base],wall,cap,tint)

def tower(p,r,h,wall='iron',cap='trim',n=8,taper=.88):
    ring = [axis(i*tau/n)*r for i in range(n)]
    solid([p+q for q in ring],[p+Z*h+q*taper for q in ring],wall,cap)

def needle(p,h,r):
    tower(p,r,h*.61,'iron','bronze')
    tower(p+Z*h*.57,r*1.1,h*.048,'bronze','trim')
    tower(p+Z*h*.61,r*.53,h*.39,'iron','trim',6,.22)

# A folded, tapered roof with a long ridge, dark fascia and metal edge caps.
def hall(p,a,length,width,height,slope,tip=.78,shade=1):
    f = axis(a)
    s = Z.cross(f)
    X,Y = f*length/2,s*width/2
    footprint = [p-X-Y,p+X-Y*tip,p+X+Y*tip,p-X+Y]
    eave = [q+Z*height for q in footprint]
    solid(footprint,eave,'wall','iron')
    for i in range(4):
        q = eave[i]
        beam = (q-eave[i-1])/2
        box(q-beam-Z*.014,beam,Z.cross(beam).normalized()*.004,.017,'iron','trim')
        box(q-Z*height,f*.006,s*.006,height+.006,'bronze','trim')
    ridge = p+Z*(height+slope)
    for sign in (-1,1):
        rear = p-X+Y*sign+Z*height
        front = p+X+Y*tip*sign+Z*height
        plate = [rear,front,ridge+X-Z*slope*(1-tip),ridge-X]
        if sign>0:
            plate.reverse()
        face(plate,'roof',shade*(.56 if sign>0 else 1))
        face([p+X*sign-Y*sign*(tip if sign>0 else 1)+Z*height,
              p+X*sign+Y*sign*(tip if sign>0 else 1)+Z*height,
              ridge+X*sign-Z*(slope*(1-tip) if sign>0 else 0)],'bronze')
    drop=Z*slope*(1-tip)*.5
    box(ridge-Z*.005-drop,X-drop,s*.004,.009,'iron','trim')

def finish(name):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(vertices,[],faces)
    mesh.materials.append(material)
    mesh.uv_layers.new().data.foreach_set('uv',np.array(coords,dtype=np.float32).ravel())
    # Bake short-range ambient occlusion into vertex colours independently per district.
    tree=BVHTree.FromPolygons(vertices,faces)
    colors=mesh.color_attributes.new(name='Occlusion',type='BYTE_COLOR',domain='CORNER')
    rgba=[]
    for poly,tint in zip(mesh.polygons,tints):
        normal=poly.normal
        side=normal.orthogonal().normalized()
        cross=normal.cross(side)
        rays=[normal*.68+(side*cos(i*tau/6)+cross*sin(i*tau/6))*.733 for i in range(6)]
        for idx in poly.vertices:
            p=vertices[idx].lerp(poly.center,.10)+normal*.001
            hits=sum(tree.ray_cast(p,d,.12)[0] is not None for d in rays)
            value=min(1.,tint*(1-.132*hits))
            rgba.extend((value,value,value,1))
    colors.data.foreach_set('color',np.array(rgba,dtype=np.float32))
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    print(name,len(faces),'faces',flush=True)
    for seq in (vertices,faces,coords,tints):
        seq.clear()

def road(path, width):
    old=None
    for i,p in enumerate(path):
        tangent=path[min(i+1,len(path)-1)]-path[max(0,i-1)]
        offset=Z.cross(tangent).normalized()*width/2
        pair=(p+offset,p-offset)
        if old:
            face([old[0],old[1],pair[1],pair[0]],uv=[(2,514),(509,514),(509,1021),(2,1021)])
            for j in (0,1):
                mid=(old[j]+pair[j])/2
                beam=(pair[j]-old[j])/2
                box(mid-Z*.013,beam,Z.cross(beam).normalized()*.004,.018,'iron','trim')
        old=pair

# Paved turning circle sits just under the unit pivot, with radial feeder avenues.
tower(-Z*.01,.306,.01,'iron','bronze',48,1)
for i in range(72):
    a,b=i*tau/72,(i+1)*tau/72
    for inner,outer,z1,z2 in [(0,.78,-.002,-.046),(.78,.97,-.046,-.091)]:
        pts=[axis(a)*inner+Z*z1,axis(a)*outer+Z*z2,axis(b)*outer+Z*z2,axis(b)*inner+Z*z1]
        if not inner:
            pts.pop()
        face(pts,uv=[(768+q.x*245,768+q.y*245) for q in pts])
finish('CityPaving')
road([axis(i*tau/96)*.855-Z*.047 for i in range(97)],.108)
for i in range(6):
    a=i*pi/3
    f=axis(a)
    s=Z.cross(f)
    # Continuous low curtain wall and narrow terraces along the two flanks.
    for sign in (-1,1):
        for j in range(4):
            angle=a+sign*(.155+j*.092)
            depth=.105-.014*j
            pos=axis(angle)*(.955+depth/2)-Z*.164
            hall(pos,angle+pi/2,.095,depth,rand(.19,.265),.023,.94,rand(.42,.85))
            if j%2==0:
                needle(pos+Z*.235,rand(.08,.16),.012)
        wing=f*1.024+s*.165*sign-Z*.13
        hall(wing,a+pi+sign*.25,.145,.072,.292,.028,.75,.91)
        tower(f*1.015+s*.23*sign-Z*.14,.032,.32,'bronze','iron')
        tower(f*1.015+s*.23*sign+Z*.18,.026,.008,'trim','shadow')
    if i%2==0:
        # Three arrowhead foundries. Tallest needles stand behind their ivory canopies.
        for sign in (-1,1):
            hall(f*1.045+s*.121*sign-Z*.14,a+pi-sign*.68,.185,.134,.386,.063,.17)
        hall(f*1.059-Z*.14,a+pi,.22,.21,.443,.089,.15)
        for k in range(-3,4):
            p=f*(1.138-abs(k)*.017)+s*k*.033
            needle(p+Z*.219,.4-.057*abs(k)+rand(-.03,.03),.019)
    else:
        hall(f*1.063-Z*.15,a+pi,.202,.176,.304,.041,.65,.8)
        for k in range(-1,2):
            needle(f*1.115+s*.045*k+Z*.13,.21-abs(k)*.059,.024)
    # Bronze pipe manifolds and lanterns along the inner face of the retaining wall.
    for j in range(-3,4):
        angle=a+j*.122
        radial=axis(angle)
        rail=Z.cross(radial)
        p=radial*.955-Z*.105
        tower(p,.014,.226,'bronze','trim',6)
        tower(p+Z*.226,.012,.017,'iron','shadow',6)
        for k in (-1,1):
            q=p+rail*k*.033+Z*.16
            box(q,radial*.008,rail*.019,.017,'bronze','iron')
            face([q-radial*.005-rail*.011+Z*.018,q+radial*.005-rail*.011+Z*.018,
                  q+radial*.005+rail*.011+Z*.018,q-radial*.005+rail*.011+Z*.018],
                  uv=[(14,18),(15,18),(15,27),(14,27)])
    gate=a+pi/6
    road([axis(gate)*r+Z*h for r,h in [(.296,-.012),(.58,-.026),(.798,-.043),(.92,-.06),(1.052,-.101)]],.076)
    for sign in (-1,1):
        path=[]
        for k in range(10):
            t=k/9
            angle=gate+sign*(1-sin(t*pi/2))*.205
            path.append(axis(angle)*(.855+.18*(1-cos(t*pi/2)))+Z*(-.039-.049*t+.044*sin(t*pi)))
        road(path,.043)
finish('CityPerimeter')

# Nested district of stepped tenements around a single tall central furnace.
for i in range(12):
    a=i*tau/12
    f=axis(a)
    s=Z.cross(f)
    for j in range(-1,2):
        p=f*.694+s*j*.116-Z*.1
        hall(p,a+pi/2,.115,.144,rand(.18,.28),.026,.91,rand(.34,.75))
        if j==0:
            tower(p+Z*.19,.043,.125,'wall','bronze')
            needle(p+Z*.302,.088,.011)
    for sign in (-1,1):
        p=f*.494+s*sign*.092-Z*.097
        hall(p,a,.274,.098,rand(.255,.39),.035,.74,rand(.62,.95))
        needle(p+Z*.238,rand(.125,.24),.012)
    # Amber clerestories and banks of paired exhausts in the roof valleys.
    for sign in (-1,1):
        pos=f*.53+s*.14*sign+Z*.246
        box(pos,f*.093,s*.018,.034,'bronze','iron')
        for k in range(-2,3):
            p=pos+f*k*.035+Z*.035
            face([p-f*.006-s*.004,p+f*.006-s*.004,p+f*.006+s*.004,p-f*.006+s*.004],
                 uv=[(14,18),(15,18),(15,27),(14,27)])
    long=i%2==0
    hall(f*(.457 if long else .381)-Z*.09,a,.431 if long else .248,
         .195 if long else .123,.535 if long else .426,.085,.48)
    p=axis(a+pi/12)*.232
    tower(p-Z*.065,.071,rand(.56,.675),'wall','bronze')
    needle(p+Z*.46,rand(.17,.33),.023)
    if long:
        hall(f*.196-Z*.08,a,.245,.146,.748,.098,.32)
        for sign in (-1,1):
            needle(f*.137+s*.06*sign+Z*.532,rand(.23,.36),.015)
tower(-Z*.06,.155,.8,'wall','trim',12,.85)
tower(Z*.74,.115,.135,'wall','bronze',12)
for i in range(12):
    needle(axis(i*tau/12)*.103+Z*.713,rand(.174,.332),.015)
needle(Z*.84,.32,.045)
finish('CityCenter')

bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'FoundryHive.blend'),compress=True)
bpy.ops.export_scene.gltf(filepath=str(HERE.parents[1]/'assets/foundry_hive.glb'),
    export_format='GLB',export_vertex_color='ACTIVE',export_yup=True)
