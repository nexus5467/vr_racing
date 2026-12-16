"""盘绕石环 v1 —— 用「沿 3D 自由曲线扫掠的扁石带」替代 torus 式圆环。

与 build_composition.py 的差别（针对参考图的三处硬伤）：
  1. 截面从 90x110 的方管 → 24x130 的扁带（宽厚比 ≈ 5:1），远看是"带"不是"管"。
  2. 路径不是正圆切开，而是螺旋上升 + 低频摆动的开口环，首尾不相接；
     两端按 taper 收细成尖，插进地面或别的环里，做出"从岩体里长出来"的断口。
  3. 环与环按链式咬合摆放（A 穿过 B 的孔），而不是各自悬空。
  4. 截面尺寸沿路径做 sin 调制 → 竹节/叠石板的层理节奏，远景剪影就有层次。

无头运行：
  blender -b --factory-startup --python build_winding_rings.py
环境变量：
  PV=1   800x450 / 24spp 快渲，不存 blend（约 20-30 s）
  CAM=hero|drive   英雄仰视 / 驾驶员视角
"""
import bpy, bmesh, math, os, json, time, random
from mathutils import Vector, Matrix, Euler, Quaternion, noise

T0 = time.time()
OUT = r"D:\Unity\vr_racing\Docs\Feasibility\RingWall_Prototype"
TEX = os.path.join(OUT, "textures")
PREVIEW = os.environ.get("PV", "0") == "1"
CAM_MODE = os.environ.get("CAM", "hero")
NOFOG = os.environ.get("NOFOG", "0") == "1"
SUF = os.environ.get("SUF", "")
PHASES = {}
TAU = math.tau


def mark(name, t):
    PHASES[name] = round(time.time() - t, 2)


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
_bsdf.inputs["Roughness"].default_value = 0.90
if "Specular IOR Level" in _bsdf.inputs:
    _bsdf.inputs["Specular IOR Level"].default_value = 0.22

if os.path.exists(p_base):
    _t = _nt.nodes.new("ShaderNodeTexImage")
    _t.image = bpy.data.images.load(p_base)
    _t.extension = 'REPEAT'
    # 整体压暗偏冷：远景靠剪影，不靠亮度
    _dk = _nt.nodes.new("ShaderNodeMixRGB")
    _dk.blend_type = 'MULTIPLY'
    _dk.inputs["Fac"].default_value = 1.0
    _dk.inputs["Color2"].default_value = (0.62, 0.68, 0.76, 1.0)
    _nt.links.new(_t.outputs["Color"], _dk.inputs["Color1"])
    # 贴图对比压到 38%：远景只需要"这是石头"的程度，纹理不能抢轮廓
    _mx = _nt.nodes.new("ShaderNodeMixRGB")
    _mx.blend_type = 'MIX'
    _mx.inputs["Fac"].default_value = 0.45
    _mx.inputs["Color2"].default_value = (0.150, 0.170, 0.195, 1.0)
    _nt.links.new(_dk.outputs["Color"], _mx.inputs["Color1"])
    _nt.links.new(_mx.outputs["Color"], _bsdf.inputs["Base Color"])
    _r = _nt.nodes.new("ShaderNodeTexImage")
    _r.image = bpy.data.images.load(p_rough)
    _r.image.colorspace_settings.name = 'Non-Color'
    _nt.links.new(_r.outputs["Color"], _bsdf.inputs["Roughness"])
    _n = _nt.nodes.new("ShaderNodeTexImage")
    _n.image = bpy.data.images.load(p_norm)
    _n.image.colorspace_settings.name = 'Non-Color'
    _nm = _nt.nodes.new("ShaderNodeNormalMap")
    _nm.inputs["Strength"].default_value = 0.30
    _nt.links.new(_n.outputs["Color"], _nm.inputs["Color"])
    _nt.links.new(_nm.outputs["Normal"], _bsdf.inputs["Normal"])
else:
    _bsdf.inputs["Base Color"].default_value = (0.28, 0.30, 0.33, 1.0)

