"""
赛道穿行环 v1（Ring Gates）
===========================
沿 2500 m 赛道中心线布置巨型石环，环面垂直赛道切线，车从环孔里穿过去。

与 build_winding_rings.py 的区别：
  - 那个是"2 km 外的远景天际线"，环悬在空中、朝向观众；
  - 这个是"立在赛道上的拱门"，环的法向 = 赛道切线，环心在中线上方。

坐标：直接使用 centerline_open.json 推导出的赛道坐标（与 track_2500_greybox.fbx
完全同一套），导出 FBX 后放进 Unity 场景原点即可与赛道重合：
    Blender (x, y, z)  ->  Unity (-x, z, -y)

运行：
  PV=1 CAM=drive  800x450 快渲驾驶员视角
  PV=0 CAM=drive  1600x900 正式图
  TRACK=1         导入赛道 FBX 一起渲（默认开）
  EXPORT=1        导出 gates.fbx
"""

import bpy
import bmesh
import json
import math
import os
import random
import time

import numpy as np
from mathutils import Vector, noise

T0 = time.time()
OUT = r"D:\Unity\vr_racing\Docs\Feasibility\RingWall_Prototype"
JSON_PATH = r"D:\Unity\vr_racing\Docs\Feasibility\TrackCenterline\Greybox\centerline_open.json"
TRACK_FBX = r"D:\Unity\vr_racing\Docs\Feasibility\TrackCenterline\Greybox\track_centerline_greybox.fbx"

PREVIEW = os.environ.get("PV", "0") == "1"
CAM_MODE = os.environ.get("CAM", "drive")
LOAD_TRACK = os.environ.get("TRACK", "1") == "1"
EXPORT = os.environ.get("EXPORT", "0") == "1"

# Unity 里 Preview_Ground 的 y = -47.83，也就是环腿要插到这条线下才算"落地"
GROUND_Z = -33.0
PHASES = {}


def mark(name, t):
    PHASES[name] = round(time.time() - t, 3)


# ---------------------------------------------------------------- 清场
for _ob in list(bpy.data.objects):
    bpy.data.objects.remove(_ob, do_unlink=True)
for _me in list(bpy.data.meshes):
    bpy.data.meshes.remove(_me)

scene = bpy.context.scene

# ---------------------------------------------------------------- 赛道中心线
with open(JSON_PATH, "r", encoding="utf-8") as f:
    OPEN = json.load(f)
D, SEG = OPEN["design"], OPEN["segment"]
A1, P1, A2, P2, A3, P3 = D["height_harmonics"]
SCALE, ZAMP = D["plan_scale_m"], D["z_amplitude_m"]


def resample(pts, n, closed=False):
    if closed:
        pts = np.vstack([pts, pts[:1]])
    seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    s = np.concatenate([[0.0], np.cumsum(seg)])
    st = np.linspace(0.0, s[-1], n, endpoint=True)
    return np.column_stack([np.interp(st, s, pts[:, k]) for k in range(3)])


def build_centerline():
    """与 build_greybox.py 的 build_open() 完全一致，保证和赛道 FBX 对齐。"""
    t = np.linspace(0.0, 2.0 * math.pi, 60000, endpoint=False)
    x = np.sin(t) + 2.0 * np.sin(2.0 * t)
    y = np.cos(t) - 2.0 * np.cos(2.0 * t)
    w = 1.0 + 0.16 * np.sin(t + 0.6)
    z = A1 * np.sin(t + P1) + A2 * np.sin(2.0 * t + P2) + A3 * np.sin(3.0 * t + P3)
    closed = np.column_stack([x * w * SCALE, y * w * SCALE, z * ZAMP])
    total = float(np.linalg.norm(np.diff(np.vstack([closed, closed[:1]]), axis=0), axis=1).sum())
    closed = resample(closed, 4000, closed=True)[:-1]
    ds0 = total / len(closed)
    i0 = int(round(SEG["start_s_m"] / ds0)) % len(closed)
    m = int(round(SEG["removed_arc_m"] / ds0))
    keep = np.arange(i0, i0 + len(closed) - m + 1) % len(closed)
    pts = resample(closed[keep], 1600)
    ds = float(np.linalg.norm(np.diff(pts, axis=0), axis=1).mean())
    t1 = np.gradient(pts, axis=0)
    t1 /= np.linalg.norm(t1, axis=1)[:, None]
    return pts, t1, ds


