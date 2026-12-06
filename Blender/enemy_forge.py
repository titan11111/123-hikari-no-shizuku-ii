# Day123 敵の立体化工房。部品の表 → モデル → 三面図(正面・横・背面)。
# 座標: x=右, y=奥(正面は -y), z=上。 部品 = (形, 材質, 位置, 大きさ, 回転度)
import bpy, bmesh, math, os
from mathutils import Vector
ROOT = os.path.dirname(os.path.abspath(__file__)) if '__file__' in globals() else FORGE_DIR

def mat(name, rgb, glow=0.0, metal=0.0, rough=0.6):
    m = bpy.data.materials.get('D123_' + name) or bpy.data.materials.new('D123_' + name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.bl_idname == 'ShaderNodeBsdfPrincipled')
    c = tuple((v / 255) ** 2.2 for v in rgb) + (1,)
    b.inputs['Base Color'].default_value = c
    b.inputs['Metallic'].default_value = metal
    b.inputs['Roughness'].default_value = rough
    b.inputs['Emission Color'].default_value = c
    b.inputs['Emission Strength'].default_value = glow
    return m

def palette():
    P = dict(white=(232,230,240), cream=(226,208,170), gold=(201,160,70), brown=(92,58,38), dark=(46,42,62), stone=(112,112,134),
             teal=(64,128,140), red=(190,52,50), green=(48,96,56), bark=(104,74,48), violet=(140,100,190), skin=(236,200,170), steel=(178,184,204))
    M = {k: mat(k, v, metal=.8 if k in ('gold','steel') else 0, rough=.35 if k in ('gold','steel') else .65) for k, v in P.items()}
    M.update(eye=mat('eye',(255,70,60),5), cyan=mat('cyan',(90,230,220),4), amber=mat('amber',(255,190,60),3), black=mat('black',(14,12,18)))
    return M