mat_dark = bpy.data.materials.new("M_Silhouette")
mat_dark.use_nodes = True
mat_dark.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.015, 0.017, 0.020, 1.0)
mat_dark.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.95
mark("materials", t)

# ---------------------------------------------------------------- 几何工具
t = time.time()


def prof_band(thick, width, layers=6, step=0.016, taper_z=0.16):
    """扁带截面，坐标 (dr, dz)：dr = 径向厚度，dz = 沿环轴宽度。

    外侧面（+dr）做成错层台阶，近看是叠石板，远看给剪影加毛边。
    """
    hw = width * 0.5
    ht = thick * 0.5
    pts = [(-ht, -hw), (ht, -hw)]
    # 外侧台阶：自下而上，每层缩进一点，形成层叠
    for k in range(1, layers):
        z = -hw + width * k / layers
        # 每层厚度交替，做出"板"的错落
        w = ht * (1.0 - step * ((k * 7) % 3))
        pts.append((w, z + width * 0.012 * (((k * 5) % 4) - 1.5)))
    pts.append((ht, hw))
    pts.append((-ht, hw))
    # 收尾：内侧平滑回到起点（内面平，因为多数视角看到的是内面）
    pts.append((-ht, -hw + width * taper_z))
    return pts


def catmull_rom(pts, subdiv=6):
    """把稀疏控制点插值成平滑折线，端点重复以保证通过首末点。"""
    if len(pts) < 3:
        return list(pts)
    p = [pts[0]] + list(pts) + [pts[-1]]
    out = []
    for i in range(len(p) - 3):
        p0, p1, p2, p3 = p[i], p[i + 1], p[i + 2], p[i + 3]
        for s in range(subdiv):
            u = s / subdiv
            u2, u3 = u * u, u * u * u
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * u +
                              (2 * p0 - 5 * p1 + 4 * p2 - p3) * u2 +
                              (-p0 + 3 * p1 - 3 * p2 + p3) * u3))
    out.append(p[-2])
    return out


def frames(pts):
    """平行传输框架：沿曲线推进法向，避免 Frenet 在拐点翻转。"""
    n = len(pts)
    tans = []
    for i in range(n):
        if i == 0:
            d = pts[1] - pts[0]
        elif i == n - 1:
            d = pts[-1] - pts[-2]
        else:
            d = pts[i + 1] - pts[i - 1]
        if d.length < 1e-9:
            d = Vector((0, 0, 1))
        tans.append(d.normalized())

    up = Vector((0.0, 0.0, 1.0))
    if abs(tans[0].dot(up)) > 0.94:
        up = Vector((1.0, 0.0, 0.0))
    nrm = (up - tans[0] * up.dot(tans[0])).normalized()
    normals = [nrm]
    for i in range(1, n):
        v = tans[i - 1].cross(tans[i])
        if v.length < 1e-9:
            nn = normals[-1].copy()
        else:
            ang = tans[i - 1].angle(tans[i], 0.0)
            nn = Quaternion(v.normalized(), ang) @ normals[-1]
        nn = (nn - tans[i] * nn.dot(tans[i]))
        if nn.length < 1e-9:
            nn = normals[-1].copy()
        normals.append(nn.normalized())
    bins = [tans[i].cross(normals[i]).normalized() for i in range(n)]
    return tans, normals, bins