PTS, TAN, DS = build_centerline()
mark("centerline", T0)
print(f"[gate] centerline {len(PTS)} pts  ds={DS:.3f}  len={DS * len(PTS):.1f} m")


def at(s):
    i = int(round(s / DS)) % len(PTS)
    return Vector(PTS[i]), Vector(TAN[i])


# ---------------------------------------------------------------- 截面
def prof_super(thick, width, n=48, power=7.5):
    """超椭圆截面：p=5 时接近圆角矩形，正对镜头是宽石带、侧看是厚石墙。"""
    hw, ht = width * 0.5, thick * 0.5
    out = []
    for k in range(n):
        a = 2.0 * math.pi * k / n
        ca, sa = math.cos(a), math.sin(a)
        dr = ht * math.copysign(abs(ca) ** (2.0 / power), ca)
        dz = hw * math.copysign(abs(sa) ** (2.0 / power), sa)
        out.append((dr, dz))
    return out


def erode_offset(q, amp, seed):
    """多倍频侵蚀：大起伏（~180 m 波长）+ 崩落块（~40 m）+ 碎裂（~10 m）。

    单倍频只能让圆管"抖一下"，看不出石头感；三档叠加才会出现
    "这一侧鼓出来一块、那一段塌下去"的巨型风化轮廓。
    """
    d = noise.noise_vector(q * 0.0055 + seed) * 1.00
    d += noise.noise_vector(q * 0.024 + seed * 1.7) * 0.46
    d += noise.noise_vector(q * 0.095 + seed * 3.3) * 0.17
    return d * amp


def sweep_gate(name, center, u, v, R, thick, width, a0, a1, steps,
               erode=0.0, erode_freq=0.022, block=0.15, block_len=64.0,
               taper=0.0, nsec=48, axis=None, power=7.5, seed=None):
    """沿圆弧扫掠石带。

    u  —— 环平面内的水平方向（近似"横向"）
    v  —— 环平面内的竖直方向
    环轴（石带的宽度方向）= u x v，即赛道切线。
    """
    axis = axis if axis is not None else u.cross(v)
    axis.normalize()
    seed = seed if seed is not None else Vector((0.0, 0.0, 0.0))
    blk_rng = random.Random(name + "_b")
    cur_blk, last_seg = 1.0, -1
    verts, faces = [], []
    arc_dir = 1.0 if a1 > a0 else -1.0

    for i in range(steps + 1):
        f = i / steps
        a = a0 + (a1 - a0) * f
        ca, sa = math.cos(a), math.sin(a)
        radial = u * ca + v * sa
        p = center + radial * R

        # 末端收细（缺口的断口）
        k = 1.0
        if taper > 0.0:
            edge = min(f, 1.0 - f) / max(taper, 1e-6)
            if edge < 1.0:
                k = 0.30 + 0.70 * (edge ** 0.55)

        # 拱石分节：沿弧长的台阶式厚度跳变
        if block > 0.0:
            seg = int((a - a0) * R * arc_dir / block_len)
            if seg != last_seg:
                last_seg = seg
                cur_blk = 1.0 + block * (blk_rng.random() - 0.5)
            k *= cur_blk

        for dr, dz in prof_super(thick, width, nsec, power):
            q = p + radial * (dr * k) + axis * (dz * k)
            if erode > 0.0:
                q = q + erode_offset(q, erode * k, seed)
            verts.append(q)

    for i in range(steps):
        for j in range(nsec):
            j2 = (j + 1) % nsec
            a = i * nsec + j
            b = i * nsec + j2
            c = (i + 1) * nsec + j2
            d = (i + 1) * nsec + j
            faces.append((a, b, c, d))

    # 两端封面（断口）：否则断面是个空壳，近看是黑洞
    faces.append(tuple(range(nsec - 1, -1, -1)))
    _last = steps * nsec
    faces.append(tuple(_last + j for j in range(nsec)))

    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in verts], [], faces)
    me.validate()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)

    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()
    for poly in me.polygons:
        poly.use_smooth = True
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    try:
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(32.0))
    except Exception:
        pass
    ob.select_set(False)
    return ob


