"""
远景地物：山脊剪影 / 树林 / 石柱
================================
为「巨石环界」补远景。全部几何在 Blender 里按 Unity 世界坐标生成，导出参数
与赛道 / 石环 FBX 完全一致，导入 Unity 后放到场景原点即可对齐。

    Unity (X, Y, Z)  ->  Blender (-X, Z, -Y)
    Blender (x, y, z) ->  Unity (-x, z, -y)

约束：
  * VR 主相机 far clip = 1000 m，所以山体最远只放到 ~980 m；
    更远的层次交给 skybox 里的剪影带。
  * 赛道平面尺度约 600 x 525 m，树林带从 520 m 起，山脊从 760 m 起，
    保证不挡住 s=200/700/1200/1700/2250 的五个穿行环。
  * 地面 Preview_Ground 在 y = -33，所有几何底边压到 -50 以下，避免漏缝。

运行：
  EXPORT=1 blender.exe -b -P build_distant.py
"""

import bpy
import math
import os
import random

OUT = r"D:\Unity\vr_racing\Docs\Feasibility\DistantScenery"
EXPORT = os.environ.get("EXPORT", "0") == "1"
RNG = random.Random(20261127)

GROUND_Y = -33.0
BOTTOM_Y = -52.0
TAU = 2.0 * math.pi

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


def make_mesh(name, verts, faces):
    me = bpy.data.meshes.new(name + "_mesh")
    me.from_pydata(verts, [], faces)
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    return ob


def ridged(s, power=3):
    v = abs(math.sin(s))
    return v ** power


def ridge_profile(theta, cfg):
    """无缝环形山脊高度函数：整数倍频保证 theta=0/2pi 接缝一致。"""
    a = cfg["amp"]
    h = cfg["base"]
    h += a * 0.42 * math.sin(2 * theta + cfg["p0"])
    h += a * 0.27 * math.sin(5 * theta + cfg["p1"])
    h += a * 0.17 * math.sin(11 * theta + cfg["p2"])
    h += a * 0.13 * (ridged(7 * theta + cfg["p3"], 3) - 0.35)
    h += a * 0.08 * math.sin(29 * theta + cfg["p4"])
    return max(cfg["min"], h)


def build_ridge(name, cfg, n=720):
    """有厚度的环形山脊：内立面 + 顶部 + 外立面，底面不封（埋在地面下）。"""
    verts = []
    faces = []
    for i in range(n):
        th = TAU * i / n
        r = cfg["radius"]
        r += cfg["wobble"] * (0.60 * math.sin(3 * th + cfg["p2"])
                              + 0.40 * math.cos(8 * th + cfg["p0"]))
        h = ridge_profile(th, cfg)
        top = GROUND_Y + h
        ro = r + cfg["depth"]
        verts.append(B(r * math.cos(th), BOTTOM_Y, r * math.sin(th)))
        verts.append(B(r * math.cos(th), top, r * math.sin(th)))
        verts.append(B(ro * math.cos(th), top, ro * math.sin(th)))
        verts.append(B(ro * math.cos(th), BOTTOM_Y, ro * math.sin(th)))

    for i in range(n):
        j = (i + 1) % n
        a, b = 4 * i, 4 * j
        # 内立面 / 顶面 / 外立面（顺序不影响，远景 shader 用 Cull Off + 双面光照）
        faces.append((a + 0, b + 0, b + 1, a + 1))
        faces.append((a + 1, b + 1, b + 2, a + 2))
        faces.append((a + 2, b + 2, b + 3, a + 3))

    ob = make_mesh(name, verts, faces)
    print(f"[distant] {name}: {n} samples, {len(verts)} verts, {len(faces) * 2} tris")
    return ob