def sweep(name, ctrl_pts, prof, smin=0.10, smax=0.30, ridged=0.0,
          tex_scale=1.0 / 620.0, subdiv=4, end_jitter=0.0,
          groove=0.0, groove_gap=22.0, groove_half=2.6, block=0.0, block_len=74.0,
          erode=0.0, erode_freq=0.035):
    """沿控制点扫掠扁带。

    smin / smax —— 首末端截面缩放，做出收尖的断口
    ridged      —— 层理鼓包幅度（0 表示平滑）
    groove      —— 每隔 groove_gap 米切一道深槽的深度（0.18 = 缩进 18%），
                   这是"叠石板"的关键：远看轮廓有锯齿，近看有横向分缝
    """
    pts = catmull_rom([Vector(c) for c in ctrl_pts], subdiv)
    n = len(pts)
    tans, nrms, bins = frames(pts)

    # 弧长参数
    arc = [0.0]
    for i in range(1, n):
        arc.append(arc[-1] + (pts[i] - pts[i - 1]).length)
    total = max(arc[-1], 1e-6)

    vlen = [0.0]
    for k in range(1, len(prof) + 1):
        a, b = prof[k % len(prof)], prof[k - 1]
        vlen.append(vlen[-1] + math.hypot(a[0] - b[0], a[1] - b[1]))

    npro = len(prof)
    rng = random.Random(name)
    blk_rng = random.Random(name + "_blk")
    last_seg = -1
    cur_blk = 1.0
    verts = []
    for i in range(n):
        u = i / (n - 1)
        # 首尾收尖：两端 12% 内做平滑过渡
        if u < 0.12:
            k = smin + (1.0 - smin) * (u / 0.12) ** 1.35
        elif u > 0.88:
            k = smax + (1.0 - smax) * ((1.0 - u) / 0.12) ** 1.35
        else:
            k = 1.0
        # 层理：沿长度方向的低频鼓包，让带子像一节节叠起来的石板
        if ridged > 0.0:
            k *= 1.0 + ridged * math.sin(arc[i] / 21.0 * TAU) * math.sin(arc[i] / 7.3)
        # 拱石分节：每 block_len 米厚度跳变一次，做出"一块块拱石叠起来"的台阶。
        # 比正弦槽更像实物——接缝是断的，节长不等，每节厚度不一。
        kr = 1.0
        kz = 1.0
        if block > 0.0:
            seg = int(arc[i] / block_len)
            if seg != last_seg:
                last_seg = seg
                cur_blk = 1.0 + block * (blk_rng.random() - 0.5)
            kr *= cur_blk
            kz *= 1.0 + (cur_blk - 1.0) * 0.45
        # 细缝：只在节内做很浅的一道，对位块体拼缝
        if groove > 0.0:
            local = arc[i] % groove_gap
            d = min(local, groove_gap - local)
            if d < groove_half:
                f = 1.0 - (d / groove_half)
                kr *= 1.0 - groove * f
                kz *= 1.0 - groove * 0.30 * f
        p, tz, bx = pts[i], nrms[i], bins[i]
        # 注意：nrms 在环平面内路径下等于环轴向，bins 等于径向。
        # 所以 dr（径向壁厚）要乘 bins，dz（轴向带宽）要乘 nrms。
        for dr, dz in prof:
            v = p + bx * (dr * k * kr) + tz * (dz * k * kz)
            # 侵蚀噪声：让轮廓和表面不再是规则的几何体
            if erode > 0.0:
                np_ = noise.noise_vector(v * erode_freq)
                v = v + np_ * (erode * k)
            verts.append(v)

    # 末端毛边
    if end_jitter > 0.0:
        for c0, c1 in ((0, 3), (n - 3, n)):
            for c in range(c0, min(c1, n)):
                for k in range(npro):
                    i = c * npro + k
                    verts[i] += Vector((rng.uniform(-1, 1), rng.uniform(-1, 1),
                                        rng.uniform(-1, 1))) * end_jitter

    faces, uvs = [], []
    for c in range(n - 1):
        u0 = arc[c] * tex_scale
        u1 = arc[c + 1] * tex_scale
        for k in range(npro):
            k2 = (k + 1) % npro
            faces.append((c * npro + k, c * npro + k2, (c + 1) * npro + k2, (c + 1) * npro + k))
            uvs.append(((u0, vlen[k] * tex_scale), (u0, vlen[k + 1] * tex_scale),
                        (u1, vlen[k + 1] * tex_scale), (u1, vlen[k] * tex_scale)))
    # 端面
    faces.append(tuple(range(npro - 1, -1, -1)))
    uvs.append(tuple((0.0, vlen[k] * tex_scale) for k in range(npro - 1, -1, -1)))
    base = (n - 1) * npro
    faces.append(tuple(base + k for k in range(npro)))
    uvs.append(tuple((arc[-1] * tex_scale, vlen[k] * tex_scale) for k in range(npro)))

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

    # 按角度平滑：截面之间平滑过渡，拱石分节的台阶保留硬边。
    # 不做这一步，255 个截面会各留一道硬棱，整条带子看起来像散热片。
    for poly in me.polygons:
        poly.use_smooth = True
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    try:
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(42.0))
    except Exception:
        pass
    ob.select_set(False)
    return ob


