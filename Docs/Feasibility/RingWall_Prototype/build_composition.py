"""构图复刻版：多环交叠 + 塌陷缺口 + 悬空石梁 + 环心逆光 + 分层雾。
对照参考图（近景环带 / 巨环壁 / 双层同心环 / 远景细环 / 逆光太阳）复刻构图关系。
无头 Blender 运行，输出 render_composition.png / composition.blend / stats。
"""
import bpy, bmesh, math, os, json, time, random
from mathutils import Vector, Matrix, Euler

T0 = time.time()
OUT = r"D:\Unity\vr_racing\Docs\Feasibility\RingWall_Prototype"
TEX = os.path.join(OUT, "textures")
PREVIEW = os.environ.get("PV", "0") == "1"
PHASES = {}

def mark(name, t):
    PHASES[name] = round(time.time() - t, 2)

# 出厂场景自带 Cube/Camera/Light，先清空
for _ob in list(bpy.data.objects):
    bpy.data.objects.remove(_ob, do_unlink=True)
for _me in list(bpy.data.meshes):
    bpy.data.meshes.remove(_me)

# ---------------------------------------------------------------- 材质
t = time.time()
p_base = os.path.join(TEX, "T_Stone_BaseColor.png")
p_rough = os.path.join(TEX, "T_Stone_Roughness.png")
p_norm = os.path.join(TEX, "T_Stone_Normal.png")

mat_stone = bpy.data.materials.new("M_RingStone")
mat_stone.use_nodes = True
_nt = mat_stone.node_tree
_bsdf = _nt.nodes.get("Principled BSDF")
_bsdf.inputs["Metallic"].default_value = 0.0
_bsdf.inputs["Roughness"].default_value = 0.86
if "Specular IOR Level" in _bsdf.inputs:
    _bsdf.inputs["Specular IOR Level"].default_value = 0.28

if os.path.exists(p_base):
    _t = _nt.nodes.new("ShaderNodeTexImage")
    _t.image = bpy.data.images.load(p_base)
    _t.extension = 'REPEAT'
    # 巨石整体压暗：远景靠剪影，不靠亮度
    _dk = _nt.nodes.new("ShaderNodeMixRGB")
    _dk.blend_type = 'MULTIPLY'
    _dk.inputs["Fac"].default_value = 1.0
    _dk.inputs["Color2"].default_value = (0.38, 0.39, 0.42, 1.0)
    _nt.links.new(_t.outputs["Color"], _dk.inputs["Color1"])
    _nt.links.new(_dk.outputs["Color"], _bsdf.inputs["Base Color"])
    _r = _nt.nodes.new("ShaderNodeTexImage")
    _r.image = bpy.data.images.load(p_rough)
    _r.image.colorspace_settings.name = 'Non-Color'
    _nt.links.new(_r.outputs["Color"], _bsdf.inputs["Roughness"])
    _n = _nt.nodes.new("ShaderNodeTexImage")
    _n.image = bpy.data.images.load(p_norm)
    _n.image.colorspace_settings.name = 'Non-Color'
    _nm = _nt.nodes.new("ShaderNodeNormalMap")
    _nm.inputs["Strength"].default_value = 0.8
    _nt.links.new(_n.outputs["Color"], _nm.inputs["Color"])
    _nt.links.new(_nm.outputs["Normal"], _bsdf.inputs["Normal"])
else:
    _bsdf.inputs["Base Color"].default_value = (0.30, 0.30, 0.31, 1.0)

mat_dark = bpy.data.materials.new("M_Silhouette")
mat_dark.use_nodes = True
mat_dark.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.02, 0.022, 0.025, 1.0)
mat_dark.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.95
mark("materials", t)

# ---------------------------------------------------------------- 几何工具
t = time.time()

def prof_rect(w, h):
    """截面：径向厚 w、轴向高 h 的矩形。"""
    return [(-w * 0.5, -h * 0.5), (w * 0.5, -h * 0.5), (w * 0.5, h * 0.5), (-w * 0.5, h * 0.5)]

def prof_stepped(w, h, steps=6, inset=0.55):
    """截面：外侧面做成台阶砌层，用于前景环带。"""
    pts = [(-w * 0.5, -h * 0.5), (w * 0.5, -h * 0.5)]
    for k in range(1, steps + 1):
        x = w * 0.5 - inset * k
        z = -h * 0.5 + h * k / steps
        pts.append((x, z))
    pts.append((-w * 0.5, h * 0.5))
    return pts

