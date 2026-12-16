"""
石林 + 天空盘绕石环
===================
「巨石环界」场景的远景/中景地物，两个组成部分：

1) 地面石林：风化石柱/雕塑群，带层理、断顶、倾斜，少量藤蔓/青苔附着。
2) 天空石环：复用 build_winding_rings.py 的扁带扫掠工具，做不规则的、互相
   穿插咬合的开口环，布满赛道上方天空，像石化的藤蔓。

硬约束（别踩）：
  * VR 主相机 far clip = 1000 m -> 所有几何放在赛道上方 100..800 m。
  * 不碰赛道：石柱离路面中心线 >= 55 m；天空环最低点高于路面 70 m。
  * 无碰撞、无阴影投射到赛道；纯视觉。
  * 坐标：Blender (x,y,z) -> Unity (-x, z, -y)，与赛道/石环 FBX 同参数导出，
    导入后放场景原点自动重合。

运行：
  EXPORT=1 blender.exe -b --factory-startup -P build_stone_forest.py
"""

import bpy
import bmesh
import math
import os
import random
from mathutils import Vector, Matrix, Euler, Quaternion, noise

TAU = math.tau
OUT = r"D:\Unity\vr_racing\Docs\Feasibility\StoneForest"
EXPORT = os.environ.get("EXPORT", "0") == "1"
RNG = random.Random(20261127)
GROUND_Z = -33.5  # 石柱柱脚：落在 y=-33 的地面平面上（0 会让柱子悬空 33 m）

# ---------------------------------------------------------------- 清场
for ob in list(bpy.data.objects):
    bpy.data.objects.remove(ob, do_unlink=True)
for me in list(bpy.data.meshes):
    bpy.data.meshes.remove(me)

scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0


def B(x, y, z):
    """Unity 世界坐标 -> Blender 坐标"""
    return (-x, z, -y)


def to_blender(v):
    return Vector(B(v[0], v[1], v[2]))


# ================================================================ 扁带扫掠工具
# 从 build_winding_rings.py 原样移植，只改默认参数。
def prof_band(thick, width, layers=5, step=0.016, taper_z=0.16):
    hw, ht = width * 0.5, thick * 0.5
    pts = [(-ht, -hw), (ht, -hw)]
    for k in range(1, layers):
        z = -hw + width * k / layers
        w = ht * (1.0 - step * ((k * 7) % 3))
        pts.append((w, z + width * 0.012 * (((k * 5) % 4) - 1.5)))
    pts.append((ht, hw))
    pts.append((-ht, hw))
    pts.append((-ht, -hw + width * taper_z))
    return pts


def catmull_rom(pts, subdiv=6):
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


def ring_path(radius, sweep_deg, rise=0.0, wob=0.05, wob_n=3.0, wob_z=0.0,
              phase=0.0, steps=48):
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