def ring_path(radius, sweep_deg, rise=0.0, wob=0.05, wob_n=3.0, wob_z=0.0,
              phase=0.0, steps=40):
    """开口环路径：螺旋上升 + 低频摆动，首尾不相接（开口 sweep_deg < 360）。"""
    pts = []
    for i in range(steps + 1):
        u = i / steps
        a = math.radians(sweep_deg) * u
        r = radius * (1.0 + wob * math.sin(wob_n * a + phase))
        z = rise * u + wob_z * radius * math.sin(1.7 * a + phase * 1.3)
        pts.append(Vector((r * math.cos(a + phase * 0.4),
                           r * math.sin(a + phase * 0.4),
                           z)))
    return pts


def place(pts, center, rot):
    R = Euler(rot, 'XYZ').to_matrix()
    c = Vector(center)
    return [R @ p + c for p in pts]


def figure(name, base, ang_face=0.0, height=1.75):
    """1.75 m 人形剪影，只做尺度参照。"""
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

# ---------------------------------------------------------------- 环体布局
# 尺度：单环半径 150–520 m，壁厚（径向）44–110 m，带宽（轴向）96–230 m。
# 参考赛道 598x526 m 平面 —— 一个环就横跨整个赛道，是"天穹级"远景。
# 三个要素缺一不可：
#   ① 壁厚 : 带宽 ≈ 1 : 2，正面看是宽环带，侧面看是高墙；
#   ② sweep 340–355°，首尾不相接，末端收细插进别的环或地里；
#   ③ 环与环不同轴、不同倾角，互相从对方孔里穿过，才是"藤蔓盘绕"。
D = math.radians


def add_ring(name, R, ctr, rot, sweep_deg, rise, thick, width, wob=0.06,
             phase=0.0, smin=0.15, smax=0.26, groove=0.01226, gap=44.0,
             steps=64, layers=None):
    p = place(ring_path(R, sweep_deg, rise=rise, wob=wob, wob_n=2.6,
                        wob_z=0.010, phase=phase, steps=steps), ctr, rot)
    if layers is None:
        layers = max(4, int(width / 34.0))
    ob = sweep(name, p, prof_band(thick, width, layers=layers),
               smin=smin, smax=smax, ridged=0.024, end_jitter=2.0,
               groove=groove, groove_gap=gap, groove_half=1.4,
               block=0.16, block_len=68.0, erode=width * 0.130, erode_freq=0.028)
    objects.append(ob)
    return p


# --- M 主环：画面中央，正对镜头，环心透光（整个构图的"门"）
m_path = add_ring("M_Arch", 330.0, (30.0, 700.0, 300.0), (D(76.0), D(-4.0), D(-6.0)),
                  344.0, 42.0, 68.0, 100.0, wob=0.095, phase=0.4)

# --- N 同轴组：3 层环沿同一轴后退，半径递减 → 参考图右上的"环中环隧道"
AXIS = Vector((0.30, 0.92, -0.25)).normalized()
_q = Vector((0.0, 0.0, 1.0)).rotation_difference(AXIS)
_br = _q.to_euler()
GRP = Vector((360.0, 990.0, 370.0))
for k, (r, back, th, wd) in enumerate([(305, 0, 64, 94), (214, 250, 46, 66), (148, 460, 34, 46)]):
    c = GRP + AXIS * back + Vector((14 * k - 14.0, 0.0, 11 * k - 11.0))
    rot = (_br.x + D(4.5 * k - 5.0), _br.y + D(3.0 * k - 4.0), _br.z + D(7.0 * k - 6.0))
    add_ring(f"N_Tunnel{k}", r, c, rot, 350.0 - 5 * k, 26.0, th, wd,
             wob=0.078, phase=1.2 + k * 1.1, groove=0.01224, gap=38.0, steps=56)