def sweep(name, radius, profile, center, rot, seg=144, arc=math.tau, start=0.0,
          jitter=0.0, break_cols=0, tex_scale=1.0 / 32.0):
    """把二维截面沿圆周扫掠成环带；arc < 2π 时按残缺段处理（带端面）。"""
    full = abs(arc - math.tau) < 1e-5
    ncol = seg if full else seg + 1
    npro = len(profile)
    mat = Matrix.Translation(Vector(center)) @ Euler(rot, 'XYZ').to_matrix().to_4x4()

    vlen = [0.0]
    for k in range(1, npro + 1):
        a = profile[k % npro]
        b = profile[k - 1]
        vlen.append(vlen[-1] + math.hypot(a[0] - b[0], a[1] - b[1]))

    verts = []
    for c in range(ncol):
        ang = start + arc * c / seg
        ca, sa = math.cos(ang), math.sin(ang)
        for dr, dz in profile:
            rr = radius + dr
            verts.append(mat @ Vector((rr * ca, rr * sa, dz)))

    # 断口：端部顶点随机错位，做出被掰断的毛边
    if jitter > 0.0 and not full:
        rng = random.Random(name)
        cols = list(range(break_cols)) + list(range(ncol - break_cols, ncol))
        for c in cols:
            for k in range(npro):
                i = c * npro + k
                verts[i] += Vector((rng.uniform(-1, 1), rng.uniform(-1, 1),
                                    rng.uniform(-1, 1))) * jitter

    faces, uvs = [], []
    ucol = [(radius * arc * c / seg) * tex_scale for c in range(ncol)]
    nseg = seg if full else seg - 1
    for c in range(nseg):
        c2 = (c + 1) % ncol
        for k in range(npro):
            k2 = (k + 1) % npro
            faces.append((c * npro + k, c * npro + k2, c2 * npro + k2, c2 * npro + k))
            uvs.append(((ucol[c], vlen[k] * tex_scale), (ucol[c], vlen[k + 1] * tex_scale),
                        (ucol[c2], vlen[k + 1] * tex_scale), (ucol[c2], vlen[k] * tex_scale)))
    if not full:
        faces.append(tuple(range(npro - 1, -1, -1)))
        uvs.append(tuple((0.0, vlen[k] * tex_scale) for k in range(npro - 1, -1, -1)))
        base = (ncol - 1) * npro
        faces.append(tuple(base + k for k in range(npro)))
        uvs.append(tuple((ucol[-1], vlen[k] * tex_scale) for k in range(npro)))

    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
    uv = me.uv_layers.new(name="UVMap")
    for fi, poly in enumerate(me.polygons):
        for li, uvco in zip(poly.loop_indices, uvs[fi]):
            uv.data[li].uv = uvco

    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    ob.data.materials.append(mat_stone)

    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()
    return ob

def ring_point(radius, profile_pt, center, rot, ang):
    """取环带上某角度、某截面点的世界坐标（用于摆放人形、接头）。"""
    mat = Matrix.Translation(Vector(center)) @ Euler(rot, 'XYZ').to_matrix().to_4x4()
    ca, sa = math.cos(ang), math.sin(ang)
    dr, dz = profile_pt
    rr = radius + dr
    return mat @ Vector((rr * ca, rr * sa, dz))

def beam(name, p0, p1, w, h):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(p0 + p1) * 0.5)
    ob = bpy.context.object
    ob.name = name
    ob.scale = (d.length, w, h)
    ob.rotation_mode = 'QUATERNION'
    ob.rotation_quaternion = d.to_track_quat('X', 'Z')
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    ob.data.materials.append(mat_stone)
    ob.select_set(False)
    return ob

def figure(name, base, ang_face=0.0, height=1.75):
    """极简人形剪影：锥台身体 + 球头，只为给出 1.75 m 尺度参照。"""
    bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.26, radius2=0.15,
                                    depth=height * 0.80, location=(0, 0, 0))
    body = bpy.context.object
    bpy.ops.mesh.primitive_uv_sphere_add(segments=10, ring_count=6, radius=0.13,
                                        location=(0, 0, height * 0.80 * 0.5 + 0.16))
    head = bpy.context.object
    bpy.ops.object.select_all(action='DESELECT')
    body.select_set(True)
    head.select_set(True)
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.join()
    ob = bpy.context.object
    ob.name = name
    ob.location = base
    ob.rotation_euler = (0.0, 0.0, ang_face)
    ob.data.materials.append(mat_dark)
    ob.select_set(False)
    return ob

