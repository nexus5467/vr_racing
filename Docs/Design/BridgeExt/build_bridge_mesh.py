r"""石林出口斜拉桥 · Blender 网格生成器（设计预览，不进场景）
================================================================================
读 design_bridge.json，生成：
  · bridge_preview.fbx  —— 完整桥（路面/箱梁/护栏/塔/索/墩），FBX 导出参数照项目惯例
  · bridge_effect.png   —— 接近参考图构图的效果图（双塔密索 + 落日 + 海面）

坐标：JSON 是 Unity 世界坐标（Y-up）。Blender 用 Z-up，导入时做 (x,y,z)_unity -> (x,-z,y)_blender，
FBX 导出 axis_forward=-Z, axis_up=Y, bake_space_transform=True 还原回 Unity。
"""
import json
import math
import os

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
D = json.load(open(os.path.join(HERE, "design_bridge.json"), encoding="utf-8"))

# 车道线 UV 的 v 起点：接上出口段 Exit_Deck 末端（全局沿路弧长），接缝处虚线相位连续。
# exit_1300_mesh.json: along_range_m = [2502.662, 3803.352]
_EXIT_META = os.path.normpath(os.path.join(HERE, "..", "TrackExtB", "exit_1300_mesh.json"))
try:
    UV_V0 = float(json.load(open(_EXIT_META, encoding="utf-8"))["along_range_m"][1])
except Exception:
    UV_V0 = 3803.352
print("UV_V0 =", UV_V0)


def U(p):
    """Unity (x,y,z) -> Blender (-x, -z, y)
    项目 FBX 约定 Blender(bx,by,bz)->Unity(-bx,bz,-by)，故 Unity->Blender 需 (-x,-z,y)。
    早先写成 (x,-z,y) 导致导入 Unity 后 x 反号（bounds center +2768 而非 -2768）。2026-11-30 修正。
    """
    return Vector((-p[0], -p[2], p[1]))


def fresh():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)


def mat(name, color, rough=.55, metal=.0, emit=None):
    m = bpy.data.materials.new(name)
    m.diffuse_color = (*color, 1)
    m.use_nodes = True
    nt = m.node_tree
    bs = None
    for nd in nt.nodes:
        if nd.type == "BSDF_PRINCIPLED":
            bs = nd
            break
    if bs is None:
        bs = nt.nodes.new("ShaderNodeBsdfPrincipled")
    for key, val in [("Base Color", (*color, 1)), ("Roughness", rough), ("Metallic", metal)]:
        if key in bs.inputs:
            bs.inputs[key].default_value = val
    if emit:
        for key, val in [("Emission Color", (*emit, 1)), ("Emission Strength", 1.0)]:
            if key in bs.inputs:
                bs.inputs[key].default_value = val
    return m


class RoadGeo:
    """桥面专用：带 UV0(米) / UV1(归一化横向, 沿路米)，供 VRRacing/TrackSurface 画车道线。

    与出口段 Exit_Deck 的 UV 约定逐项一致：
      UV0 = (横向米 0..宽, 沿路米)          —— 沥青贴图铺贴
      UV1 = (归一化横向 0=驾驶员左 .. 1=右, 沿路米) —— 中心虚线 across=0.5
    v 从出口段末端的全局弧长接起来，接缝处虚线相位不跳。
    """

    def __init__(self):
        self.v = []
        self.f = []
        self.uv0 = []
        self.uv1 = []

    def quad(self, a, b, c, d, uv0, uv1):
        i = len(self.v)
        self.v.extend([tuple(a), tuple(b), tuple(c), tuple(d)])
        self.f.append((i, i + 1, i + 2, i + 3))
        self.uv0.extend(uv0)
        self.uv1.extend(uv1)

    def mesh(self, name, material=None):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        me.validate()
        me.update()
        u0 = me.uv_layers.new(name="UVMap")
        u1 = me.uv_layers.new(name="UV1")
        for p in me.polygons:
            for lp in p.loop_indices:
                vi = me.loops[lp].vertex_index
                u0.data[lp].uv = self.uv0[vi]
                u1.data[lp].uv = self.uv1[vi]
        ob = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(ob)
        if material:
            ob.data.materials.append(material)
        return ob