# --- L 近景带：左侧，半径大、只露一段弧 → 斜穿画面左边界，压住构图
l_path = add_ring("L_Fore", 430.0, (-790.0, 170.0, 120.0), (D(64.0), D(9.0), D(-31.0)),
                  302.0, -64.0, 88.0, 132.0, wob=0.125, phase=2.7,
                  groove=0.01230, gap=52.0, steps=52)

# --- P/Q 远景环：被雾吞掉，只剩剪影层次
add_ring("P_Far", 480.0, (-430.0, 1900.0, 520.0), (D(78.0), D(6.0), D(-25.0)),
         340.0, 72.0, 92.0, 128.0, phase=3.3, groove=0.01224, gap=60.0, steps=48)
add_ring("Q_Far", 520.0, (780.0, 2120.0, 590.0), (D(80.0), D(-11.0), D(31.0)),
         336.0, 62.0, 98.0, 142.0, phase=4.6, groove=0.01224, gap=60.0, steps=48)

# --- K 咬合环：环面与主环垂直（法向水平指向侧方），从主环孔里横穿出去。
#     这一条是"链"的关键——没有它，所有环都朝一个方向，看起来只是一排门。
add_ring("K_Link", 255.0, (128.0, 688.0, 302.0), (D(8.0), D(74.0), D(12.0)),
         332.0, -30.0, 62.0, 92.0, wob=0.080, phase=2.2, smin=0.20, smax=0.24,
         groove=0.02, gap=38.0, steps=48, layers=5)

# --- R/S 断裂残弧：参考图里到处是断掉的环片，比完整环更能读出"塌了"的时间感
add_ring("R_Shard", 240.0, (-560.0, 250.0, 96.0), (D(58.0), D(15.0), D(-44.0)),
         154.0, 0.0, 96.0, 148.0, wob=0.115, phase=3.9, smin=0.34, smax=0.24,
         groove=0.02, gap=42.0, steps=30, layers=5)
add_ring("S_Shard", 330.0, (640.0, 1480.0, 430.0), (D(74.0), D(-22.0), D(56.0)),
         196.0, 46.0, 72.0, 110.0, wob=0.090, phase=5.1, smin=0.26, smax=0.30,
         groove=0.02, gap=46.0, steps=34, layers=5)

# 人形：站在 M 环下缘，给出 330 m 半径的尺度参照
_fp = None
for v in m_path:
    if _fp is None or v.z < _fp.z:
        _fp = v
if _fp is not None:
    objects.append(figure("Fig_0", _fp + Vector((0.0, 0.0, 46.0)), ang_face=D(-10.0)))
    objects.append(figure("Fig_1", _fp + Vector((3.6, 0.0, 46.0)), ang_face=D(-14.0)))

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
scene.view_settings.exposure = 0.02

SUN_DIR = Vector((-0.285, 0.900, 0.330)).normalized()

cam_data = bpy.data.cameras.new("Cam")
cam_data.clip_start = 0.5
cam_data.clip_end = 40000.0
cam = bpy.data.objects.new("Cam", cam_data)
bpy.context.collection.objects.link(cam)
if CAM_MODE == "drive":
    # 驾驶员视角：1.35 m 视高，24 mm，环在 500-900 m 外，下缘沉进地面
    cam_data.lens = 24.0
    cam.location = Vector((0.0, -250.0, 1.35))
    cam_target = Vector((60.0, 800.0, 150.0))
elif CAM_MODE == "top":
    # 俯视布局检查：验证环与环的穿插关系
    cam_data.lens = 35.0
    cam.location = Vector((-200.0, -1500.0, 1100.0))
    cam_target = Vector((80.0, 950.0, 300.0))
else:
    # 英雄仰视：站在环脚，广角，环顶出画
    cam_data.lens = 30.0
    cam.location = Vector((0.0, -360.0, 128.0))
    cam_target = Vector((60.0, 720.0, 320.0))