def sweep(name, ctrl_pts, prof, smin=0.10, smax=0.30, ridged=0.0,
          subdiv=4, end_jitter=0.0, groove=0.0, groove_gap=22.0, groove_half=2.6,
          block=0.0, block_len=74.0, erode=0.0, erode_freq=0.035):
    pts = catmull_rom([Vector(c) for c in ctrl_pts], subdiv)
    n = len(pts)
    tans, nrms, bins = frames(pts)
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
        if u < 0.12:
            k = smin + (1.0 - smin) * (u / 0.12) ** 1.35
        elif u > 0.88:
            k = smax + (1.0 - smax) * ((1.0 - u) / 0.12) ** 1.35
        else:
            k = 1.0
        if ridged > 0.0:
            k *= 1.0 + ridged * math.sin(arc[i] / 21.0 * TAU) * math.sin(arc[i] / 7.3)
        kr, kz = 1.0, 1.0
        if block > 0.0:
            seg = int(arc[i] / block_len)
            if seg != last_seg:
                last_seg = seg
                cur_blk = 1.0 + block * (blk_rng.random() - 0.5)
            kr *= cur_blk
            kz *= 1.0 + (cur_blk - 1.0) * 0.45
        if groove > 0.0:
            local = arc[i] % groove_gap
            d = min(local, groove_gap - local)
            if d < groove_half:
                f = 1.0 - (d / groove_half)
                kr *= 1.0 - groove * f
                kz *= 1.0 - groove * 0.30 * f
        p, tz, bx = pts[i], nrms[i], bins[i]
        for dr, dz in prof:
            v = p + bx * (dr * k * kr) + tz * (dz * k * kz)
            if erode > 0.0:
                np_ = noise.noise_vector(v * erode_freq)
                v = v + np_ * (erode * k)
            verts.append(v)

    if end_jitter > 0.0:
        for c0, c1 in ((0, 3), (n - 3, n)):
            for c in range(c0, min(c1, n)):
                for k in range(npro):
                    i = c * npro + k
                    verts[i] += Vector((rng.uniform(-1, 1), rng.uniform(-1, 1),
                                        rng.uniform(-1, 1))) * end_jitter

    faces = []
    for c in range(n - 1):
        for k in range(npro):
            k2 = (k + 1) % npro
            faces.append((c * npro + k, c * npro + k2, (c + 1) * npro + k2, (c + 1) * npro + k))
    faces.append(tuple(range(npro - 1, -1, -1)))
    base = (n - 1) * npro
    faces.append(tuple(base + k for k in range(npro)))

    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in verts], [], faces)
    me.update()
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
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(42.0))
    except Exception:
        pass
    ob.select_set(False)
    return ob


# ================================================================ 天空石环
# 在 Blender 坐标生成（z 就是 Unity 的 y = 高度）。
# 赛道约 x[-300,300] y[-263,263]，高度 z[-31,31]。
# 环中心放在 z=140..520，环半径 70..190 -> 最低点 >= 70，高于路面。
sky_rings = []

# 主视廊：沿赛道前方（Unity -z -> Blender +y）几组，抬头就能看到咬合的环
D = math.radians
# 2026-11-27 20:05 重分布：旧布局的环心全在赛道侧后方（Unity x>200,z>100），
# 起跑视廊抬头是空的。新布局沿真实赛道弧长（2440 m，从车所在点起）取 6 组锚点，
# 每组 3 环在 110 m 内前后错开、横向 ±75 m、高度递增 30 m，形成层层交叠。
# 坐标由 Tools/tmp/probe_centerline18.cs 实测路面点换算：Blender(x,y,z) = (-Ux, -Uz, Uy)。
LAYOUT = [
    # name,        R,   center(Blender x,y,z),       rot(x,y,z),          sweep, rise, thick, width
    ("Sky_00", 100.0, ( 292.2,  132.7, 285.0), (D(60), D(-55), D(-35)), 330.0,  -5.0, 20.0, 35.0),
    ("Sky_01", 117.0, ( 271.2,   44.3, 315.0), (D(71), D( -8), D( -4)), 343.0,  18.0, 27.0, 47.2),
    ("Sky_02", 134.0, ( 250.2,  -44.1, 345.0), (D(82), D( 39), D( 27)), 356.0,   1.0, 22.0, 38.5),
    ("Sky_03", 151.0, (  -8.5,  261.4, 275.6), (D(69), D(-24), D(-12)), 341.0,  24.0, 29.0, 50.8),
    ("Sky_04", 103.0, ( -12.9,  168.8, 305.6), (D(80), D( 23), D( 19)), 354.0,   7.0, 24.0, 42.0),
    ("Sky_05", 120.0, ( -17.3,   76.3, 335.6), (D(67), D(-40), D(-20)), 339.0,  30.0, 31.0, 54.2),
    ("Sky_06", 137.0, (-195.1, -207.3, 244.5), (D(78), D(  7), D( 11)), 352.0,  13.0, 26.0, 45.5),
    ("Sky_07", 154.0, (-106.4, -234.3, 274.5), (D(65), D( 54), D(-28)), 337.0,  -4.0, 21.0, 36.8),
    ("Sky_08", 106.0, ( -17.8, -261.2, 304.5), (D(76), D( -9), D(  3)), 350.0,  19.0, 28.0, 49.0),
    ("Sky_09", 123.0, ( 192.3,  -68.7, 286.5), (D(63), D( 38), D( 34)), 335.0,   2.0, 23.0, 40.2),
    ("Sky_10", 140.0, ( 111.5,  -23.2, 316.5), (D(74), D(-25), D( -5)), 348.0,  25.0, 30.0, 52.5),
    ("Sky_11", 157.0, (  30.6,   22.2, 346.5), (D(61), D( 22), D( 26)), 333.0,   8.0, 25.0, 43.8),
    ("Sky_12", 109.0, (-202.3,  252.8, 295.7), (D(72), D(-41), D(-13)), 346.0,  31.0, 20.0, 35.0),
    ("Sky_13", 126.0, (-235.6,  166.5, 325.7), (D(83), D(  6), D( 18)), 331.0,  14.0, 27.0, 47.2),
    ("Sky_14", 143.0, (-268.9,   80.2, 355.7), (D(70), D( 53), D(-21)), 344.0,  -3.0, 22.0, 38.5),
    ("Sky_15", 160.0, ( -65.4, -179.6, 324.3), (D(81), D(-10), D( 10)), 357.0,  20.0, 29.0, 50.8),
    ("Sky_16", 112.0, ( -25.0,  -96.2, 354.3), (D(68), D( 37), D(-29)), 342.0,   3.0, 24.0, 42.0),
    ("Sky_17", 129.0, (  15.4,  -12.8, 384.3), (D(79), D(-26), D(  2)), 355.0,  26.0, 31.0, 54.2),
]