objects = []

# ---------------------------------------------------------------- 环体布局（米）
# 相机在 (0,-30,46)，沿 +Y 看；太阳在很远 +Y、高处，形成环心逆光。

# 1) 前景环带：窄、带台阶砌层，扫过画面左下 → 中部
DECK_C = (40.0, 172.0, 24.0)
DECK_R = 132.0
DECK_ROT = (math.radians(-6.0), math.radians(12.0), math.radians(-24.0))
DECK_PROF = prof_stepped(15.0, 9.0, steps=6, inset=0.5)
deck = sweep("R_Deck", DECK_R, DECK_PROF, DECK_C, DECK_ROT, seg=200)
objects.append(deck)

# 2) 巨环壁（中左，斜插，322° 带塌陷缺口）
#    相机必须站在环外（距离 > 半径）才读得出"环"，否则看到的是绕在身边的带子
BIG_C = (-520.0, 1050.0, 420.0)
BIG_R = 430.0
BIG_ROT = (math.radians(62.0), math.radians(8.0), math.radians(-16.0))
big = sweep("R_BigWall", BIG_R, prof_rect(90.0, 110.0), BIG_C, BIG_ROT,
            seg=220, arc=math.radians(318.0), start=math.radians(160.0),
            jitter=5.0, break_cols=2)
objects.append(big)

# 3) 右侧双层同心环（近正对镜头）
CON_C = (690.0, 1300.0, 330.0)
CON_ROT = (math.radians(82.0), math.radians(-20.0), math.radians(4.0))
outer = sweep("R_Concentric_Outer", 290.0, prof_rect(58.0, 78.0), CON_C, CON_ROT, seg=200)
inner = sweep("R_Concentric_Inner", 198.0, prof_rect(28.0, 38.0), CON_C, CON_ROT, seg=160)
objects += [outer, inner]

# 4) 中景完整大环（环心正对太阳）
MID_C = (30.0, 1500.0, 400.0)
MID_ROT = (math.radians(70.0), math.radians(-4.0), math.radians(9.0))
mid = sweep("R_Mid", 380.0, prof_rect(64.0, 86.0), MID_C, MID_ROT, seg=220)
objects.append(mid)

# 5) 远景细环：被雾吞掉，只剩淡影
distant_specs = [
    ("R_Far_A", (-820.0, 2750.0, 760.0), 220.0, (math.radians(70.0), math.radians(10.0), 0.0), 12.0, 16.0),
    ("R_Far_B", (560.0, 3050.0, 700.0), 250.0, (math.radians(84.0), math.radians(-20.0), 0.0), 10.0, 14.0),
    ("R_Far_C", (1420.0, 2800.0, 820.0), 170.0, (math.radians(62.0), math.radians(24.0), 0.0), 11.0, 15.0),
]
for nm, c, r, rot, w, h in distant_specs:
    objects.append(sweep(nm, r, prof_rect(w, h), c, rot, seg=110))

# 6) 横跨并悬空的石梁
beam_specs = [
    ((-820.0, 700.0, 760.0), (-320.0, 1200.0, 300.0), 44.0, 32.0),
    ((-240.0, 900.0, 720.0), (460.0, 1360.0, 340.0), 36.0, 26.0),
    ((420.0, 980.0, 250.0), (900.0, 1360.0, 470.0), 32.0, 23.0),
    ((-880.0, 1380.0, 830.0), (-440.0, 980.0, 250.0), 34.0, 25.0),
]
for i, (a, b, w, h) in enumerate(beam_specs):
    objects.append(beam(f"B_Beam_{i:02d}", a, b, w, h))

# 7) 两个人形尺度参照，站在前景环带上
for i, da in enumerate((-1.6, 1.6)):
    p = ring_point(DECK_R, (0.0, 4.5), DECK_C, DECK_ROT, math.radians(250.0) + math.radians(da * 0.5))
    objects.append(figure(f"Fig_{i}", p, ang_face=math.radians(-24.0)))

mark("geometry", t)

# ---------------------------------------------------------------- 场景 / 相机 / 光
t = time.time()
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 24 if PREVIEW else 72
scene.cycles.use_adaptive_sampling = True
scene.cycles.adaptive_threshold = 0.02
scene.cycles.use_denoising = True
scene.cycles.max_bounces = 8
scene.render.resolution_x = 800 if PREVIEW else 1600
scene.render.resolution_y = 450 if PREVIEW else 900
scene.render.resolution_percentage = 100
scene.render.film_transparent = False
try:
    scene.view_settings.view_transform = 'AgX'