def part(shape, material, loc, size, rot=(0,0,0), parent=None, bevel=True):
    bm = bmesh.new()
    if shape == 'box': bmesh.ops.create_cube(bm, size=1)
    elif shape == 'ball': bmesh.ops.create_icosphere(bm, subdivisions=3, radius=.5)
    elif shape == 'cone': bmesh.ops.create_cone(bm, cap_ends=True, segments=12, radius1=.5, radius2=0, depth=1)
    elif shape == 'tube': bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=.5, radius2=.5, depth=1)
    elif shape == 'ring':
        R, r = .5, .06
        vs = [[bm.verts.new(((R + r*math.cos(b))*math.cos(a), r*math.sin(b), (R + r*math.cos(b))*math.sin(a)))
               for b in [j*math.tau/8 for j in range(8)]] for a in [i*math.tau/32 for i in range(32)]]
        for i in range(32):
            for j in range(8): bm.faces.new((vs[i][j], vs[(i+1)%32][j], vs[(i+1)%32][(j+1)%8], vs[i][(j+1)%8]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(shape); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(shape, me); me.materials.append(material)
    for v in me.vertices: v.co = Vector((v.co.x*size[0], v.co.y*size[1], v.co.z*size[2]))
    o.location = loc; o.rotation_euler = [math.radians(a) for a in rot]; o.parent = parent
    bpy.context.scene.collection.objects.link(o)
    if bevel and shape in ('box','tube'):
        m = o.modifiers.new('bevel', 'BEVEL'); m.width = min(size)*.18; m.segments = 2
    return o

def eyes(M, add, y, z, gap=.18, color='eye', s=.1):
    for x in (-gap, gap): add('ball', color, (x, y, z), (s, s, s))

def wings(M, add, z, color, span=1.0, y=.12):
    for sx in (-1, 1):
        for k in range(4):
            add('box', color, (sx*(.34 + k*span*.17), y, z + .12 - k*.03), (span*.2, .07, .46 - k*.09), (0, sx*(-18 - k*9), 0))

def bird(M, a):
    a('ball','brown',(0,0,.7),(.7,.62,.85)); a('ball','white',(0,-.04,1.25),(.5,.5,.48)); a('cone','gold',(0,-.38,1.2),(.2,.2,.42),(90,0,0))
    eyes(M,a,-.25,1.32,.12,'black',.08); wings(M,a,.85,'brown',.9); a('cone','brown',(0,.45,.45),(.35,.2,.6),(-115,0,0))
    for x in (-.17,.17): a('tube','gold',(x,0,.17),(.09,.09,.34)); a('box','gold',(x,-.08,.03),(.14,.28,.06))
def fish(M, a):
    a('ball','teal',(0,0,.8),(.62,1.15,.58)); a('ball','white',(0,-.05,.68),(.5,.95,.34)); a('cone','teal',(0,.75,.8),(.18,.62,.42),(90,0,0))
    a('cone','teal',(0,.1,1.18),(.1,.5,.34)); eyes(M,a,-.42,.9,.24,'white',.17); eyes(M,a,-.5,.9,.24,'black',.07)
    for x in (-.15,.15): a('tube','skin',(x,0,.3),(.12,.12,.5)); a('box','skin',(x,-.07,.05),(.17,.28,.1))
def cherub(M, a):
    a('ball','skin',(0,0,1.15),(.62,.6,.58)); a('ball','gold',(0,.05,1.33),(.66,.62,.34)); a('ring','amber',(0,0,1.68),(.55,1,.55),(90,0,0))
    a('ball','white',(0,0,.7),(.5,.45,.52)); wings(M,a,.9,'white',1.1); eyes(M,a,-.29,1.15,.13,'black',.08)
    for x in (-.14,.14): a('ball','skin',(x,0,.4),(.18,.2,.3))
def guard(M, a):
    for x in (-.18,.18): a('box','steel',(x,0,.35),(.22,.26,.7))
    a('box','white',(0,0,1.05),(.68,.42,.75)); a('box','gold',(0,0,.72),(.72,.46,.1)); a('ball','white',(0,0,1.65),(.46,.46,.5))
    a('box','dark',(0,-.22,1.68),(.32,.06,.08)); a('ring','amber',(0,0,2.08),(.55,1,.55),(90,0,0))
    a('tube','bark',(.52,-.1,1.05),(.07,.07,2.0)); a('cone','gold',(.52,-.1,2.22),(.2,.2,.36)); a('box','gold',(-.5,-.18,1.0),(.42,.1,.62))
def ophan(M, a):
    for k, r in enumerate(((0,0,0),(0,0,60),(0,0,-60))): a('ring','gold',(0,0,.95),(1.4-k*.14,1.4,1.4-k*.14),r)
    a('ball','white',(0,0,.95),(.5,.5,.5)); a('ball','cyan',(0,-.24,.95),(.22,.1,.22)); a('ball','black',(0,-.3,.95),(.09,.05,.09))
    for i in range(10):
        t = i*math.tau/10; a('ball','amber',(.7*math.cos(t),0,.95+.7*math.sin(t)),(.12,.12,.12))
def crawler(M, a):
    a('box','bark',(0,0,.5),(.8,1.25,.45)); a('box','gold',(0,0,.75),(.55,1.0,.12))
    for k in range(3): a('box','dark',(0,-.3+k*.32,.84),(.7,.12,.1))
    a('box','dark',(0,-.68,.46),(.55,.16,.34)); eyes(M,a,-.77,.52,.15,'cyan',.13)
    for x in (-.48,.48):
        for y in (-.4,0,.4): a('tube','dark',(x,y,.22),(.11,.11,.5),(0,35 if x>0 else -35,0))
def moth(M, a):
    a('ball','dark',(0,0,.85),(.26,.3,.85)); eyes(M,a,-.15,1.2,.09,'amber',.13)
    for sx in (-1,1):
        a('ball','violet',(sx*.55,.04,1.12),(.82,.08,.62),(0,sx*-25,0)); a('ball','violet',(sx*.42,.04,.58),(.55,.08,.45),(0,sx*25,0))
        a('ball','amber',(sx*.6,-.02,1.15),(.2,.04,.2)); a('tube','gold',(sx*.13,0,1.48),(.03,.03,.42),(0,sx*28,0))
def sentinel(M, a):
    a('ball','bark',(0,0,1.0),(.9,.9,.9)); a('ring','gold',(0,0,1.0),(1.08,1.3,1.08)); a('ball','black',(0,-.4,1.0),(.46,.18,.46))
    a('ball','cyan',(0,-.48,1.0),(.24,.1,.24)); a('cone','dark',(0,0,1.6),(.25,.25,.34)); a('cone','dark',(0,0,.4),(.25,.25,.34),(180,0,0))
    for x in (-.62,.62): a('box','gold',(x,0,1.0),(.2,.3,.16))
def gargoyle(M, a):
    a('box','stone',(0,0,.75),(.75,.55,.7)); a('ball','stone',(0,-.08,1.3),(.58,.55,.5)); eyes(M,a,-.34,1.34,.13)
    for x in (-.22,.22): a('cone','dark',(x,-.02,1.65),(.14,.14,.36),(0,x*90,0)); a('box','stone',(x*1.3,-.05,.24),(.24,.34,.48))
    for sx in (-1,1):
        for k in range(3): a('cone','dark',(sx*(.55+k*.2),.28,1.05+k*.12),(.24,.07,.8-k*.1),(0,sx*(35+k*18),0))
    a('box','white',(-.1,-.33,1.15),(.06,.05,.1)); a('box','white',(.1,-.33,1.15),(.06,.05,.1))
def inugami(M, a):
    a('ball','white',(0,.1,.65),(.55,1.15,.55)); a('ball','white',(0,-.55,.95),(.52,.5,.48)); a('box','white',(0,-.82,.88),(.24,.3,.2))
    a('ball','black',(0,-.98,.92),(.1,.1,.08)); eyes(M,a,-.77,1.05,.14,'eye',.08)
    for x in (-.17,.17):
        a('cone','white',(x,-.5,1.32),(.18,.14,.34)); a('cone','red',(x,-.54,1.3),(.09,.06,.2))
        for y in (-.28,.46): a('tube','white',(x,y,.22),(.14,.14,.46))
    a('ring','red',(0,-.38,.78),(.5,1.4,.5),(0,0,0))
    for k in range(4): a('ball','cyan' if k==3 else 'white',(0,.72+k*.2,.8+k*.14),(.24-k*.02,)*3)
def totem(M, a):
    a('box','dark',(0,0,.1),(.95,.7,.2))
    for i,(z,c) in enumerate(((.46,'teal'),(.98,'red'),(1.52,'cream'))):
        a('box',c,(0,0,z),(.66,.55,.48)); eyes(M,a,-.29,z+.07,.16,'black' if i==2 else 'amber',.13); a('box','black',(0,-.29,z-.12),(.34,.04,.08))
        a('box','gold',(0,0,z+.26),(.74,.6,.06))
    for sx in (-1,1): a('box','red',(sx*.58,0,1.58),(.52,.14,.22),(0,sx*-12,0)); a('box','gold',(sx*.86,0,1.68),(.12,.16,.28))
    a('ring','gold',(0,0,2.05),(.36,1,.36))
def treant(M, a):
    a('tube','bark',(0,0,.85),(.7,.6,1.3)); 
    for x in (-.28,.28): a('cone','bark',(x*1.3,0,.18),(.36,.4,.5))
    for sx in (-1,1):
        a('tube','bark',(sx*.55,0,1.1),(.16,.16,.75),(0,sx*55,0)); a('ball','green',(sx*.86,0,1.32),(.4,.36,.34))
    for p,s in (((0,0,1.85),.8),((-.42,0,1.65),.55),((.42,0,1.65),.55),((0,.2,2.15),.5)): a('ball','green',p,(s,s*.8,s*.75))
    eyes(M,a,-.3,1.15,.15,'cyan',.12); a('box','black',(0,-.3,.82),(.3,.08,.22))
    for x in (-.08,.08): a('cone','cream',(x,-.34,.9),(.07,.05,.11),(180,0,0))

ENEMIES = [bird, fish, cherub, guard, ophan, crawler, moth, sentinel, gargoyle, inugami, totem, treant]

def clear():
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)

def build(fn, M, at=(0,0,0), turn=0):
    root = bpy.data.objects.new(fn.__name__, None); bpy.context.scene.collection.objects.link(root)
    root.location = at; root.rotation_euler.z = math.radians(turn)
    fn(M, lambda shape, color, loc, size, rot=(0,0,0): part(shape, M[color], loc, size, rot, root))
    return root

def studio(cx, cz, width, height, px=220):
    sc = bpy.context.scene
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(cam)
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = max(width, height); cam.location = (cx, -30, cz); cam.rotation_euler = (math.radians(90),0,0); sc.camera = cam
    for name, e, rot, col in (('key',3.0,(50,0,-35),(1,.93,.85)), ('fill',1.0,(70,0,50),(.7,.75,1)), ('rim',3.5,(-55,0,20),(.5,.65,1))):
        l = bpy.data.objects.new(name, bpy.data.lights.new(name,'SUN')); sc.collection.objects.link(l)
        l.data.energy = e; l.data.color = col; l.rotation_euler = [math.radians(a) for a in rot]
    w = sc.world or bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
    bg = next(n for n in w.node_tree.nodes if n.bl_idname == 'ShaderNodeBackground')
    bg.inputs['Color'].default_value = (.03,.027,.05,1); bg.inputs['Strength'].default_value = 1
    sc.render.resolution_x, sc.render.resolution_y = int(width*px), int(height*px)
    sc.view_settings.view_transform = 'Standard'

def run(group=6):
    """6体ずつ1枚の三面図にし、1体ずつFBXも書き出す。"""
    out = os.path.join(ROOT, 'sheets'); fbx = os.path.join(ROOT, 'fbx'); os.makedirs(out, exist_ok=True); os.makedirs(fbx, exist_ok=True)
    W, H = 3.0, 2.6
    for page in range((len(ENEMIES)+group-1)//group):
        clear(); M = palette(); part_list = ENEMIES[page*group:(page+1)*group]
        for row, fn in enumerate(part_list):
            for col, turn in enumerate((0, 90, 180)):
                build(fn, M, ((col-1)*W, 0, (len(part_list)-1-row)*H), turn)
        total = len(part_list)*H
        studio(0, total/2-.15, W*3, total, 130)
        bpy.context.scene.render.filepath = os.path.join(out, f'sanmen_{page+1}.png')
        bpy.ops.render.render(write_still=True)
    for fn in ENEMIES:
        clear(); M = palette(); build(fn, M)
        bpy.ops.export_scene.fbx(filepath=os.path.join(fbx, f'D123_{fn.__name__}.fbx'), axis_forward='-Z', axis_up='Y', use_mesh_modifiers=True)
    clear(); M = palette()
    for i, fn in enumerate(ENEMIES): build(fn, M, ((i%4-1.5)*2.4, 0, (2-i//4)*2.6), 25)
    studio(0, 3.4, 9.8, 8.0, 100)
    bpy.context.scene.render.filepath = os.path.join(out, 'lineup.png'); bpy.ops.render.render(write_still=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, 'd123_enemies.blend'))
    print('done', len(ENEMIES))