for name, R, ctr, rot, sweep_deg, rise, thick, width in LAYOUT:
    # 安全检查：环心高度 - 半径 > 70（最低点离路面）
    if ctr[2] - R < 70.0:
        print(f"[warn] {name} too low: {ctr[2] - R:.1f}")
        continue
    p = place(ring_path(R, sweep_deg, rise=rise, wob=0.095, wob_n=2.6,
                        wob_z=0.010, phase=RNG.uniform(0, TAU), steps=44), ctr, rot)
    ob = sweep(name, p, prof_band(thick, width, layers=5),
               smin=0.16, smax=0.26, ridged=0.024, end_jitter=1.6,
               groove=0.014, groove_gap=38.0, groove_half=1.3,
               block=0.16, block_len=58.0, erode=width * 0.105, erode_freq=0.030)
    sky_rings.append(ob)

print(f"[stoneforest] sky rings: {len(sky_rings)}")


# ================================================================ 地面石林
# 沿赛道中心线两侧撒石柱：到中心线 >= 55 m，避开五个穿行环的落点附近。
# 用与 build_ring_gates.py 完全相同的中心线重建，保证坐标对齐。
import json
JSON_PATH = r"D:\Unity\vr_racing\Docs\Feasibility\TrackCenterline\Greybox\centerline_open.json"


def resample(pts, n, closed=False):
    import numpy as np
    if closed:
        pts = np.vstack([pts, pts[:1]])
    seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    s = np.concatenate([[0.0], np.cumsum(seg)])
    st = np.linspace(0.0, s[-1], n, endpoint=True)
    return np.column_stack([np.interp(st, s, pts[:, k]) for k in range(3)])


with open(JSON_PATH, "r", encoding="utf-8") as f:
    OPEN = json.load(f)