cam.rotation_euler = (cam_target - cam.location).to_track_quat('-Z', 'Y').to_euler()
scene.camera = cam

world = bpy.data.worlds.new("World")
world.use_nodes = True
wnt = world.node_tree
wnt.nodes.clear()
wout = wnt.nodes.new("ShaderNodeOutputWorld")
wbg = wnt.nodes.new("ShaderNodeBackground")
wtc = wnt.nodes.new("ShaderNodeTexCoord")
wsep = wnt.nodes.new("ShaderNodeSeparateXYZ")
wmap = wnt.nodes.new("ShaderNodeMapRange")
wmap.inputs["From Min"].default_value = -0.18
wmap.inputs["From Max"].default_value = 0.78
wramp = wnt.nodes.new("ShaderNodeValToRGB")
wramp.color_ramp.elements[0].position = 0.0
wramp.color_ramp.elements[0].color = (0.57, 0.70, 0.79, 1.0)
wramp.color_ramp.elements[1].position = 1.0
wramp.color_ramp.elements[1].color = (0.055, 0.125, 0.215, 1.0)
wnt.links.new(wtc.outputs["Generated"], wsep.inputs[0])
wnt.links.new(wsep.outputs["Z"], wmap.inputs["Value"])
wnt.links.new(wmap.outputs["Result"], wramp.inputs["Fac"])

wdot = wnt.nodes.new("ShaderNodeVectorMath")
wdot.operation = 'DOT_PRODUCT'
wdot.inputs[1].default_value = SUN_DIR
wnt.links.new(wtc.outputs["Generated"], wdot.inputs[0])
wpow = wnt.nodes.new("ShaderNodeMath")
wpow.operation = 'POWER'
wpow.inputs[1].default_value = 2.2
wnt.links.new(wdot.outputs["Value"], wpow.inputs[0])
wmix = wnt.nodes.new("ShaderNodeMixRGB")
wmix.blend_type = 'MIX'
wmix.inputs["Fac"].default_value = 0.0
wmix.inputs["Color2"].default_value = (1.70, 1.60, 1.42, 1.0)
wnt.links.new(wramp.outputs["Color"], wmix.inputs["Color1"])
wnt.links.new(wpow.outputs["Value"], wmix.inputs["Fac"])
wnt.links.new(wmix.outputs["Color"], wbg.inputs["Color"])
wbg.inputs["Strength"].default_value = 0.62
wnt.links.new(wbg.outputs[0], wout.inputs["Surface"])
scene.world = world

sun_data = bpy.data.lights.new("Sun", 'SUN')
sun_data.energy = 5.0
sun_data.angle = math.radians(2.6)
sun_data.color = (1.0, 0.94, 0.84)
sun = bpy.data.objects.new("Sun", sun_data)
bpy.context.collection.objects.link(sun)
sun.location = SUN_DIR * 8000.0
sun.rotation_euler = (-SUN_DIR).to_track_quat('-Z', 'Y').to_euler()

bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=12, radius=132.0,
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
dem.inputs["Strength"].default_value = 46.0
dnt.links.new(dem.outputs[0], dout.inputs["Surface"])
disc.data.materials.append(m_disc)
disc.visible_shadow = False

# 光晕：一层半透明发光球，模拟大气散射。没有它，太阳会是个生硬的白色圆片。
bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=16, radius=520.0,
                                    location=SUN_DIR * 9000.0)
halo = bpy.context.object
halo.name = "SunHalo"
m_halo = bpy.data.materials.new("M_SunHalo")
m_halo.use_nodes = True
hnt = m_halo.node_tree
hnt.nodes.clear()
hout = hnt.nodes.new("ShaderNodeOutputMaterial")
hem = hnt.nodes.new("ShaderNodeEmission")
hem.inputs["Color"].default_value = (1.00, 0.92, 0.78, 1.0)
hem.inputs["Strength"].default_value = 1.4
htr = hnt.nodes.new("ShaderNodeBsdfTransparent")
hmix = hnt.nodes.new("ShaderNodeMixShader")
hmix.inputs["Fac"].default_value = 0.32
hnt.links.new(htr.outputs[0], hmix.inputs[1])
hnt.links.new(hem.outputs[0], hmix.inputs[2])
hnt.links.new(hmix.outputs[0], hout.inputs["Surface"])
halo.data.materials.append(m_halo)
halo.visible_shadow = False