class Geo:
    def __init__(self):
        self.v = []
        self.f = []

    def quad(self, a, b, c, d):
        i = len(self.v)
        self.v.extend([tuple(a), tuple(b), tuple(c), tuple(d)])
        self.f.append((i, i + 1, i + 2, i + 3))

    def prism(self, corners2d, z0, z1):
        """沿 +z 挤出二维多边形（Blender z = Unity y）"""
        n = len(corners2d)
        bot = [len(self.v) + i for i in range(n)]
        for x, y in corners2d:
            self.v.append((x, y, z0))
        top = [len(self.v) + i for i in range(n)]
        for x, y in corners2d:
            self.v.append((x, y, z1))
        self.f.append(tuple(bot[::-1]))
        self.f.append(tuple(top))
        for i in range(n):
            j = (i + 1) % n
            self.f.append((bot[i], bot[j], top[j], top[i]))

    def box(self, center, half):
        cx, cy, cz = center
        hx, hy, hz = half
        self.prism([(cx - hx, cy - hy), (cx + hx, cy - hy),
                    (cx + hx, cy + hy), (cx - hx, cy + hy)], cz - hz, cz + hz)

    def cylinder(self, a, b, r, seg=8):
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        tmp = Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0))
        u = d.cross(tmp).normalized()
        w = d.cross(u).normalized()
        ring0, ring1 = [], []
        for k in range(seg):
            th = 2 * math.pi * k / seg
            off = (u * math.cos(th) + w * math.sin(th)) * r
            ring0.append(tuple(a + off)); ring1.append(tuple(b + off))
        base = len(self.v)
        self.v.extend(ring0); self.v.extend(ring1)
        for k in range(seg):
            j = (k + 1) % seg
            self.f.append((base + k, base + j, base + seg + j, base + seg + k))
        self.f.append(tuple(base + k for k in range(seg - 1, -1, -1)))
        self.f.append(tuple(base + seg + k for k in range(seg)))

    def mesh(self, name, material=None):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        me.update()
        ob = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(ob)
        if material:
            ob.data.materials.append(material)
        return ob