# ---------------------------------------------------------------- 环布置
# 每个门：(s 里程, 半径, 壁厚, 目标开口半宽, 绕切线倾角°, 横向偏移 m, 缺口°, 带宽)
GATES = [
    # s 里程，半径，壁厚，开口半宽，倾角，横向偏移，缺口°，带宽，缺口中心偏角°
    # 开口 76 m：再窄环底就抬到路面附近、腿悬空二三十米，看着像没放好。
    (200, 110.0, 26.0, 38.0, 0.0, 0.0, 26.0, 48.0, 0.0),
    (700, 115.0, 26.0, 38.0, 4.0, -3.0, 26.0, 50.0, 0.0),
    (1200, 108.0, 24.0, 38.0, -3.0, 3.0, 26.0, 46.0, 0.0),
    (1700, 112.0, 26.0, 38.0, 0.0, 0.0, 26.0, 48.0, 0.0),
    (2250, 115.0, 26.0, 38.0, -4.0, 2.0, 26.0, 50.0, 0.0),
]

TUNNELS = []

objects = []
report = []
GATE_REF = {}


def make_pier(name, cx, cy, z_top, z_bot, r_bot, r_top, n=12, segs=5, rng=None):
    """风化石柱：底部粗、顶部细，轮廓带噪声。用来把悬空的环腿接到地面。"""
    rng = rng or random.Random(name)
    verts, faces = [], []
    for k in range(segs + 1):
        f = k / segs
        z = z_bot + (z_top - z_bot) * f
        r = r_bot + (r_top - r_bot) * (f ** 0.8)
        for i in range(n):
            ang = 2.0 * math.pi * i / n
            wob = 1.0 + 0.20 * (rng.random() - 0.5)
            verts.append(Vector((cx + math.cos(ang) * r * wob,
                                 cy + math.sin(ang) * r * wob,
                                 z + (rng.random() - 0.5) * 3.0)))
    for k in range(segs):
        for i in range(n):
            i2 = (i + 1) % n
            faces.append((k * n + i, k * n + i2, (k + 1) * n + i2, (k + 1) * n + i))
    faces.append(tuple(range(n - 1, -1, -1)))
    _l = segs * n
    faces.append(tuple(_l + i for i in range(n)))

    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.validate()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()
    for poly in me.polygons:
        poly.use_smooth = True
    return ob


def place_gate(name, s, R, thick, half_open, tilt_deg, u_off, gap_deg, width,
               gap_c=0.0, taper=0.0, steps=260, erode_amp=3.2, block=0.15,
               power=7.5, seed=0.0):
    c, tg = at(s)
    # 环轴 = 切线（水平化，避免环随坡度歪成椭圆）
    axis = Vector((tg.x, tg.y, 0.0))
    if axis.length < 1e-6:
        axis = Vector((1.0, 0.0, 0.0))
    axis.normalize()
    # u = 水平且垂直切线
    u = Vector((0.0, 0.0, 1.0)).cross(axis)
    u.normalize()
    v = Vector((0.0, 0.0, 1.0))

    # 倾角：绕切线转，让环轻微歪斜（自然感），不能大到挡住路面
    if abs(tilt_deg) > 1e-6:
        ang = math.radians(tilt_deg)
        ca, sa = math.cos(ang), math.sin(ang)
        u, v = u * ca + v * sa, v * ca - u * sa

    innerR = R - thick * 0.5
    # 开口半宽 -> 环心相对路面的高度
    H = math.sqrt(max(innerR * innerR - half_open * half_open, 1.0))
    center = c + u * u_off + v * H

    # 缺口放在正下方：-90° 附近
    half_gap = math.radians(gap_deg) * 0.5
    a_c = -math.pi * 0.5 + math.radians(gap_c)
    a0 = a_c + half_gap
    a1 = a_c - half_gap + 2.0 * math.pi

    if "c" not in GATE_REF:
        GATE_REF["c"] = center.copy()
        GATE_REF["axis"] = axis.copy()
        GATE_REF["R"] = R
        GATE_REF["name"] = name
        GATE_REF["road_z"] = c.z
    ob = sweep_gate(name, center, u, v, R, thick, width, a0, a1, steps,
                    erode=erode_amp, block=block, taper=taper, power=power,
                    seed=Vector((seed * 13.7 + 2.1, seed * 7.1 + 5.4, seed * 3.3 + 9.8)))
    objects.append(ob)

    leg_bottom = c.z + H - R
    # 悬空超过 3 m 就补石柱基座（本体还在地面以下的情况不用管）
    if leg_bottom > GROUND_Z + 3.0:
        _leg_r = R * math.sin(math.radians(gap_deg) * 0.5 + math.radians(8.0))
        for _sd in (-1.0, 1.0):
            _lx = center.x + u.x * _leg_r * _sd
            _ly = center.y + u.y * _leg_r * _sd
            _prng = random.Random(name + str(_sd))
            objects.append(make_pier(
                f"Pier_{name}_{'L' if _sd < 0 else 'R'}",
                _lx, _ly, leg_bottom + 9.0, GROUND_Z - 12.0,
                thick * 1.08, thick * 0.72, n=14, segs=7, rng=_prng))
    _cx = center.x
    _cy = center.y
    _cz = center.z
    report.append({
        "name": name, "s_m": s, "R": R, "thick": thick, "width": width,
        "center_z": round(center.z, 1), "road_z": round(c.z, 1),
        "center_xyz": (round(_cx, 1), round(_cy, 1), round(_cz, 1)),
        "crown_m": round(center.z + R, 1),
        "open_width_m": round(2.0 * half_open, 1),
        "leg_bottom_z": round(leg_bottom, 1),
        "buried_m": round(max(0.0, GROUND_Z - leg_bottom), 1),
        "air_gap_m": round(max(0.0, leg_bottom - GROUND_Z), 1),
        "tris": 0,
    })
    return c


