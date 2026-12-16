r"""桥效果图 · 扁平化风格版（严格按用户 6 条规格，2026-11-30）
================================================================================
1. 全局光照/阴影：关闭物理光照与实时阴影，全部 Unlit 纯色；
2. 天空：纯克莱因蓝 #0A2AA8 一整块；
3. 落日：纯橙 #FF4500 面片，不接收阴影/不反射；
4. 大桥：桥墩桥面纯白 #FFFFFF Unlit，无反光/无磨损，锐利边缘；
5. 海面：纯深蓝 + 镜面反射桥与太阳 + 横向拉丝笔触（法线扰动，禁圆形波纹）；
6. 抗锯齿：全开（taa_render_samples 128 + filter_size）。

只读 design_bridge.json，不改走线、不改场景。输出 bridge_flat.png。
"""
import json
import math
import os

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
D = json.load(open(os.path.join(HERE, "design_bridge.json"), encoding="utf-8"))

HEX_KLEIN = (0x0A / 255, 0x2A / 255, 0xA8 / 255)
HEX_ORANGE = (0xFF / 255, 0x45 / 255, 0x00 / 255)
HEX_WHITE = (1.0, 1.0, 1.0)
HEX_SEA = (0.015, 0.055, 0.32)


def U(p):
    return Vector((p[0], -p[2], p[1]))


def fresh():
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)


def unlit(name, color):
    """纯 Emission（Unlit 等效）：不受光照、无阴影、无反光"""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = (*color, 1)
    em.inputs["Strength"].default_value = 1.0
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    m.diffuse_color = (*color, 1)
    return m


def sea_material():
    """纯深蓝镜面 + 横向拉丝法线扰动（拉丝沿桥前进方向，画面中横向）"""
    m = bpy.data.materials.new("M_SeaFlat")
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bs = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bs.inputs["Base Color"].default_value = (*HEX_SEA, 1)
    bs.inputs["Roughness"].default_value = 0.06       # 近镜面，倒影清晰
    bs.inputs["Metallic"].default_value = 0.0
    bs.inputs["Specular IOR Level"].default_value = 1.0 if "Specular IOR Level" in bs.inputs else 0.5
    # 横向拉丝：用 Wave(Bands) 沿一个水平轴高频，另一轴低频，形成平行条纹
    tex = nt.nodes.new("ShaderNodeTexWave")
    tex.wave_type = "BANDS"
    tex.bands_direction = "X"     # 条纹沿 X 变化 -> 在画面上呈"横向拉丝"
    tex.inputs["Scale"].default_value = 42.0
    tex.inputs["Distortion"].default_value = 1.2
    tex.inputs["Detail Scale"].default_value = 1.0
    # 纹理坐标缩放：让拉丝方向被拉长（桥沿 x 轴，画面横向）
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (0.055, 1.0, 1.0)  # x 方向拉长 18 倍
    coord = nt.nodes.new("ShaderNodeTexCoord")
    nt.links.new(coord.outputs["Generated"], mapping.inputs["Vector"])
    nt.links.new(mapping.outputs["Vector"], tex.inputs["Vector"])
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.22
    bump.inputs["Distance"].default_value = 0.9
    nt.links.new(tex.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], bs.inputs["Normal"])
    nt.links.new(bs.outputs["BSDF"], out.inputs["Surface"])
    return m