def build_road(g, m_deck, m_body, m_wall, m_fence):
    P = D["path"]
    n = len(P)
    hw = 11.0            # 桥面半宽：与出口段 Exit_Deck（±11.0）一致，接缝不出现 1 m 台阶
    ho = 11.0
    body_depth = 5.0
    deck_t = 1.2
    LAT = 10.79          # 防撞墙中心（墙厚 0.42：10.58..11.00，与出口段 Exit_Wall 完全同规格）
    WALL_T = 0.42
    WALL_TOP = 1.15
    FENCE_TOP = 1.75
    RAIL_H = (1.32, 1.51, 1.70)
    RAIL_R = 0.035
    POST_W = 0.05
    up = Vector((0, 0, 1))

    def frame(i):
        """第 i 站：位置 / 水平切向 / 水平侧向（Blender 坐标）"""
        i0, i1 = max(0, i - 1), min(n - 1, i + 1)
        a, b = U(P[i0]), U(P[i1])
        t = (b - a)
        t.z = 0
        t = t.normalized()
        side = Vector((-t.y, t.x, 0)).normalized()
        return U(P[i]), side, t

    # 用相邻点差分算侧向（Unity 水平右 = cross(T,up)）
    road = RoadGeo(); body = Geo(); walls = Geo(); fence = Geo()
    SP = D["s"]                      # 沿路弧长（米），与 path 同长
    W_FULL = 2.0 * hw
    for i in range(n - 1):
        a, b = U(P[i]), U(P[i + 1])
        t = (b - a).normalized()
        side = Vector((-t.y, t.x, 0)).normalized()   # 水平侧向（Blender XY 平面）；指向驾驶员左侧
        va, vb = UV_V0 + SP[i], UV_V0 + SP[i + 1]
        # 路面顶面（4 角）
        # aL/aR = 减/加 side → aL 是驾驶员右侧、aR 是左侧 → u=0 在左，与主赛道/出口段一致
        aL, aR = a - side * hw, a + side * hw
        bL, bR = b - side * hw, b + side * hw
        road.quad(aL, bL, bR, aR,
                  uv0=[(W_FULL, va), (W_FULL, vb), (0.0, vb), (0.0, va)],
                  uv1=[(1.0, va), (1.0, vb), (0.0, vb), (0.0, va)])
        # 箱梁（简化为梯形：底宽 10.98）
        aBL, aBR = a - side * 10.98, a + side * 10.98
        bBL, bBR = b - side * 10.98, b + side * 10.98
        dz = Vector((0, 0, -body_depth))
        # 底面：朝下，标线不看这里，给常数 UV 即可
        road.quad(aL + dz, aR + dz, bR + dz, bL + dz,
                  uv0=[(0.0, va), (W_FULL, va), (W_FULL, vb), (0.0, vb)],
                  uv1=[(0.0, va), (1.0, va), (1.0, vb), (0.0, vb)])
        body.quad(aR, aR + dz, bR + dz, bR)
        body.quad(aL + dz, aL, bL, bL + dz)
        # 两侧防撞墙：0.42 厚实体（10.58..11.00），与出口段断面同规格；六面封闭，两侧都有面
        for sgn in (-1, 1):
            a_out = a + side * (sgn * ho)
            b_out = b + side * (sgn * ho)
            a_in = a + side * (sgn * (ho - WALL_T))
            b_in = b + side * (sgn * (ho - WALL_T))
            up_t = up * WALL_TOP
            dn_t = -up * deck_t
            # 内侧面
            walls.quad(a_in, b_in, b_in + up_t, a_in + up_t)
            # 外侧面
            walls.quad(a_out + up_t, b_out + up_t, b_out, a_out)
            # 顶面
            walls.quad(a_in + up_t, a_out + up_t, b_out + up_t, b_in + up_t)
            # 底面（贴桥面下皮，遮住与箱梁之间的缝）
            walls.quad(a_out + dn_t, b_out + dn_t, b_in + dn_t, a_in + dn_t)

    # 桥面栏杆：立柱（每 4 m）+ 三道横杆，总高 1.75 m。与出口段 Exit_Fence 同规格。
    step = 2                                  # 采样点间隔 = 2 个站 = 4 m
    idx = list(range(0, n, step))
    if idx[-1] != n - 1:
        idx.append(n - 1)
    for sgn in (-1, 1):
        lat = sgn * LAT
        for h in RAIL_H:
            for k in range(len(idx) - 1):
                p0, s0, _ = frame(idx[k])
                p1, s1, _ = frame(idx[k + 1])
                ring0 = [p0 + s0 * (lat - RAIL_R) + up * (h - RAIL_R),
                         p0 + s0 * (lat + RAIL_R) + up * (h - RAIL_R),
                         p0 + s0 * (lat + RAIL_R) + up * (h + RAIL_R),
                         p0 + s0 * (lat - RAIL_R) + up * (h + RAIL_R)]
                ring1 = [p1 + s1 * (lat - RAIL_R) + up * (h - RAIL_R),
                         p1 + s1 * (lat + RAIL_R) + up * (h - RAIL_R),
                         p1 + s1 * (lat + RAIL_R) + up * (h + RAIL_R),
                         p1 + s1 * (lat - RAIL_R) + up * (h + RAIL_R)]
                for j in range(4):
                    j2 = (j + 1) % 4
                    fence.quad(ring0[j], ring0[j2], ring1[j2], ring1[j])
        # 立柱
        for i in idx:
            p, s, t = frame(i)
            c0 = p - t * POST_W
            c1 = p + t * POST_W
            lo, hi = 1.14, FENCE_TOP
            r0 = [c0 + s * (lat - POST_W) + up * lo, c0 + s * (lat + POST_W) + up * lo,
                  c0 + s * (lat + POST_W) + up * hi, c0 + s * (lat - POST_W) + up * hi]
            r1 = [c1 + s * (lat - POST_W) + up * lo, c1 + s * (lat + POST_W) + up * lo,
                  c1 + s * (lat + POST_W) + up * hi, c1 + s * (lat - POST_W) + up * hi]
            for j in range(4):
                j2 = (j + 1) % 4
                fence.quad(r0[j], r0[j2], r1[j2], r1[j])
            fence.quad(r0[3], r0[2], r0[1], r0[0])
            fence.quad(r1[0], r1[1], r1[2], r1[3])

    road.mesh("Bridge_Deck", m_deck)
    body.mesh("Bridge_Body", m_body)
    walls.mesh("Bridge_Wall", m_wall)
    fence.mesh("Bridge_Fence", m_fence)
    print("FENCE quads=%d  posts/side=%d" % (len(fence.f), len(idx)))