fill_data = bpy.data.lights.new("Fill", 'SUN')
fill_data.energy = 5.0
fill_data.angle = math.radians(50.0)
fill_data.color = (0.92, 0.94, 1.0)
fill_data.use_shadow = False
fill = bpy.data.objects.new("Fill", fill_data)
bpy.context.collection.objects.link(fill)
fill.rotation_euler = (Vector((-0.58, -0.68, 0.45)).normalized()).to_track_quat('-Z', 'Y').to_euler()

# 侧逆光：从左后方掠过来，只舔环的受光边缘，把剪影从背景里"剥"出来
rim_data = bpy.data.lights.new("Rim", 'SUN')
rim_data.energy = 4.2
rim_data.angle = math.radians(6.0)
rim_data.color = (0.78, 0.86, 1.0)
rim = bpy.data.objects.new("Rim", rim_data)
bpy.context.collection.objects.link(rim)
rim.rotation_euler = (Vector((-0.86, 0.30, 0.41)).normalized()).to_track_quat('-Z', 'Y').to_euler()


def fog_material(name, density, color, aniso):
    """云海：密度由 3D 噪声调制，做出云团的起伏和空洞，而不是一块均匀的灰。"""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    pv.inputs["Color"].default_value = color
    pv.inputs["Anisotropy"].default_value = aniso

    tc = nt.nodes.new("ShaderNodeTexCoord")
    nz = nt.nodes.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 0.0034
    nz.inputs["Detail"].default_value = 7.0
    nz.inputs["Roughness"].default_value = 0.62
    nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])
    mp = nt.nodes.new("ShaderNodeMapRange")
    mp.inputs["From Min"].default_value = 0.38
    mp.inputs["From Max"].default_value = 0.68
    mp.inputs["To Min"].default_value = 0.02
    mp.inputs["To Max"].default_value = 2.35
    mp.clamp = True
    nt.links.new(nz.outputs["Fac"], mp.inputs["Value"])
    mm = nt.nodes.new("ShaderNodeMath")
    mm.operation = 'MULTIPLY'
    mm.inputs[1].default_value = density
    nt.links.new(mp.outputs["Result"], mm.inputs[0])
    nt.links.new(mm.outputs[0], pv.inputs["Density"])
    nt.links.new(pv.outputs[0], out.inputs["Volume"])
    return m


# 云海模式（英雄图）用 88 m 厚的贴地云；驾驶视角用一层很淡的空气霾，
# 因为车手就在地面，站在云里会整屏发白。
if CAM_MODE == "drive":
    FOG_D, FOG_H, ATM_Y = 0.0011, 620.0, 900.0
else:
    FOG_D, FOG_H, ATM_Y = 0.0180, 88.0, 44.0
bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 900.0, ATM_Y))
atmo = bpy.context.object
atmo.name = "Atmo_Haze"
atmo.scale = (4200.0, 4200.0, FOG_H)
bpy.context.view_layer.objects.active = atmo
atmo.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
atmo.select_set(False)
atmo.data.materials.append(fog_material("M_Atmo", FOG_D, (0.62, 0.72, 0.82, 1.0), 0.36))
atmo.visible_shadow = True
if NOFOG:
    atmo.hide_render = True

# 地面：只是接住环的下缘，颜色压到近黑，避免"悬浮在虚空" 
bpy.ops.mesh.primitive_plane_add(size=12000.0, location=(0, 1200.0, 0.0))
gnd = bpy.context.object
gnd.name = "Ground"
m_gnd = bpy.data.materials.new("M_Ground")
m_gnd.use_nodes = True
_g = m_gnd.node_tree.nodes["Principled BSDF"]
_g.inputs["Base Color"].default_value = (0.082, 0.092, 0.104, 1.0)
_g.inputs["Roughness"].default_value = 0.95
gnd.data.materials.append(m_gnd)