except Exception:
    scene.view_settings.view_transform = 'Filmic'
for _look in ('AgX - Medium High Contrast', 'Medium High Contrast', 'None'):
    try:
        scene.view_settings.look = _look
        break
    except Exception:
        continue
scene.view_settings.exposure = 0.10

SUN_DIR = Vector((0.09, 0.95, 0.30)).normalized()

cam_data = bpy.data.cameras.new("Cam")
cam_data.lens = 28.0
cam_data.clip_start = 0.5
cam_data.clip_end = 40000.0
cam = bpy.data.objects.new("Cam", cam_data)
bpy.context.collection.objects.link(cam)
cam.location = Vector((0.0, -30.0, 46.0))
cam_target = Vector((-20.0, 900.0, 210.0))
cam.rotation_euler = (cam_target - cam.location).to_track_quat('-Z', 'Y').to_euler()
scene.camera = cam

# 天空：冷灰青渐变 + 太阳方向亮斑
world = bpy.data.worlds.new("World")
world.use_nodes = True
wnt = world.node_tree
wnt.nodes.clear()
wout = wnt.nodes.new("ShaderNodeOutputWorld")
wbg = wnt.nodes.new("ShaderNodeBackground")
wtc = wnt.nodes.new("ShaderNodeTexCoord")
wsep = wnt.nodes.new("ShaderNodeSeparateXYZ")
wmap = wnt.nodes.new("ShaderNodeMapRange")
wmap.inputs["From Min"].default_value = -0.10
wmap.inputs["From Max"].default_value = 0.85
wramp = wnt.nodes.new("ShaderNodeValToRGB")
wramp.color_ramp.elements[0].position = 0.0
wramp.color_ramp.elements[0].color = (0.56, 0.63, 0.67, 1.0)
wramp.color_ramp.elements[1].position = 1.0
wramp.color_ramp.elements[1].color = (0.09, 0.14, 0.20, 1.0)
wnt.links.new(wtc.outputs["Generated"], wsep.inputs[0])
wnt.links.new(wsep.outputs["Z"], wmap.inputs["Value"])
wnt.links.new(wmap.outputs["Result"], wramp.inputs["Fac"])

# 太阳方向的辉光（与天空混合）
wdot = wnt.nodes.new("ShaderNodeVectorMath")
wdot.operation = 'DOT_PRODUCT'
wdot.inputs[1].default_value = SUN_DIR
wnt.links.new(wtc.outputs["Generated"], wdot.inputs[0])
wpow = wnt.nodes.new("ShaderNodeMath")
wpow.operation = 'POWER'
wpow.inputs[1].default_value = 2.5
wnt.links.new(wdot.outputs["Value"], wpow.inputs[0])
wmix = wnt.nodes.new("ShaderNodeMixRGB")
wmix.blend_type = 'MIX'
wmix.inputs["Fac"].default_value = 0.0
wmix.inputs["Color2"].default_value = (1.40, 1.36, 1.28, 1.0)
wnt.links.new(wramp.outputs["Color"], wmix.inputs["Color1"])
wnt.links.new(wpow.outputs["Value"], wmix.inputs["Fac"])
wnt.links.new(wmix.outputs["Color"], wbg.inputs["Color"])
wbg.inputs["Strength"].default_value = 1.15
wnt.links.new(wbg.outputs[0], wout.inputs["Surface"])
scene.world = world

# 逆光太阳：灯 + 可见日盘
sun_data = bpy.data.lights.new("Sun", 'SUN')
sun_data.energy = 4.6
sun_data.angle = math.radians(1.2)
sun_data.color = (1.0, 0.95, 0.86)
sun = bpy.data.objects.new("Sun", sun_data)
bpy.context.collection.objects.link(sun)
sun.location = SUN_DIR * 8000.0
sun.rotation_euler = (-SUN_DIR).to_track_quat('-Z', 'Y').to_euler()

bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=620.0,
                                    location=SUN_DIR * 9000.0)
disc = bpy.context.object
disc.name = "SunDisc"
m_disc = bpy.data.materials.new("M_SunDisc")
m_disc.use_nodes = True
dnt = m_disc.node_tree
dnt.nodes.clear()
dout = dnt.nodes.new("ShaderNodeOutputMaterial")
dem = dnt.nodes.new("ShaderNodeEmission")
dem.inputs["Color"].default_value = (1.0, 0.96, 0.88, 1.0)
dem.inputs["Strength"].default_value = 60.0
dnt.links.new(dem.outputs[0], dout.inputs["Surface"])
disc.data.materials.append(m_disc)
disc.visible_shadow = False