def build_towers(g, m_white):
    g2 = Geo()
    for t in D["towers"]:
        base = U(t["pos"])
        h = t["height"]
        latU = None
        # 横向方向：从 JSON 的 TOWER_LAT 无法直接取，用 heading 叉乘
        heading = D["params"].get("heading", None)
        # 从 path 首两点推 heading（Unity）
        p0, p1 = D["path"][0], D["path"][1]
        hU = Vector((p1[0] - p0[0], 0, p1[2] - p0[2])).normalized()
        rU = Vector((hU.z, 0, -hU.x))
        sideB = U((rU.x, 0, rU.z)) - U((0, 0, 0))  # Unity 方向转 Blender 向量
        sideB = Vector((rU.x, -rU.z, 0)).normalized()
        for lr in (-1, 1):
            c = base + sideB * (lr * t["lat"])
            w0, w1 = t["base_w"] / 2, t["top_w"] / 2
            d0, d1 = t["base_d"] / 2, t["top_d"] / 2
            # 用四棱台：底 4 角 / 顶 4 角（在 Blender XY 平面）
            fwdB = Vector((hU.x, -hU.z, 0)).normalized()
            c_bot = [c + fwdB * w0 + sideB * d0 * s for s in (-1, 1)]
            bot = [c - fwdB * w0 - sideB * d0, c + fwdB * w0 - sideB * d0,
                   c + fwdB * w0 + sideB * d0, c - fwdB * w0 + sideB * d0]
            top = [c - fwdB * w1 - sideB * d1 + Vector((0, 0, h)),
                   c + fwdB * w1 - sideB * d1 + Vector((0, 0, h)),
                   c + fwdB * w1 + sideB * d1 + Vector((0, 0, h)),
                   c - fwdB * w1 + sideB * d1 + Vector((0, 0, h))]
            ii = len(g2.v)
            g2.v.extend([tuple(x) for x in bot]); g2.v.extend([tuple(x) for x in top])
            g2.f.append((ii, ii + 1, ii + 2, ii + 3))
            g2.f.append((ii + 7, ii + 6, ii + 5, ii + 4))
            for k in range(4):
                j = (k + 1) % 4
                g2.f.append((ii + k, ii + j, ii + 4 + j, ii + 4 + k))
        # 门塔横梁（连接两柱）
        for fr in t["crossbeam_fracs"]:
            z = base.z + h * fr
            a = base - sideB * t["lat"]
            b = base + sideB * t["lat"]
            g2.box(tuple((a + b) / 2 + Vector((0, 0, z - base.z))),
                   (0.9, 1.6, 1.0))
    g2.mesh("Bridge_Towers", m_white)


def build_cables(g, m_cable):
    g2 = Geo()
    for c in D["cables"]:
        g2.cylinder(U(c["top"]), U(c["deck"]), 0.11, seg=6)
    g2.mesh("Bridge_Cables", m_cable)


def build_piers(g, m_white):
    g2 = Geo()
    for p in D["piers"]:
        c = U(p["pos"])
        topz = c.z - 5.0   # 箱梁底
        botz = p["sea_bottom"]
        hz = (topz + botz) / 2
        halfz = (topz - botz) / 2
        g2.cylinder((c.x, c.y, botz), (c.x, c.y, topz), 2.2, seg=4)
        # 盖梁
        g2.box((c.x, c.y, topz - 0.2), (p["top_w"] / 2, p["top_d"] / 2, p["cap_h"] / 2))
    g2.mesh("Bridge_Piers", m_white)


def build_sea(m_sea):
    bpy.ops.mesh.primitive_plane_add(size=2, location=(0, 0, 2 - 0.15))
    ob = bpy.context.object
    ob.name = "Sea"
    ob.scale = (3600, 3600, 1)
    ob.data.materials.append(m_sea)


def build_sun(m_sun, center):
    """落日：面向相机的发光圆盘（用球体近似，放置在远处）"""
    bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=24, radius=260, location=center)
    ob = bpy.context.object
    ob.name = "Sun"
    ob.data.materials.append(m_sun)


def setup_scene():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x = 1080
    sc.render.resolution_y = 1350
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.world.color = (0.06, 0.14, 0.38)
    # 天空渐变（world nodes）
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.035, 0.10, 0.34, 1)
    bg.inputs["Strength"].default_value = 0.9
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"