des, seg = OPEN["design"], OPEN["segment"]
A1, P1, A2, P2, A3, P3 = des["height_harmonics"]
SCALE, ZAMP = des["plan_scale_m"], des["z_amplitude_m"]
import numpy as np
t = np.linspace(0.0, TAU, 60000, endpoint=False)
x = np.sin(t) + 2.0 * np.sin(2.0 * t)
y = np.cos(t) - 2.0 * np.cos(2.0 * t)
w = 1.0 + 0.16 * np.sin(t + 0.6)
z = A1 * np.sin(t + P1) + A2 * np.sin(2.0 * t + P2) + A3 * np.sin(3.0 * t + P3)
closed = np.column_stack([x * w * SCALE, y * w * SCALE, z * ZAMP])
total = float(np.linalg.norm(np.diff(np.vstack([closed, closed[:1]]), axis=0), axis=1).sum())
closed = resample(closed, 4000, closed=True)[:-1]
ds0 = total / len(closed)
i0 = int(round(seg["start_s_m"] / ds0)) % len(closed)
m = int(round(seg["removed_arc_m"] / ds0))
keep = np.arange(i0, i0 + len(closed) - m + 1) % len(closed)
PTS = resample(closed[keep], 900)
DS = float(np.linalg.norm(np.diff(PTS, axis=0), axis=1).mean())

# 五个穿行环的路面里程（Blender 坐标里的大致位置，用于让石柱避开环脚）
GATE_S = [200.0, 700.0, 1200.0, 1700.0, 2250.0]
GATE_PTS = [PTS[min(int(round(s / DS)), len(PTS) - 1)] for s in GATE_S]


def min_dist_to_track(px, py):
    d2 = (PTS[:, 0] - px) ** 2 + (PTS[:, 1] - py) ** 2
    return float(np.sqrt(d2.min()))