# 补光：极弱的天空反弹，避免环体全黑
fill_data = bpy.data.lights.new("Fill", 'SUN')
fill_data.energy = 0.45
fill_data.angle = math.radians(40.0)
fill_data.color = (0.55, 0.68, 0.82)
fill_data.use_shadow = False
fill = bpy.data.objects.new("Fill", fill_data)
bpy.context.collection.objects.link(fill)
fill.rotation_euler = (Vector((-0.3, -0.5, 0.8)).normalized()).to_track_quat('-Z', 'Y').to_euler()

# 分层雾：自下而上三层叠加 + 一层极薄全局霾
# 高度衰减雾：单个体积，密度 = base·exp(-z/h) + 常数霾。
# 用叠板做"分层"会在近水平视线里穿行上千米、把画面糊白，指数衰减才是自下而上的分层。
def fog_material(name, base_density, haze_density, color, aniso, height=120.0, top=1200.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["Generated"], sep.inputs[0])
    # Generated.Z 是 0..1，乘体积高度还原成米
    mz = nt.nodes.new("ShaderNodeMath")
    mz.operation = 'MULTIPLY'
    mz.inputs[1].default_value = top
    nt.links.new(sep.outputs["Z"], mz.inputs[0])
    # -z/h
    md = nt.nodes.new("ShaderNodeMath")
    md.operation = 'MULTIPLY'
    md.inputs[1].default_value = -1.0 / height
    nt.links.new(mz.outputs[0], md.inputs[0])
    # e^(-z/h)
    me = nt.nodes.new("ShaderNodeMath")
    me.operation = 'POWER'
    me.inputs[0].default_value = 2.718281828
    nt.links.new(md.outputs[0], me.inputs[1])
    ms = nt.nodes.new("ShaderNodeMath")
    ms.operation = 'MULTIPLY_ADD'
    ms.inputs[1].default_value = base_density
    ms.inputs[2].default_value = haze_density
    nt.links.new(me.outputs[0], ms.inputs[0])
    nt.links.new(ms.outputs[0], pv.inputs["Density"])
    pv.inputs["Color"].default_value = color
    pv.inputs["Anisotropy"].default_value = aniso
    nt.links.new(pv.outputs[0], out.inputs["Volume"])
    return m

bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 2400.0, 600.0))
atmo = bpy.context.object
atmo.name = "Atmo_Haze"
atmo.scale = (9000.0, 9000.0, 1200.0)
atmo.data.materials.append(fog_material("M_Atmo", 0.0040, 0.00010,
                                        (0.45, 0.52, 0.58, 1.0), 0.35,
                                        height=22.0, top=1200.0))
atmo.visible_shadow = False

mark("scene_setup", t)

# ---------------------------------------------------------------- 统计 / 渲染
t = time.time()
deps = bpy.context.evaluated_depsgraph_get()
stats = {"rings": {}, "beams": len(beam_specs), "fog": "single exp-height volume"}
total = 0
for ob in objects:
    ev = ob.evaluated_get(deps)
    me = ev.to_mesh()
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    stats["rings"][ob.name] = {"verts": len(me.vertices), "tris": tris}
    total += tris
    ev.to_mesh_clear()
stats["total_tris"] = total
stats["camera"] = {"lens_mm": cam_data.lens, "pos": list(cam.location),
                   "target": list(cam_target), "res": f"{scene.render.resolution_x}x{scene.render.resolution_y}"}
mark("stats", t)

t = time.time()
suffix = "_preview" if PREVIEW else ""
scene.render.filepath = os.path.join(OUT, f"render_composition{suffix}.png")
bpy.ops.render.render(write_still=True)
mark("render", t)

t = time.time()
if not PREVIEW:
    blend_path = os.path.join(OUT, "composition.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    stats["blend"] = blend_path
else:
    blend_path = None
mark("save", t)

stats["timings_sec"] = PHASES
stats["render"] = scene.render.filepath
with open(os.path.join(OUT, "stats_composition.json"), "w", encoding="utf-8") as f:
    json.dump(stats, f, indent=2, ensure_ascii=False)
print("STATS_JSON_START")
print(json.dumps(stats, indent=2, ensure_ascii=False))
print("STATS_JSON_END")