mark("scene_setup", t)

# ---------------------------------------------------------------- 统计 / 渲染
t = time.time()
deps = bpy.context.evaluated_depsgraph_get()
stats = {"rings": {}, "profile": "band 24x132 (thick x width)", "fog": "exp-height volume"}
total = 0
for ob in objects:
    ev = ob.evaluated_get(deps)
    me = ev.to_mesh()
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    stats["rings"][ob.name] = {"verts": len(me.vertices), "tris": tris}
    total += tris
    ev.to_mesh_clear()
stats["total_tris"] = total
stats["camera"] = {"mode": CAM_MODE, "lens_mm": cam_data.lens, "pos": list(cam.location),
                   "target": list(cam_target),
                   "res": f"{scene.render.resolution_x}x{scene.render.resolution_y}"}
mark("stats", t)

t = time.time()
suffix = ("_preview" if PREVIEW else "") + ("" if CAM_MODE == "hero" else "_" + CAM_MODE) + SUF
scene.render.filepath = os.path.join(OUT, f"render_winding{suffix}.png")
bpy.ops.render.render(write_still=True)
mark("render", t)

t = time.time()
if not PREVIEW:
    # 打开 blend 要能直接看见模型，否则用户只会看到一坨灰：
    # ① Atmo_Haze 是 4.2 km 的云海体积盒，Solid 视图下是实心立方体，而相机就在它内部
    #    → 必须用 hide_set（眼睛图标）只关视口，不能设 hide_render，否则渲染没雾；
    # ② 视口 clip_end 默认 1000 m，环在 y=700~2100 处会被整段裁掉；
    # ③ 顺便把视口摆到能一屏看完所有环的位置。
    for _n in ("Atmo_Haze", "SunDisc", "SunHalo"):
        _ob = bpy.data.objects.get(_n)
        if _ob:
            _ob.hide_set(True)
    for _scr in bpy.data.screens:
        for _a in _scr.areas:
            if _a.type != 'VIEW_3D':
                continue
            for _sp in _a.spaces:
                if _sp.type != 'VIEW_3D':
                    continue
                _sp.clip_start = 0.5
                _sp.clip_end = 40000.0
                if _sp.region_3d:
                    _sp.region_3d.view_perspective = 'PERSP'
                    _sp.region_3d.view_location = (30.0, 760.0, 320.0)
                    _sp.region_3d.view_distance = 2100.0
    blend_path = os.path.join(OUT, f"winding_rings{'' if CAM_MODE == 'hero' else '_drive'}.blend")
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    stats["blend"] = blend_path
mark("save", t)

# ---------------------------------------------------------------- 导出 FBX
t = time.time()
if os.environ.get("EXPORT", "0") == "1" and CAM_MODE == "hero":
    for ob in bpy.context.scene.objects:
        ob.select_set(False)
    for ob in objects:
        ob.select_set(True)
    fbx = os.path.join(OUT, "winding_rings.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx,
        use_selection=True,
        object_types={'MESH'},
        apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z',
        axis_up='Y',
        use_mesh_modifiers=True,
        mesh_smooth_type='FACE',
        bake_space_transform=True,
        path_mode='COPY',
        embed_textures=False,
    )
    stats["fbx"] = fbx
    stats["fbx_mb"] = round(os.path.getsize(fbx) / 1e6, 2)
    for ob in objects:
        ob.select_set(False)
mark("export", t)

stats["timings_sec"] = PHASES
with open(os.path.join(OUT, "stats_winding.json"), "w", encoding="utf-8") as f:
    json.dump(stats, f, indent=2, ensure_ascii=False)
print("STATS_JSON_START")
print(json.dumps(stats, indent=2, ensure_ascii=False))
print("STATS_JSON_END")
print(f"TOTAL_WALL {time.time() - T0:.1f}s")