t = time.time()
GATE_RNG = random.Random("ring_gates_v2")
for si, (s, R, thick, half_open, tilt, uoff, gap, wid, gcen) in enumerate(GATES):
    # 每个环独立抖动：半径 ±4%、壁厚 ±12%、截面方正度 5.5~9.5
    # 五个环长得一模一样是"规整"的主因之一，参数一抖就散开了
    R2 = R * (1.0 + GATE_RNG.uniform(-0.04, 0.04))
    th2 = thick * (1.0 + GATE_RNG.uniform(-0.12, 0.12))
    pw = GATE_RNG.uniform(5.5, 9.5)
    place_gate(f"Gate_{si:02d}_{int(s)}m", s, R2, th2, half_open, tilt, uoff, gap, wid,
               gap_c=gcen, taper=0.0, power=pw, seed=float(si + 1) * 1.37)

for s, subs in TUNNELS:
    for k, (ds, R, thick, half_open, wid) in enumerate(subs):
        place_gate(f"Tunnel_{int(s)}_{k}", s + ds, R, thick, half_open, 0.0, 0.0, 18.0, wid,
                   gap_c=0.0, taper=0.10, steps=90, erode_amp=1.6, block=0.10,
                   seed=float(int(s) + k) * 2.11)

mark("geometry", t)
print(f"[gate] {len(objects)} rings built")

# ---------------------------------------------------------------- 材质
t = time.time()
MAT = bpy.data.materials.new("M_RingStone")
MAT.use_nodes = True
nt = MAT.node_tree
nt.nodes.clear()
out = nt.nodes.new("ShaderNodeOutputMaterial")
bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
bsdf.inputs["Base Color"].default_value = (0.135, 0.148, 0.165, 1.0)
bsdf.inputs["Roughness"].default_value = 0.92
bsdf.inputs["Metallic"].default_value = 0.0

tc = nt.nodes.new("ShaderNodeTexCoord")
nz = nt.nodes.new("ShaderNodeTexNoise")
nz.inputs["Scale"].default_value = 0.055
nz.inputs["Detail"].default_value = 10.0
nz.inputs["Roughness"].default_value = 0.62
nt.links.new(tc.outputs["Object"], nz.inputs["Vector"])

nz2 = nt.nodes.new("ShaderNodeTexNoise")
nz2.inputs["Scale"].default_value = 0.9
nz2.inputs["Detail"].default_value = 6.0
nt.links.new(tc.outputs["Object"], nz2.inputs["Vector"])

mp = nt.nodes.new("ShaderNodeMapRange")
mp.inputs["From Min"].default_value = 0.40
mp.inputs["From Max"].default_value = 0.62
mp.inputs["To Min"].default_value = 0.0
mp.inputs["To Max"].default_value = 1.0
mp.clamp = True
nt.links.new(nz.outputs["Fac"], mp.inputs["Value"])