# 石柱家族。参考图里真正撑起"石林"观感的是**细长直筒柱**：直径沿高度几乎
# 不变、高宽比 3.5~9、柱顶被削断或崩掉一块。旧的 make_pillar 用 5 波瓣正弦调
# 制半径 + 只有 9 环，做出来是"一摞鼓起来的石饼"，近看像獠牙——这正是缺的
# 那种柱子。现在按 style 分四类：
#   plain  = 直筒圆柱（主力，占一半以上）
#   fluted = 古典凹槽柱（少量，靠路摆放做"英雄柱"）
#   blocky = 沉积层理柱（中景，横向台阶）
#   stump  = 断桩 / 矮岩块（压边，保留原有粗石块的观感）
def make_column(name, cx, cy, z0, z1, rad, style, tilt, phase, seed, bands=None):
    """z0 = 柱脚高度（贴地面），z1 = 柱顶高度。
    bands = [(带心高度, 半高), ...]，只有 fluted 会用到（浮雕带）。"""
    rng = random.Random(seed)
    sides = {"plain": rng.randint(12, 15), "fluted": 24,
             "blocky": rng.randint(9, 13), "stump": rng.randint(8, 12)}[style]
    rings = {"plain": rng.randint(11, 15), "fluted": 17,
             "blocky": 9, "stump": 6}[style]
    taper = {"plain": rng.uniform(0.05, 0.17), "fluted": rng.uniform(0.03, 0.09),
             "blocky": rng.uniform(0.12, 0.26), "stump": rng.uniform(0.30, 0.55)}[style]
    flutes = 12 if style == "fluted" else 0
    fdep = rng.uniform(0.055, 0.085) if style == "fluted" else 0.0

    H = z1 - z0
    # 石鼓：整根柱子分成 3~5 截，每截直径略有差异 -> 轮廓上能看出"一截一截砌起来"
    ndrum = max(2, rings // 4)
    drum_amp = {"plain": 0.045, "fluted": 0.022, "blocky": 0.0, "stump": 0.05}[style]
    drum_r = [1.0 + rng.uniform(-drum_amp, drum_amp * 0.8) for _ in range(ndrum)]
    # 逐环半径抖动：平滑随机游走，不做周期性鼓包
    jit, v = [], 0.0
    for _ in range(rings):
        v = v * 0.5 + rng.uniform(-1.0, 1.0) * 0.6
        jit.append(v)
    # 断顶：柱顶分 3~5 段台阶，模拟崩掉一块；42% 概率是平切顶
    segs = rng.randint(2, 4)
    levels = [rng.uniform(-0.055, 0.0) for _ in range(segs)]
    if rng.random() < 0.42:
        levels = [0.0] * segs
    seg_of = [min(segs - 1, int(s * segs / sides)) for s in range(sides)]
    dz_top = [levels[seg_of[s]] * H for s in range(sides)]

    # 柱头/柱础用**绝对尺寸**外扩（按比例会在 100 m 高的柱子上变成喇叭口）
    cap_r = min(rad * 0.14, 1.5) if style == "fluted" else 0.0
    neck_r = min(rad * 0.07, 0.7) if style == "fluted" else 0.0

    def rr_at(u):
        """柱身在该高度的基准半径（不含竖向条纹 / 凹槽调制）。"""
        kf = u * (rings - 1)
        k0 = max(0, min(rings - 1, int(math.floor(kf))))
        k1 = min(rings - 1, k0 + 1)
        f = kf - k0
        j = jit[k0] * (1.0 - f) + jit[k1] * f
        r = rad * (1.0 - taper * u) * (1.0 + 0.030 * j)
        r *= drum_r[min(ndrum - 1, int(k0 * ndrum / rings))]      # 石鼓直径差
        if style == "fluted":
            if u > 0.94:
                r += cap_r * (u - 0.94) / 0.06
            elif u > 0.88:
                r -= neck_r
            elif u < 0.05:
                r += cap_r * (1.0 - u / 0.05)
            elif u < 0.11:
                r -= neck_r
        return r

    verts = []
    for k in range(rings):
        u = k / (rings - 1)
        zz = z0 + H * u
        rr = rr_at(u)
        if style == "blocky":
            rr *= 1.0 + 0.09 * math.sin(k * 1.7 + phase * 5.0)   # 水平层理
        ox = tilt[0] * H * u
        oy = tilt[1] * H * u
        for s in range(sides):
            a = TAU * s / sides + phase
            r2 = rr
            if flutes:
                r2 *= 1.0 - fdep * (0.5 + 0.5 * math.cos(flutes * a))
            # 竖向风化条纹：相位只跟角度走，沿高度连续 -> 竖直的沟
            r2 *= 1.0 + 0.040 * math.sin(a * 3.0 + phase * 2.0) \
                     + 0.022 * math.sin(a * 7.0 + phase)
            px = cx + ox + r2 * math.cos(a)
            py = cy + oy + r2 * math.sin(a)
            pz = zz + (dz_top[s] if k == rings - 1 else 0.0)
            # 低频噪声侵蚀，破掉"完美圆柱"的塑料感
            nv = noise.noise_vector(Vector((px, py, pz)) * 0.045)
            amp = max(0.6, rad * 0.10)
            if style == "fluted" and (u > 0.94 or u < 0.05):
                amp *= 0.35      # 柱头/柱础保持硬棱，别被噪声啃圆
            px += nv.x * amp
            py += nv.y * amp
            pz += nv.z * amp * 1.4
            verts.append((px, py, pz))

    faces = []
    for k in range(rings - 1):
        for s in range(sides):
            q = (s + 1) % sides
            faces.append((k * sides + s, k * sides + q,
                          (k + 1) * sides + q, (k + 1) * sides + s))
    # 顶盖 / 底盖都用 fan：n-gon 在噪声扰动后不共面，Unity 会丢掉自交面
    base0 = (rings - 1) * sides
    top_c = len(verts)
    verts.append((cx + tilt[0] * H, cy + tilt[1] * H, z1 + max(dz_top) - 0.02 * rad))
    for s in range(sides):
        faces.append((base0 + s, base0 + (s + 1) % sides, top_c))
    bot_c = len(verts)
    verts.append((cx, cy, z0 - 0.5 * rad))
    for s in range(sides):
        faces.append(((s + 1) % sides, s, bot_c))

    # ---------- 浮雕带：只有 fluted（人工加工过的石柱）才有 ----------
    # 一圈凸出的箍带 + 一圈齿饰（dentil）。齿饰是真的几何块，靠硬棱吃光，
    # 不是贴图。单条带 ≈ 144（箍）+ 132（11 颗齿）= 276 tris。
    if style == "fluted" and bands:
        def stripe(a):
            """竖向风化条纹，和柱身同一套相位，保证带子和柱子咬合。"""
            return (1.0 + 0.040 * math.sin(a * 3.0 + phase * 2.0)
                    + 0.022 * math.sin(a * 7.0 + phase))

        noise_amp = max(0.6, rad * 0.10)

        def push(px, py, pz):
            nv = noise.noise_vector(Vector((px, py, pz)) * 0.045)
            verts.append((px + nv.x * noise_amp,
                          py + nv.y * noise_amp,
                          pz + nv.z * noise_amp * 1.4))

        for (zc, hb) in bands:
            u_c = (zc - z0) / H
            if not (0.02 < u_c < 0.955):
                continue
            BAND_DB.append((name, -cx, -cy, rad, zc, hb))
            u_lo = max(0.0, (zc - hb - z0) / H)
            u_hi = min(1.0, (zc + hb - z0) / H)
            ox_c = tilt[0] * H * u_c
            oy_c = tilt[1] * H * u_c
            r_ref = max(rr_at(u_c), rr_at(u_lo), rr_at(u_hi))
            bulge = rad * rng.uniform(0.070, 0.090)

            # 箍带剖面：底沿一道陡坎，上面一小段立面，顶沿缓坡收回去。
            # 顶面朝上会吃满天光，所以坡度做陡、面积压小，不然会白得像积雪。
            prof = ((0.00, None), (0.10, 0.32), (0.26, 0.88), (0.52, 1.00),
                    (0.82, 0.95), (0.94, 0.55), (1.00, None))
            # 崩口：随机几个角向段整段塌掉（只剩薄薄一层），免得看着像箍了个铁圈
            chip = [rng.random() < 0.15 for _ in range(sides)]
            base = len(verts)
            for ri, (tv, kr) in enumerate(prof):
                zz = zc - hb + 2.0 * hb * tv
                uu = (zz - z0) / H
                for s in range(sides):
                    a = TAU * s / sides + phase
                    if kr is None:
                        r_ = rr_at(uu) * stripe(a)
                        if flutes:
                            r_ *= 1.0 - fdep          # 默认凹槽谷底，保证埋进去
                        r_ -= 0.02 * rad
                    else:
                        kk = kr * (0.10 if chip[s] else 1.0)
                        r_ = r_ref * stripe(a) + bulge * kk
                    push(cx + ox_c + r_ * math.cos(a),
                         cy + oy_c + r_ * math.sin(a), zz)
            for ri in range(len(prof) - 1):
                for s in range(sides):
                    q = (s + 1) % sides
                    faces.append((base + ri * sides + s, base + ri * sides + q,
                                  base + (ri + 1) * sides + q,
                                  base + (ri + 1) * sides + s))
            # 上下沿各封一个扇面（都在柱身内部，看不见）。不封的话箍带是个
            # 开口筒，recalc_face_normals 会把它orient成朝里，法线整片反掉。
            b_bot = len(verts)
            verts.append((cx + ox_c, cy + oy_c, zc - hb))
            for s in range(sides):
                faces.append((b_bot, base + s, base + (s + 1) % sides))
            b_top = len(verts)
            verts.append((cx + ox_c, cy + oy_c, zc + hb))
            ring = base + (len(prof) - 1) * sides
            for s in range(sides):
                faces.append((b_top, ring + (s + 1) % sides, ring + s))

            # 齿饰：16 颗方块，卡在箍带上，随机崩掉 1~2 颗（废墟感）
            n_dent = 16
            z_lo = zc - hb * 0.66
            z_hi = zc + hb * 0.40
            for jt in range(n_dent):
                if rng.random() < 0.12:
                    continue
                a0 = TAU * (jt + 0.5) / n_dent + phase
                si = int(((a0 - phase) % TAU) / TAU * sides) % sides
                if chip[si]:
                    continue                          # 崩口处不长齿
                hw = (TAU / n_dent) * rng.uniform(0.22, 0.30)
                st = stripe(a0)
                r_in = rr_at(u_c) * st * (1.0 - (fdep if flutes else 0.0))
                r_out = rr_at(u_c) * st + bulge + rad * rng.uniform(0.030, 0.045)
                i0 = len(verts)
                for zz in (z_lo, z_hi):
                    for rr_ in (r_in, r_out):
                        for aa in (a0 - hw, a0 + hw):
                            push(cx + ox_c + rr_ * math.cos(aa),
                                 cy + oy_c + rr_ * math.sin(aa), zz)
                faces.extend([
                    (i0 + 0, i0 + 1, i0 + 3, i0 + 2),      # 底
                    (i0 + 4, i0 + 6, i0 + 7, i0 + 5),      # 顶
                    (i0 + 0, i0 + 4, i0 + 5, i0 + 1),      # 内侧
                    (i0 + 2, i0 + 3, i0 + 7, i0 + 6),      # 外正面
                    (i0 + 0, i0 + 2, i0 + 6, i0 + 4),      # 侧
                    (i0 + 1, i0 + 5, i0 + 7, i0 + 3),
                ])

    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # 自检：柱身侧面法线都该朝外。凹槽柱有浮雕带，一旦有整片朝里，说明箍带
    # 被当成开口筒 orient 反了，光照会一块黑一块亮。
    if style == "fluted" and bands:
        inward = 0
        for f in bm.faces:
            c = f.calc_center_median()
            rd = Vector((c.x - cx, c.y - cy, 0.0))
            if rd.length < 1e-3:
                continue
            if f.normal.dot(rd.normalized()) < -0.35:
                inward += 1
        if inward > 8:
            print(f"[warn] {name} inward normals {inward}/{len(bm.faces)}")
    bm.to_mesh(me)
    bm.free()
    me.update()
    for poly in me.polygons:
        poly.use_smooth = False     # 保留硬棱，"雕塑感"
    return ob


pillars = []
placed = []     # (x, y, rad) 已放置的柱子，用于防重叠
BAND_DB = []    # 浮雕带的 Unity 世界坐标，供调试/截图脚本定位


def site_ok(cx, cy, rad, min_lat):
    if min_dist_to_track(cx, cy) < min_lat:
        return False
    # 避开五个环脚 92 m 内（环腿区域），免得石柱和环腿打架
    if any(math.hypot(cx - g[0], cy - g[1]) < 92.0 for g in GATE_PTS):
        return False
    for (px, py, pr) in placed:
        if math.hypot(cx - px, cy - py) < (rad + pr) * 1.45 + 7.0:
            return False
    return True


def station_axes(i):
    """取中心线上第 i 点的切向/法向与路面高度（Blender z = Unity y）。"""
    p = PTS[i]
    tan = PTS[min(i + 1, len(PTS) - 1)] - PTS[max(i - 1, 0)]
    tn = math.hypot(tan[0], tan[1])
    if tn < 1e-6:
        return p, 0.0, 1.0, float(p[2])
    return p, -tan[1] / tn, tan[0] / tn, float(p[2])


# --- 第一遍：8 根凹槽"英雄柱"，均匀分布在全圈，靠路摆放 ---
n_hero = 8
for k in range(n_hero):
    i = int(round(len(PTS) * (k + 0.35) / n_hero)) % len(PTS)
    p, nx, ny, road_z = station_axes(i)
    side = 1.0 if k % 2 == 0 else -1.0
    off = RNG.uniform(46.0, 62.0) * side
    cx = float(p[0] + nx * off)
    cy = float(p[1] + ny * off)
    rad = RNG.uniform(5.5, 8.5)
    if not site_ok(cx, cy, rad, 44.0):
        continue
    hz = RNG.uniform(62.0, 108.0)                 # 高出路面多少
    z1 = road_z + hz
    # 英雄柱最近最显眼：3 道浮雕带
    hb = max(0.8, min(2.2, rad * 0.20))
    bands = [(road_z + hz * f, hb) for f in (0.14, 0.42, 0.70)]
    ob = make_column(f"Pillar_{len(pillars):03d}", cx, cy, GROUND_Z, z1, rad,
                     "fluted", (RNG.uniform(-0.02, 0.02), RNG.uniform(-0.02, 0.02)),
                     RNG.uniform(0, TAU), 6000 + k, bands=bands)
    pillars.append(ob)
    placed.append((cx, cy, rad))

# --- 第二遍：主体石柱群 ---
n_target = 380
attempts = 0
while len(pillars) < n_target and attempts < n_target * 18:
    attempts += 1
    i = RNG.randrange(len(PTS))
    p, nx, ny, road_z = station_axes(i)
    side = 1.0 if RNG.random() < 0.5 else -1.0
    near = RNG.random() < 0.66
    off = RNG.uniform(46.0, 130.0) if near else RNG.uniform(130.0, 430.0)
    cx = float(p[0] + nx * off * side + RNG.uniform(-13, 13))
    cy = float(p[1] + ny * off * side + RNG.uniform(-13, 13))

    roll = RNG.random()
    style = ("plain" if roll < 0.38 else
             ("fluted" if roll < 0.66 else
              ("blocky" if roll < 0.84 else "stump")))
    # 高出路面的高度 + 高宽比 -> 半径
    if style == "plain":
        hz = RNG.uniform(42.0, 150.0)
        if RNG.random() < 0.10:
            hz = RNG.uniform(150.0, 205.0)     # 少数"地标柱"，远高于其他
        ratio = RNG.uniform(3.6, 8.5)
    elif style == "fluted":
        hz = RNG.uniform(45.0, 115.0)          # 凹槽柱只做高的，矮了看不出雕刻
        ratio = RNG.uniform(4.2, 6.8)
    elif style == "blocky":
        hz = RNG.uniform(20.0, 64.0)
        ratio = RNG.uniform(2.0, 3.4)
    else:
        hz = RNG.uniform(8.0, 30.0)
        ratio = RNG.uniform(1.6, 3.0)
    if not near:
        hz *= 1.25
        ratio *= 1.15
    rad = max(2.4, hz / (2.0 * ratio))
    if not site_ok(cx, cy, rad, 44.0):
        continue
    z1 = road_z + hz
    tilt = (RNG.uniform(-0.06, 0.06), RNG.uniform(-0.06, 0.06))
    bands = None
    if style == "fluted":
        hb = max(0.8, min(2.2, rad * 0.20))
        # 近带两道（视野里看得见），远带一道（省钱）
        bands = ([(road_z + hz * 0.20, hb), (road_z + hz * 0.55, hb)]
                 if near else [(road_z + hz * 0.34, hb)])
    ob = make_column(f"Pillar_{len(pillars):03d}", cx, cy, GROUND_Z, z1, rad,
                     style, tilt, RNG.uniform(0, TAU), 7000 + len(pillars),
                     bands=bands)
    pillars.append(ob)
    placed.append((cx, cy, rad))

print(f"[stoneforest] pillars: {len(pillars)}")

# 浮雕带清单：name  ux  uz  rad  y  hb   （Unity 世界坐标，空格分隔）
with open(os.path.join(OUT, "bands.txt"), "w", encoding="utf-8") as f:
    for (nm, ux, uz, rd, yz, hb) in BAND_DB:
        f.write(f"{nm} {ux:.2f} {uz:.2f} {rd:.2f} {yz:.2f} {hb:.2f}\n")
print(f"[stoneforest] relief bands: {len(BAND_DB)}")


# ================================================================ 导出
# 天空环和石柱分成两组 FBX，方便在 Unity 里分别挂材质。
def export_group(name, objs):
    for ob in bpy.context.scene.objects:
        ob.select_set(False)
    for ob in objs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    fbx = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx, use_selection=True, object_types={'MESH'},
        axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_NONE',
        mesh_smooth_type='FACE', use_mesh_modifiers=True,
    )
    tris = sum(len(me.polygons) for ob in objs for me in [ob.data])
    print(f"[stoneforest] exported {name}.fbx  {os.path.getsize(fbx)/1024:.0f} KB  "
          f"{len(objs)} objects ~{tris} faces")


if EXPORT:
    export_group("sky_rings", sky_rings)
    export_group("stone_pillars", pillars)
else:
    print("[stoneforest] EXPORT=0, 未写出 FBX")