def build_forest(n_trees=760):
    """低多边形针叶树带：5 边锥体，合并成一个 mesh，无碰撞、无阴影。"""
    verts = []
    faces = []
    placed = 0
    attempts = 0
    while placed < n_trees and attempts < n_trees * 20:
        attempts += 1
        th = RNG.uniform(0.0, TAU)
        r = RNG.uniform(520.0, 665.0)
        x, z = r * math.cos(th), r * math.sin(th)
        # 赛道最大包围约 x=300 / z=265，离路面留出 200 m 以上
        if abs(x) < 370 and abs(z) < 330:
            continue
        h = RNG.uniform(11.0, 23.0)
        rad = RNG.uniform(3.2, 6.0)
        base = RNG.uniform(0.0, TAU)
        sectors = 5
        start = len(verts)
        # 三层：底 / 腰 / 尖，轮廓不是光滑圆锥
        for k, (y_off, rr) in enumerate(((0.0, rad), (h * 0.58, rad * 0.52), (h, 0.0))):
            for s in range(sectors):
                a = base + TAU * s / sectors
                verts.append(B(x + rr * math.cos(a), GROUND_Y - 1.5 + y_off,
                               z + rr * math.sin(a)))
        for s in range(sectors):
            q = (s + 1) % sectors
            faces.append((start + s, start + q, start + sectors + q, start + sectors + s))
            faces.append((start + sectors + s, start + sectors + q, start + 2 * sectors + s))
        placed += 1

    ob = make_mesh("Forest_Band", verts, faces)
    print(f"[distant] Forest_Band: {placed} trees, {len(faces)} tris")
    return ob


def build_spires(n=16):
    """少量风化石柱：给中景尺度参照，呼应石环主题但数量很低。"""
    verts = []
    faces = []
    for k in range(n):
        th = RNG.uniform(0.0, TAU)
        r = RNG.uniform(590.0, 735.0)
        cx, cz = r * math.cos(th), r * math.sin(th)
        if abs(cx) < 390 and abs(cz) < 350:
            continue
        h = RNG.uniform(38.0, 92.0)
        rad = RNG.uniform(9.0, 19.0)
        sides = 6
        base = RNG.uniform(0.0, TAU)
        start = len(verts)
        rings = ((BOTTOM_Y, rad * 1.18), (GROUND_Y + h * 0.35, rad),
                 (GROUND_Y + h * 0.80, rad * 0.62), (GROUND_Y + h, rad * 0.20))
        for yi, (y, rr) in enumerate(rings):
            for s in range(sides):
                a = base + TAU * s / sides + (0.09 * math.sin(yi * 2.1 + s))
                jr = rr * (0.86 + 0.28 * RNG.random())
                verts.append(B(cx + jr * math.cos(a), y, cz + jr * math.sin(a)))
        for yi in range(len(rings) - 1):
            for s in range(sides):
                q = (s + 1) % sides
                a = start + yi * sides + s
                b = start + yi * sides + q
                c = start + (yi + 1) * sides + q
                d = start + (yi + 1) * sides + s
                faces.append((a, b, c, d))
        faces.append(tuple(start + (len(rings) - 1) * sides + s for s in range(sides)))
    ob = make_mesh("Rock_Spires", verts, faces)
    print(f"[distant] Rock_Spires: {len(faces)} tris")
    return ob


RIDGES = [
    ("Ridge_Far", dict(radius=970.0, depth=48.0, base=86.0, amp=74.0, min=38.0,
                       wobble=36.0, p0=0.3, p1=1.7, p2=2.9, p3=0.8, p4=2.2)),
    ("Ridge_Near", dict(radius=790.0, depth=42.0, base=58.0, amp=52.0, min=24.0,
                        wobble=28.0, p0=2.1, p1=0.4, p2=1.2, p3=2.6, p4=0.5)),
]

objs = [build_ridge(name, cfg) for name, cfg in RIDGES]
objs.append(build_forest())
objs.append(build_spires())

if EXPORT:
    for ob in bpy.data.objects:
        ob.select_set(False)
    for ob in objs:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    fbx = os.path.join(OUT, "distant_scenery.fbx")
    bpy.ops.export_scene.fbx(
        filepath=fbx,
        use_selection=True,
        axis_forward='-Z',
        axis_up='Y',
        bake_space_transform=True,
        object_types={'MESH'},
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_NONE',
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True,
    )
    print(f"[distant] exported {fbx} ({os.path.getsize(fbx) / 1024:.0f} KB)")
else:
    print("[distant] EXPORT=0, FBX 未写出")