# 噪声在 0.62~1.35 之间调制基色，做出石头的深浅斑驳
mr = nt.nodes.new("ShaderNodeMapRange")
mr.inputs["To Min"].default_value = 0.62
mr.inputs["To Max"].default_value = 1.35
nt.links.new(mp.outputs["Result"], mr.inputs["Value"])
mixc = nt.nodes.new("ShaderNodeMixRGB")
mixc.blend_type = 'MULTIPLY'
mixc.inputs["Fac"].default_value = 0.85
mixc.inputs["Color1"].default_value = (0.135, 0.148, 0.165, 1.0)
mr_out = nt.nodes.new("ShaderNodeCombineColor")
nt.links.new(mr.outputs["Result"], mr_out.inputs["Red"])
nt.links.new(mr.outputs["Result"], mr_out.inputs["Green"])
nt.links.new(mr.outputs["Result"], mr_out.inputs["Blue"])
nt.links.new(mr_out.outputs["Color"], mixc.inputs["Color2"])
nt.links.new(mixc.outputs["Color"], bsdf.inputs["Base Color"])

bump = nt.nodes.new("ShaderNodeBump")
bump.inputs["Strength"].default_value = 0.55
bump.inputs["Distance"].default_value = 1.2
nt.links.new(nz2.outputs["Fac"], bump.inputs["Height"])
nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
nt.links.new(bsdf.outputs[0], out.inputs["Surface"])

for ob in objects:
    ob.data.materials.append(MAT)
mark("material", t)