class Geo:
    def __init__(self):
        self.v = []
        self.f = []

    def quad(self, a, b, c, d):
        i = len(self.v)
        self.v.extend([tuple(a), tuple(b), tuple(c), tuple(d)])
        self.f.append((i, i + 1, i + 2, i + 3))

    def cylinder(self, a, b, r, seg=6):
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        tmp = Vector((0, 0, 1)) if abs(d.z) < .9 else Vector((1, 0, 0))
        u = d.cross(tmp).normalized(); w = d.cross(u).normalized()
        r0, r1 = [], []
        for k in range(seg):
            th = 2 * math.pi * k / seg
            off = (u * math.cos(th) + w * math.sin(th)) * r
            r0.append(tuple(a + off)); r1.append(tuple(b + off))
        base = len(self.v)
        self.v.extend(r0); self.v.extend(r1)
        for k in range(seg):
            j = (k + 1) % seg
            self.f.append((base + k, base + j, base + seg + j, base + seg + k))
        self.f.append(tuple(base + k for k in range(seg - 1, -1, -1)))
        self.f.append(tuple(base + seg + k for k in range(seg)))

    def box(self, center, half):
        cx, cy, cz = center; hx, hy, hz = half
        p = [(cx - hx, cy - hy, cz - hz), (cx + hx, cy - hy, cz - hz),
             (cx + hx, cy + hy, cz - hz), (cx - hx, cy + hy, cz - hz),
             (cx - hx, cy - hy, cz + hz), (cx + hx, cy - hy, cz + hz),
             (cx + hx, cy + hy, cz + hz), (cx - hx, cy + hy, cz + hz)]
        i = len(self.v); self.v.extend(p)
        self.f += [(i, i + 1, i + 2, i + 3), (i + 4, i + 5, i + 6, i + 7),
                   (i, i + 1, i + 5, i + 4), (i + 1, i + 2, i + 6, i + 5),
                   (i + 2, i + 3, i + 7, i + 6), (i + 3, i, i + 4, i + 7)]

    def mesh(self, name, material=None):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f); me.update()
        ob = bpy.data.objects.new(name, me)
        bpy.context.collection.objects.link(ob)
        if material:
            ob.data.materials.append(material)
        return ob


def build_bridge(m_white):
    P = D["path"]
    hw = 10.0
    road = Geo()
    for i in range(len(P) - 1):
        a, b = U(P[i]), U(P[i + 1])
        t = (b - a).normalized()
        side = Vector((-t.y, t.x, 0)).normalized()
        road.quad(a - side * hw, b - side * hw, b + side * hw, a + side * hw)
        # 箱梁侧面（给纯白体块感）
        dz = Vector((0, 0, -5.0))
        road.quad(a + side * hw, a + side * hw + dz, b + side * hw + dz, b + side * hw)
        road.quad(a - side * hw + dz, a - side * hw, b - side * hw, b - side * hw + dz)
    road.mesh("Bridge_Deck", m_white)

    # 塔与横梁
    tg = Geo()
    p0, p1 = D["path"][0], D["path"][1]
    hU = Vector((p1[0] - p0[0], 0, p1[2] - p0[2])).normalized()
    fwdB = Vector((hU.x, -hU.z, 0)).normalized()
    sideB = Vector((hU.z, hU.x, 0)).normalized()
    for t in D["towers"]:
        base = U(t["pos"])
        for lr in (-1, 1):
            c = base + sideB * (lr * t["lat"])
            w0, w1 = t["base_w"] / 2, t["top_w"] / 2
            d0, d1 = t["base_d"] / 2, t["top_d"] / 2
            bot = [c - fwdB * w0 - sideB * d0, c + fwdB * w0 - sideB * d0,
                   c + fwdB * w0 + sideB * d0, c - fwdB * w0 + sideB * d0]
            top = [x + Vector((0, 0, t["height"])) for x in
                   [c - fwdB * w1 - sideB * d1, c + fwdB * w1 - sideB * d1,
                    c + fwdB * w1 + sideB * d1, c - fwdB * w1 + sideB * d1]]
            i = len(tg.v); tg.v.extend([tuple(x) for x in bot + top])
            tg.f += [(i, i + 1, i + 2, i + 3), (i + 7, i + 6, i + 5, i + 4)]
            for k in range(4):
                j = (k + 1) % 4
                tg.f.append((i + k, i + j, i + 4 + j, i + 4 + k))
        for fr in t["crossbeam_fracs"]:
            z = base.z + t["height"] * fr
            tg.box(tuple(base + Vector((0, 0, z - base.z))), (1.4, t["lat"], 1.1))
    tg.mesh("Bridge_Towers", m_white)

    # 拉索（纯白，细）
    cg = Geo()
    for c in D["cables"]:
        cg.cylinder(U(c["top"]), U(c["deck"]), 0.14, seg=4)
    cg.mesh("Bridge_Cables", m_white)

    # 桥墩（纯白）
    pg = Geo()
    for p in D["piers"]:
        c = U(p["pos"])
        pg.cylinder((c.x, c.y, -14), (c.x, c.y, c.z - 5), 2.4, seg=4)
        pg.box((c.x, c.y, c.z - 5.2), (p["top_w"] / 2, p["top_d"] / 2, p["cap_h"] / 2))
    pg.mesh("Bridge_Piers", m_white)