def add_sunlight():
    # 侧逆光：从桥側后方打暖光，塔身仍白亮，海面有暖色反射
    bpy.ops.object.light_add(type="SUN", location=(-2700, 380, 400))
    sun = bpy.context.object
    sun.data.energy = 3.0
    sun.data.color = (1.0, 0.74, 0.45)
    direction = Vector((0.5, -0.55, -0.65))  # 光线朝相机侧下
    sun.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
    # 补一盏冷色环境方向光保证塔身不发黑
    bpy.ops.object.light_add(type="SUN", location=(-1500, -800, 500))
    fill = bpy.context.object
    fill.data.energy = 1.1
    fill.data.color = (0.72, 0.82, 1.0)
    fill.rotation_euler = Vector((-0.3, 0.5, -0.8)).to_track_quat("-Z", "Y").to_euler()


def setup_camera():
    # 参考图构图：从石林侧（桥的北侧）低机位斜看双塔+主跨+落日
    # 桥在 Blender 里沿 x 从 -1473 到 -3168、y≈134..302；机位放桥的 y 负侧
    bpy.ops.object.camera_add(location=(-1950, -600, 70))
    cam = bpy.context.object
    cam.name = "Cam"
    target = Vector((-2800, 260, 120))
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 30
    cam.data.sensor_width = 36
    cam.data.clip_end = 40000
    bpy.context.scene.camera = cam


def main():
    fresh()
    m_deck = mat("M_Deck", (0.78, 0.80, 0.84), rough=.72)
    m_body = mat("M_Body", (0.66, 0.69, 0.74), rough=.8)
    m_wall = mat("M_Wall", (0.84, 0.85, 0.88), rough=.65)
    m_fence = mat("M_Fence", (0.80, 0.82, 0.86), rough=.55, metal=.25)
    m_white = mat("M_White", (0.86, 0.87, 0.88), rough=.6)
    m_cable = mat("M_Cable", (0.72, 0.75, 0.80), rough=.5, metal=.2)
    m_sea = mat("M_Sea", (0.02, 0.10, 0.34), rough=.22, metal=.45)
    m_sun = mat("M_Sun", (1.0, 0.30, 0.05), rough=1.0, emit=(1.0, 0.25, 0.02))

    g = Geo()
    build_road(g, m_deck, m_body, m_wall, m_fence)
    build_towers(g, m_white)
    build_cables(g, m_cable)
    build_piers(g, m_white)
    build_sea(m_sea)
    # 落日放在主跨塔后（沿桥前进方向再往西），略偏一侧
    build_sun(m_sun, (-3200, 950, 90))

    setup_scene()
    add_sunlight()
    setup_camera()

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "bridge_preview.blend"))
    # 效果图（Blender 侧不显示 Unity 的程序化车道线，UV 验证靠 Unity 出图，故默认跳过）
    if not os.environ.get("BRIDGE_SKIP_RENDER"):
        sc = bpy.context.scene
        sc.render.filepath = os.path.join(HERE, "bridge_effect.png")
        bpy.ops.render.render(write_still=True)
    # FBX（只导出桥体，不导海和太阳）
    for nm in ["Sea", "Sun"]:
        ob = bpy.data.objects.get(nm)
        if ob:
            ob.hide_render = True
            ob.select_set(False)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in bpy.data.objects:
        if ob.name.startswith("Bridge_"):
            ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(HERE, "bridge_preview.fbx"), use_selection=True,
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             apply_unit_scale=True, global_scale=1.0)
    # UV 自检：顶面首行应 (u=22, v=UV_V0) / (u=0, v=UV_V0)，UV1 x∈{0,1}
    dk = bpy.data.objects.get("Bridge_Deck")
    if dk:
        u0, u1 = dk.data.uv_layers["UVMap"], dk.data.uv_layers["UV1"]
        us = [u0.data[i].uv[0] for i in range(len(u0.data))]
        vs = [u0.data[i].uv[1] for i in range(len(u0.data))]
        x1 = [u1.data[i].uv[0] for i in range(len(u1.data))]
        print("DIAG Bridge_Deck uv0 u=[%.2f,%.2f] v=[%.3f,%.3f] | uv1 x=[%.2f,%.2f] | loops=%d"
              % (min(us), max(us), min(vs), max(vs), min(x1), max(x1), len(us)))
        print("DIAG 接缝首截面 uv0 =", [tuple(round(c, 3) for c in u0.data[i].uv) for i in range(4)])
        print("DIAG 接缝首截面 uv1 =", [tuple(round(c, 3) for c in u1.data[i].uv) for i in range(4)])
    print("BLENDER_DONE -> bridge_preview.blend / bridge_preview.fbx")


if __name__ == "__main__":
    main()
