"""
给 2500m 灰模补 UV 并重新导出 FBX
==================================
拓扑：ribbon 由规则矩形截面扫描而成，顶点 = 截面数 × 4，
      poly.index % 4 即截面局部编号：0=顶面 1=外侧面 2=底面 3=内侧面。

UV 策略（单位 = 米，由材质 tiling 控制缩放）：
  UV0  顶/底面：u = 横向米数, v = 沿路弧长米数        → 沥青铺装（按真实尺寸，不拉伸）
       侧面   ：u = 沿路弧长米数, v = 垂直高度米数
  UV1  顶面：u = 归一化横向 0..1, v = 沿路弧长米数    → 车道线 / 路缘石（按路宽定位）
"""
import bpy
import json
import math
import os
import sys

BLEND = r"D:\Unity\vr_racing\Docs\Feasibility\TrackCenterline\Greybox\track_greybox.blend"
FBX_OUT = r"D:\Unity\vr_racing\Assets\_Game\Environment\NewTrack\track_2500_greybox.fbx"
STATS_OUT = r"D:\Unity\vr_racing\Docs\Feasibility\TrackCenterline\Greybox\uv_stats.json"

RIBBONS = ["Road_Deck", "Ring_Body", "Kerb_L", "Kerb_R", "Guardrail_L", "Guardrail_R"]
FRAMES = [n for n in
          ["PORT_A_Frame_L", "PORT_A_Frame_R", "PORT_A_Frame_Top",
           "PORT_B_Frame_L", "PORT_B_Frame_R", "PORT_B_Frame_Top"]
          if bpy.data.objects.get(n)]


def v3(v):
    return (v.x, v.y, v.z)


def sub(a, b):
    return (a[0] - b[0], a[1] - b[1], a[2] - b[2])


def length(a):
    return math.sqrt(a[0] ** 2 + a[1] ** 2 + a[2] ** 2)


def uv_on_ribbon(ob, stats):
    me = ob.data
    n = len(me.vertices) // 4
    co = [v3(v.co) for v in me.vertices]

    centers = []
    widths = []
    heights = []
    for i in range(n):
        b = i * 4
        c = [(co[b + k][0] + co[b + (k + 1) % 4][0]) / 2.0 for k in range(3)]
        # 中心用 4 点平均更稳
        c = tuple(sum(co[b + k][d] for k in range(4)) / 4.0 for d in range(3))
        centers.append(c)
        widths.append(length(sub(co[b + 1], co[b])))
        heights.append(length(sub(co[b + 3], co[b])))

    # 弧长
    s = [0.0]
    for i in range(1, n):
        s.append(s[-1] + length(sub(centers[i], centers[i - 1])))

    if "UVMap" in me.uv_layers:
        me.uv_layers.remove(me.uv_layers["UVMap"])
    uv0 = me.uv_layers.new(name="UVMap")
    uv1 = me.uv_layers.new(name="UV1")

    for p in me.polygons:
        k = p.index % 4
        i = p.index // 4
        i2 = min(i + 1, n - 1)
        verts = list(p.vertices)
        # verts 顺序: (i*4+k, i*4+k2, (i+1)*4+k2, (i+1)*4+k)
        if k in (0, 2):
            w0, w1 = widths[i], widths[i2]
            uvs0 = [(0.0, s[i]), (w0, s[i]), (w1, s[i2]), (0.0, s[i2])]
            uvs1 = [(0.0, s[i]), (1.0, s[i]), (1.0, s[i2]), (0.0, s[i2])]
        else:
            h0, h1 = heights[i], heights[i2]
            uvs0 = [(s[i], 0.0), (s[i], h0), (s[i2], h1), (s[i2], 0.0)]
            uvs1 = [(s[i], 0.0), (s[i], 1.0), (s[i2], 0.0), (s[i2], 0.0)]
        for li, lp in enumerate(p.loop_indices):
            uv0.data[lp].uv = uvs0[li]
            uv1.data[lp].uv = uvs1[li]

    # 首尾封口面（若存在 3/4 顶点且不在 i*4+k 规则内）用简单投影
    for p in me.polygons:
        if p.index >= (n - 1) * 4:
            for lp in p.loop_indices:
                vi = me.loops[lp].vertex_index
                x, y, z = co[vi]
                uv0.data[lp].uv = (x * 0.25, y * 0.25)
                uv1.data[lp].uv = (0.5, 0.5)

    stats[ob.name] = {
        "sections": n,
        "length_m": round(s[-1], 1),
        "width_min_m": round(min(widths), 2),
        "width_max_m": round(max(widths), 2),
        "height_m": round(sum(heights) / len(heights), 2),
    }


def uv_on_box(ob, tile=2.0):
    """端口框：按面法线做盒投影。"""
    me = ob.data
    if "UVMap" in me.uv_layers:
        me.uv_layers.remove(me.uv_layers["UVMap"])
    uv = me.uv_layers.new(name="UVMap")
    for p in me.polygons:
        nrm = p.normal
        ax = max(range(3), key=lambda a: abs(nrm[a]))
        for lp in p.loop_indices:
            v = me.vertices[me.loops[lp].vertex_index].co
            if ax == 0:
                u, w = v.y, v.z
            elif ax == 1:
                u, w = v.x, v.z
            else:
                u, w = v.x, v.y
            uv.data[lp].uv = (u / tile, w / tile)


def main():
    stats = {}
    for name in RIBBONS:
        ob = bpy.data.objects.get(name)
        if ob is None:
            print(f"[uv] MISSING {name}")
            continue
        uv_on_ribbon(ob, stats)
        print(f"[uv] {name}: {stats[name]}")
    for name in FRAMES:
        uv_on_box(bpy.data.objects[name])
        print(f"[uv] {name}: box projected")

    # 选中并导出
    bpy.ops.object.select_all(action='DESELECT')
    export = [bpy.data.objects[n] for n in RIBBONS + FRAMES]
    for ob in export:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = export[0]

    os.makedirs(os.path.dirname(FBX_OUT), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
        use_selection=True,
        object_types={'MESH'},
        apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_NONE',
        axis_forward='-Z',
        axis_up='Y',
        mesh_smooth_type='FACE',
        use_mesh_modifiers=True,
        bake_anim=False,
    )
    print(f"[uv] exported -> {FBX_OUT}")

    with open(STATS_OUT, "w", encoding="utf-8") as f:
        json.dump(stats, f, ensure_ascii=False, indent=2)
    print("[uv] stats ->", STATS_OUT)


main()