def build_sun_quad(m_orange, center):
    """纯橙圆盘：朝向相机的圆形面片（非方片），不接收阴影、不反射"""
    bpy.ops.mesh.primitive_circle_add(vertices=96, radius=1.0, fill_type="NGON", location=center)
    ob = bpy.context.object
    ob.name = "Sun"
    ob.scale = (230, 230, 1)
    ob.data.materials.append(m_orange)
    return ob


def setup_world():
    sc = bpy.context.scene
    sc.world.use_nodes = True
    nt = sc.world.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs["Color"].default_value = (*HEX_KLEIN, 1)
    bg.inputs["Strength"].default_value = 1.0
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])


def setup_render():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x = 1080
    sc.render.resolution_y = 1350
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    # 6. 全局抗锯齿
    sc.render.filter_size = 1.5
    sc.eevee.taa_render_samples = 128
    sc.eevee.use_shadows = False           # 1. 取消实时阴影
    sc.eevee.use_raytracing = True         # 5. 海面镜面反射
    sc.eevee.ray_tracing_method = "SCREEN"
    # 关闭物理光照：无灯，环境全靠 Emission
    sc.view_settings.view_transform = "Standard"   # 纯色保真，不做电影调色
    sc.view_settings.look = "Medium High Contrast" if "Medium High Contrast" in \
        [i.identifier for i in sc.view_settings.bl_rna.properties["look"].enum_items] else "None"
    sc.view_settings.exposure = 0.0
    sc.view_settings.gamma = 1.0


def setup_camera():
    bpy.ops.object.camera_add(location=(-2000, -780, 85))
    cam = bpy.context.object
    cam.name = "Cam"
    target = Vector((-2800, 260, 130))
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 32
    cam.data.sensor_width = 36
    cam.data.clip_end = 40000
    bpy.context.scene.camera = cam
    return cam


def main():
    fresh()
    m_white = unlit("M_WhiteUnlit", HEX_WHITE)
    m_orange = unlit("M_SunUnlit", HEX_ORANGE)
    m_sea = sea_material()

    build_bridge(m_white)
    # 海面
    bpy.ops.mesh.primitive_plane_add(size=2, location=(0, 0, 2 - 0.02))
    sea = bpy.context.object
    sea.name = "Sea"
    sea.scale = (3600, 3600, 1)
    sea.data.materials.append(m_sea)
    # 太阳（放在桥后方、两塔之间，面向相机）
    sun = build_sun_quad(m_orange, (-3250, 1050, 105))
    cam = setup_camera()
    sun.rotation_euler = cam.rotation_euler.copy()   # 正对相机

    setup_world()
    setup_render()

    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "bridge_flat.blend"))
    sc = bpy.context.scene
    sc.render.filepath = os.path.join(HERE, "bridge_flat.png")
    bpy.ops.render.render(write_still=True)
    print("STYLIZED_DONE -> bridge_flat.png")


if __name__ == "__main__":
    main()