# ---------------------------------------------------------------- 地面 + 赛道参考
t = time.time()
bpy.ops.mesh.primitive_plane_add(size=6000.0, location=(-20.0, 0.0, GROUND_Z))
gnd = bpy.context.object
gnd.name = "Ground"
m_gnd = bpy.data.materials.new("M_Ground")
m_gnd.use_nodes = True
gb = next((n for n in m_gnd.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
if gb is not None:
    gb.inputs["Base Color"].default_value = (0.070, 0.082, 0.070, 1.0)
    gb.inputs["Roughness"].default_value = 0.96
gnd.data.materials.append(m_gnd)

if LOAD_TRACK and os.path.exists(TRACK_FBX):
    before = set(o.name for o in bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=TRACK_FBX)
    for o in bpy.data.objects:
        if o.name not in before and o.type == 'MESH':
            o.name = "TRACK_" + o.name
    mn = Vector((1e9, 1e9, 1e9))
    mx = Vector((-1e9, -1e9, -1e9))
    for o in bpy.data.objects:
        if o.name.startswith("TRACK_"):
            for cnr in o.bound_box:
                w = o.matrix_world @ Vector(cnr)
                mn = Vector((min(mn.x, w.x), min(mn.y, w.y), min(mn.z, w.z)))
                mx = Vector((max(mx.x, w.x), max(mx.y, w.y), max(mx.z, w.z)))
    print("[gate] TRACK bbox min=(%.1f, %.1f, %.1f) max=(%.1f, %.1f, %.1f)" %
          (mn.x, mn.y, mn.z, mx.x, mx.y, mx.z))
    print("[gate] CTRL  bbox min=(%.1f, %.1f, %.1f) max=(%.1f, %.1f, %.1f)" %
          (PTS[:, 0].min(), PTS[:, 1].min(), PTS[:, 2].min(),
           PTS[:, 0].max(), PTS[:, 1].max(), PTS[:, 2].max()))
# 调试：赛道染成橙色，一眼区分路面和环
if os.environ.get("TC", "0") == "1":
    _mt = bpy.data.materials.new("M_TRACK_DEBUG")
    _mt.use_nodes = True
    _mb = next((n for n in _mt.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if _mb is not None:
        _mb.inputs["Base Color"].default_value = (1.0, 0.30, 0.04, 1.0)
    for _o in bpy.data.objects:
        if _o.name.startswith("TRACK_") and _o.type == 'MESH':
            _o.data.materials.clear()
            _o.data.materials.append(_mt)
mark("scene", t)

# ---------------------------------------------------------------- 相机 + 灯光
t = time.time()


def cam_at(s, height, look_s, look_h, lens, along=None):
    """along 模式：视线沿赛道切线看出去，弯道上不会横切路面；用 along 指定前视距离。"""
    c, tg = at(s)
    cd = bpy.data.cameras.new("Cam")
    cd.lens = lens
    cd.clip_start = 0.5
    cd.clip_end = 30000.0
    cam = bpy.data.objects.new("Cam", cd)
    bpy.context.collection.objects.link(cam)
    cam.location = c + Vector((0.0, 0.0, height))
    if along is not None:
        c2, _ = at(min(s + along, 2499.0))
        target = c2 + Vector((0.0, 0.0, height + 2.0))
    else:
        c2, _ = at(look_s)
        target = c2 + Vector((0.0, 0.0, look_h))
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam
    return cam


if CAM_MODE == "drive":
    # 驾驶员视角：门拉到 220 m 外。1.6 m 视高 + 20 mm，才有"驶向巨拱"的透视。
    cam = cam_at(1450 - 58, 1.6, 0, 0, 24.0, along=58.0)
elif CAM_MODE == "chase":
    cam = cam_at(1150, 7.0, 0, 0, 28.0, along=130.0)
elif CAM_MODE == "top":
    cd = bpy.data.cameras.new("Cam")
    cd.type = 'ORTHO'
    cd.ortho_scale = 420.0
    cd.clip_start = 0.5
    cd.clip_end = 30000.0
    cam = bpy.data.objects.new("Cam", cd)
    bpy.context.collection.objects.link(cam)
    _gc = GATE_REF["c"]
    cam.location = (_gc.x, _gc.y, 1200.0)
    cam.rotation_euler = (0.0, 0.0, 0.0)
    scene.camera = cam
elif CAM_MODE == "eye":
    _c = GATE_REF["c"]
    _ax = GATE_REF["axis"]
    _eye = Vector((_c.x, _c.y, GATE_REF["road_z"] + 1.6))
    _cd = bpy.data.cameras.new("Cam")
    _cd.lens = 18.0
    _cd.clip_start = 0.5
    _cd.clip_end = 30000.0
    cam = bpy.data.objects.new("Cam", _cd)
    bpy.context.collection.objects.link(cam)
    cam.location = _eye - _ax * 210.0
    _tgt = _eye + _ax * 40.0 + Vector((0.0, 0.0, 22.0))
    cam.rotation_euler = (_tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam
elif CAM_MODE == "front":
    _c = GATE_REF["c"]
    _ax = GATE_REF["axis"]
    _cd = bpy.data.cameras.new("Cam")
    _cd.lens = 35.0
    _cd.clip_start = 0.5
    _cd.clip_end = 30000.0
    cam = bpy.data.objects.new("Cam", _cd)
    bpy.context.collection.objects.link(cam)
    cam.location = _c - _ax * 760.0 + Vector((0.0, 0.0, -70.0))
    cam.rotation_euler = (_c + Vector((0.0, 0.0, -20.0)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam
else:
    _c, _tg = at(1500)
    _side = Vector((0.0, 0.0, 1.0)).cross(_tg).normalized()
    _fwd = Vector((_tg.x, _tg.y, 0.0)).normalized()
    # 45 度斜后上方：既看到环的圆面，也看到赛道纵深。
    # 纯侧向（_side）是错的 —— 那正好在环平面内，只能看到石带的侧边。
    _dir = _side * 0.30 - _fwd * 0.954
    _cd = bpy.data.cameras.new("Cam")
    _cd.lens = 45.0
    _cd.clip_start = 0.5
    _cd.clip_end = 30000.0
    cam = bpy.data.objects.new("Cam", _cd)
    bpy.context.collection.objects.link(cam)
    cam.location = _c + _dir * 820.0 + Vector((0.0, 0.0, 130.0))
    _tgt = _c + Vector((0.0, 0.0, 165.0))
    cam.rotation_euler = (_tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.camera = cam

sun_d = bpy.data.lights.new("Sun", 'SUN')
sun_d.energy = 7.2
sun_d.angle = math.radians(2.2)
sun_d.color = (1.0, 0.94, 0.85)
sun = bpy.data.objects.new("Sun", sun_d)
bpy.context.collection.objects.link(sun)
sun.rotation_euler = (Vector((-0.32, 0.62, 0.72)).normalized()).to_track_quat('-Z', 'Y').to_euler()

fill_d = bpy.data.lights.new("Fill", 'SUN')
fill_d.energy = 1.6
fill_d.color = (0.72, 0.82, 1.0)
fill = bpy.data.objects.new("Fill", fill_d)
bpy.context.collection.objects.link(fill)
fill.rotation_euler = (Vector((0.55, -0.60, 0.55)).normalized()).to_track_quat('-Z', 'Y').to_euler()

world = bpy.data.worlds.new("W")
world.use_nodes = True
wnt = world.node_tree
wnt.nodes.clear()
wout = wnt.nodes.new("ShaderNodeOutputWorld")
wbg = wnt.nodes.new("ShaderNodeBackground")
wbg.inputs["Color"].default_value = (0.46, 0.56, 0.68, 1.0)
wbg.inputs["Strength"].default_value = 1.05
wnt.links.new(wbg.outputs["Background"], wout.inputs["Surface"])
scene.world = world

scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 24 if PREVIEW else 96
scene.cycles.use_denoising = True
scene.render.resolution_x = 800 if PREVIEW else 1600
scene.render.resolution_y = 450 if PREVIEW else 900
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.view_settings.view_transform = 'Filmic'
scene.view_settings.look = 'None'
scene.view_settings.exposure = 0.15
mark("camera", t)

# ---------------------------------------------------------------- 统计
t = time.time()
deps = bpy.context.evaluated_depsgraph_get()
total = 0
for ob, rec in zip(objects, report):
    ev = ob.evaluated_get(deps)
    me = ev.to_mesh()
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    rec["tris"] = tris
    total += tris
    ev.to_mesh_clear()
mark("stats", t)
print(f"[gate] total tris {total}")
print("[gate] CAM at (%.1f, %.1f, %.1f) lens %.0f" %
      (cam.location.x, cam.location.y, cam.location.z, cam.data.lens))
for _r in report:
    print("[gate] RING %-15s s=%4d  c=(%7.1f,%7.1f,%7.1f)  open=%5.1f  crown=%6.1f" %
          (_r["name"], _r["s_m"], *_r.get("center_xyz", (0, 0, 0)), _r["open_width_m"], _r["crown_m"]))

# ---------------------------------------------------------------- 渲染
t = time.time()
suffix = ("_preview" if PREVIEW else "") + os.environ.get("SUF", "")
scene.render.filepath = os.path.join(OUT, f"render_gates_{CAM_MODE}{suffix}.png")
bpy.ops.render.render(write_still=True)
mark("render", t)

# ---------------------------------------------------------------- 保存 / 导出
t = time.time()
if not PREVIEW:
    for _n in ("Ground",):
        _o = bpy.data.objects.get(_n)
        if _o:
            _o.hide_set(True)
    for _scr in bpy.data.screens:
        for _a in _scr.areas:
            if _a.type != 'VIEW_3D':
                continue
            for _sp in _a.spaces:
                if _sp.type != 'VIEW_3D':
                    continue
                _sp.clip_start = 0.5
                _sp.clip_end = 30000.0
                if _sp.region_3d:
                    _sp.region_3d.view_perspective = 'PERSP'
                    _sp.region_3d.view_location = (-20.0, 60.0, 60.0)
                    _sp.region_3d.view_distance = 900.0
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "ring_gates.blend"))

if EXPORT:
    for ob in scene.objects:
        ob.select_set(False)
    for ob in objects:
        ob.select_set(True)
    fbx = os.path.join(OUT, "ring_gates.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx,
        use_selection=True,
        object_types={'MESH'},
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_NONE',
        axis_forward='-Z',
        axis_up='Y',
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True,
        bake_anim=False,
        path_mode='COPY',
        embed_textures=False,
    )
    print(f"[gate] fbx -> {fbx}  {os.path.getsize(fbx) / 1e6:.2f} MB")
mark("save", t)

with open(os.path.join(OUT, "stats_ring_gates.json"), "w", encoding="utf-8") as f:
    json.dump({"format": "ring-gates/1", "total_tris": total, "gates": report,
               "ground_z": GROUND_Z, "camera": CAM_MODE,
               "timings_sec": PHASES}, f, ensure_ascii=False, indent=2)

print("[gate] PHASES", PHASES)
