# -*- coding: utf-8 -*-
"""
Gothic City v2 - blockout with valley / plateau terrain
Run: blender.exe --background --factory-startup --python build_v2.py
"""
import bpy, bmesh, math, random, os
from mathutils import Vector, Matrix, noise
from math import radians, sin, cos, sqrt, pi, hypot
from bpy_extras.object_utils import world_to_camera_view

OUT = r"D:\Unity\vr_racing\Docs\Design\GothicCity"
BLEND = os.path.join(OUT, "gothic_cath.blend")
random.seed(20261130)

# ------------------------------------------------------------------ helpers
def wipe():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def proc_mat(name, c1, c2, scale=1.0, rough=.85, bump=.25, bump_scale=12., detail=6.):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    tc = nt.nodes.new("ShaderNodeTexCoord")
    n = nt.nodes.new("ShaderNodeTexNoise")
    n.inputs["Scale"].default_value = scale
    n.inputs["Detail"].default_value = detail
    nt.links.new(tc.outputs["Object"], n.inputs["Vector"])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (c1[0], c1[1], c1[2], 1)
    ramp.color_ramp.elements[1].color = (c2[0], c2[1], c2[2], 1)
    ramp.color_ramp.elements[0].position = 0.35
    ramp.color_ramp.elements[1].position = 0.72
    nt.links.new(n.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], b.inputs["Base Color"])
    bn = nt.nodes.new("ShaderNodeTexNoise")
    bn.inputs["Scale"].default_value = bump_scale
    bn.inputs["Detail"].default_value = 8
    nt.links.new(tc.outputs["Object"], bn.inputs["Vector"])
    bp = nt.nodes.new("ShaderNodeBump")
    bp.inputs["Strength"].default_value = bump
    nt.links.new(bn.outputs["Fac"], bp.inputs["Height"])
    nt.links.new(bp.outputs["Normal"], b.inputs["Normal"])
    b.inputs["Roughness"].default_value = rough
    return m

def M(name, rgb, rough=0.85, metal=0.0):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    return m

def mesh_obj(name, verts, faces, material=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.validate(clean_customdata=False)
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    if material:
        ob.data.materials.append(material)
    return ob

def tri_ngons(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    fs = [f for f in bm.faces if len(f.verts) > 4]
    if fs:
        bmesh.ops.triangulate(bm, faces=fs, ngon_method='BEAUTY')
    bm.to_mesh(ob.data)
    bm.free()

def box(name, cx, cy, cz, sx, sy, sz, rz=0.0, material=None):
    hx, hy, hz = sx * .5, sy * .5, sz * .5
    v = [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
         (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz)]
    f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4),
         (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    if rz:
        c, s = cos(rz), sin(rz)
        v = [(x * c - y * s, x * s + y * c, z) for (x, y, z) in v]
    return mesh_obj(name, [(x + cx, y + cy, z + cz) for (x, y, z) in v], f, material)

def pyramid(name, cx, cy, cz, sx, sy, h, material=None, sides=4, rz=0.0):
    if sides == 4:
        hx, hy = sx * .5, sy * .5
        base = [(-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)]
    else:
        base = [(cos(2 * pi * i / sides) * sx * .5, sin(2 * pi * i / sides) * sy * .5)
                for i in range(sides)]
    v = [(x, y, 0.) for (x, y) in base] + [(0., 0., h)]
    f = [tuple(range(sides - 1, -1, -1))]
    for i in range(sides):
        f.append((i, (i + 1) % sides, sides))
    if rz:
        c, s = cos(rz), sin(rz)
        v = [(x * c - y * s, x * s + y * c, z) for (x, y, z) in v]
    return mesh_obj(name, [(x + cx, y + cy, z + cz) for (x, y, z) in v], f, material)

def prism(name, pts, y0, y1, material=None):
    n = len(pts)
    v = [(x, y0, z) for (x, z) in pts] + [(x, y1, z) for (x, z) in pts]
    f = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))]
    for i in range(n):
        j = (i + 1) % n
        f.append((i, j, n + j, n + i))
    ob = mesh_obj(name, v, f, material)
    tri_ngons(ob)
    return ob

def arch_pts(x0, x1, zs, d_ratio=0.34, steps=9):
    s = x1 - x0
    xc = .5 * (x0 + x1)
    d = d_ratio * s
    R = .5 * s + d
    cr, cl = xc - d, xc + d
    out = []
    a1 = math.acos(max(-1., min(1., (x1 - cr) / R)))
    a2 = math.acos(max(-1., min(1., (xc - cr) / R)))
    for k in range(steps + 1):
        a = a1 + (a2 - a1) * k / steps
        out.append((cr + R * cos(a), zs + R * sin(a)))
    b1 = math.acos(max(-1., min(1., (xc - cl) / R)))
    b2 = math.acos(max(-1., min(1., (x0 - cl) / R)))
    for k in range(1, steps + 1):
        a = b1 + (b2 - b1) * k / steps
        out.append((cl + R * cos(a), zs + R * sin(a)))
    return out

def arch_poly(x0, x1, zs):
    return [(x0, 0.)] + list(reversed(arch_pts(x0, x1, zs))) + [(x1, 0.)]

# ------------------------------------------------------------------ path
class Path:
    def __init__(self, A, C, B, samples=1500):
        self.A, self.C, self.B = Vector(A), Vector(C), Vector(B)
        pts, acc = [self._p(0.)], [0.]
        for i in range(1, samples + 1):
            p = self._p(i / samples)
            acc.append(acc[-1] + (p - pts[-1]).length)
            pts.append(p)
        self.pts, self.acc, self.total = pts, acc, acc[-1]
        self.n = samples

    def _p(self, t):
        u = 1. - t
        return u * u * self.A + 2 * u * t * self.C + t * t * self.B

    def at(self, s):
        s = max(0., min(self.total, s))
        lo, hi = 0, self.n
        while lo < hi:
            mid = (lo + hi) // 2
            if self.acc[mid] < s:
                lo = mid + 1
            else:
                hi = mid
        i = max(1, lo)
        seg = self.acc[i] - self.acc[i - 1]
        f = (s - self.acc[i - 1]) / seg if seg > 0 else 0.
        p = self.pts[i - 1].lerp(self.pts[i], f)
        T = (self.pts[i] - self.pts[i - 1]).normalized()
        N = Vector((T.y, -T.x, 0.)).normalized()
        return p, T, N

PATH = Path((-150., -700., 0.), (-96., 560., 0.), (300., 1270., 0.))
CAM_Y = 130.
CAM_X = -100.0   # refined below after path table exists

# terrain reference profile along the path
_TAB = []
for _i in range(0, 401):
    _s = PATH.total * _i / 400.
    _p, _T, _N = PATH.at(_s)
    _TAB.append((_p.y, _p.x, _s))
_TAB.sort()
_Y0, _Y1 = _TAB[0][0], _TAB[-1][0]

def path_x_at(y):
    if y <= _TAB[0][0]:
        return _TAB[0][1], _TAB[0][2]
    if y >= _TAB[-1][0]:
        return _TAB[-1][1], _TAB[-1][2]
    lo, hi = 0, len(_TAB) - 1
    while lo < hi - 1:
        mid = (lo + hi) // 2
        if _TAB[mid][0] < y:
            lo = mid
        else:
            hi = mid
    y0, x0, s0 = _TAB[lo]
    y1, x1, s1 = _TAB[hi]
    f = (y - y0) / (y1 - y0) if y1 > y0 else 0.
    return x0 + (x1 - x0) * f, s0 + (s1 - s0) * f

# ------------------------------------------------------------------ terrain
def sstep(a, b, x):
    t = (x - a) / (b - a) if b != a else 0.
    t = max(0., min(1., t))
    return t * t * (3. - 2. * t)

CATH = Vector((390., 1150., 0.))
MESA_Z = 56.

def base_h(y):
    if y <= -160.:
        return 46.
    if y <= 120.:
        return 46. - 26. * sstep(-160., 120., y)
    if y <= 320.:
        return 20. - 20. * sstep(120., 320., y)
    if y <= 860.:
        return 0.
    if y <= 1120.:
        return 55. * sstep(860., 1120., y)
    return MESA_Z

def terrain_h(x, y):
    h = base_h(y)
    px, s = path_x_at(y)
    d = x - px
    if d < 0.:
        h += min(-d * 1.25, 320.)          # left cliff
    else:
        h += -min(max(0., d - 75.) * 1.1, 55.) + 120. * sstep(750., 1700., x)
    h = max(h, base_h(y) - 45.)
    h += 3.0 * noise.noise(Vector((x * .004, y * .004, .37)))
    h += 1.0 * noise.noise(Vector((x * .013, y * .013, 3.11)))
    dm = hypot(x - CATH.x, y - CATH.y)
    h = max(h, MESA_Z * sstep(470., 300., dm))
    # foreground spur: the viewpoint stands on it, the ground falls away in front
    h += 58. * sstep(230., 70., hypot((x - 30.) * 1.35, (y - 75.) * .62))
    mt = sstep(2300., 4400., y) + 0.65 * sstep(1500., 3200., x)
    ridge = abs(noise.noise(Vector((x * .0009, y * .0009, 7.7))))
    h += 700. * min(1., mt) * (0.45 + 0.55 * ridge)
    return h

def build_terrain(material, size=5600., res=280):
    half, step = size * .5, size / res
    verts = []
    for j in range(res + 1):
        y = -half + j * step
        for i in range(res + 1):
            x = -half + i * step
            verts.append((x, y, terrain_h(x, y)))
    faces = []
    for j in range(res):
        for i in range(res):
            a = j * (res + 1) + i
            faces.append((a, a + 1, a + res + 2, a + res + 1))
    return mesh_obj("Terrain", verts, faces, material)

# ------------------------------------------------------------------ viaduct
DECK_Z = 118.

def sweep(name, path, profile, s0, s1, nseg, material):
    rings = []
    for i in range(nseg + 1):
        s = s0 + (s1 - s0) * i / nseg
        p, T, N = path.at(s)
        rings.append([Vector((p.x + N.x * lat, p.y + N.y * lat, z)) for (lat, z) in profile])
    m = len(profile)
    verts = [v for r in rings for v in r]
    faces = []
    for i in range(nseg):
        a, b = i * m, (i + 1) * m
        for k in range(m):
            k2 = (k + 1) % m
            faces.append((a + k, a + k2, b + k2, b + k))
    faces.append(tuple(range(m - 1, -1, -1)))
    last = nseg * m
    faces.append(tuple(range(last, last + m)))
    return mesh_obj(name, verts, faces, material)

def place_prism(name, obs_pts, s_mid, path, depth, stone):
    p, T, N = path.at(s_mid)
    ob = prism(name, obs_pts, -depth * .5, depth * .5, stone)
    # local +X -> T, local +Y -> N
    m = Matrix(((T.x, N.x, 0.), (T.y, N.y, 0.), (0., 0., 1.)))
    ob.data.transform(Matrix.Translation(p) @ m.to_4x4())
    ob.data.update()
    return ob


def arch_pts_tall(x0, x1, zs, k=1.45):
    """arch points stretched vertically so the opening reads as a lancet"""
    return [(x, zs + (z - zs) * k) for (x, z) in arch_pts(x0, x1, zs)]


def build_viaduct(stone, path, span=16., pier=6.):
    bw = span + pier
    n = int(round(path.total / bw))
    L = n * bw
    BOT = -170.
    TOP = DECK_Z - 5.
    half = pier * .5
    obs = []
    for i in range(n):
        s_mid = (i + .5) * bw
        x0 = -bw * .5
        xa = x0 + half
        xb = xa + span
        pts = [(x0, BOT), (xa, BOT), (xa, 88.)]
        pts += list(reversed(arch_pts_tall(xa, xb, 88., 1.45)))[1:]
        pts += [(xb, BOT), (x0 + bw, BOT), (x0 + bw, TOP), (x0, TOP)]
        ob = place_prism("Viaduct_Bay", pts, s_mid, path, 13., stone)
        obs.append(ob)
    # outer pilasters (valley face) every pier
    for i in range(n + 1):
        s0 = i * bw
        p, T, N = path.at(s0)
        yaw = math.atan2(N.y, N.x)
        bx, by = p.x + N.x * 7.8, p.y + N.y * 7.8
        box("ViaPil", bx, by, (BOT + TOP) * .5, 3.4, 2.8, TOP - BOT, rz=yaw, material=stone)
        box("ViaCap", bx, by, TOP - 2.0, 5.0, 4.4, 3.0, rz=yaw, material=stone)

    ns = max(10, n // 2)
    sweep("Viaduct_Deck", path,
          [(-6.9, TOP), (-6.9, DECK_Z), (6.9, DECK_Z), (6.9, TOP)],
          0., path.total, ns, stone)
    sweep("Viaduct_BalusL", path,
          [(-7.1, DECK_Z), (-7.1, DECK_Z + 1.4), (-6.4, DECK_Z + 1.4), (-6.4, DECK_Z)],
          0., path.total, ns, stone)
    sweep("Viaduct_BalusR", path,
          [(6.4, DECK_Z), (6.4, DECK_Z + 1.4), (7.1, DECK_Z + 1.4), (7.1, DECK_Z)],
          0., path.total, ns, stone)
    return n, L


def build_caryatids(stone, path, n_statues=42):
    """giant draped figures standing on corbels on the outer face of the piers"""
    G = Geo()
    for i in range(n_statues):
        s_ = 40. + i * (path.total - 160.) / n_statues
        p, T, N = path.at(s_)
        bx, by = p.x + N.x * 9.4, p.y + N.y * 9.4
        z, h = 26., 58.
        G.box(bx, by, z - 7.6, 11.4, 7.8, 15.2)
        G.box(bx - N.x * 2.1, by - N.y * 2.1, z + h * .5, 9.4, 3.4, h + 8.)
        G.lathe(bx, by, z, [(6.20, 0.), (5.40, h * .14), (4.60, h * .40),
                            (3.75, h * .62), (3.55, h * .78)], sides=9)
        G.lathe(bx, by, z + h * .78, [(3.55, 0.), (4.10, h * .04), (2.60, h * .10)],
                sides=9)
        G.sphere(bx, by, z + h * .93, 2.60, sub=2)
        G.pyr(bx, by, z + h * .97, 4.6, 3.8, 3.4, sides=6)
    G.build("Caryatids", stone)


class Geo:
    """collects verts/faces so a whole pinnacle/tracery becomes ONE mesh"""

    def __init__(self):
        self.v, self.f = [], []

    def add(self, verts, faces):
        o = len(self.v)
        self.v.extend(verts)
        self.f.extend([tuple(i + o for i in fc) for fc in faces])

    def box(self, cx, cy, cz, sx, sy, sz, rz=0.):
        hx, hy, hz = sx * .5, sy * .5, sz * .5
        v = [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, hy, -hz), (-hx, hy, -hz),
             (-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz)]
        if rz:
            c, s = cos(rz), sin(rz)
            v = [(x * c - y * s, x * s + y * c, z) for x, y, z in v]
        f = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4),
             (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        self.add([(x + cx, y + cy, z + cz) for x, y, z in v], f)

    def pyr(self, cx, cy, cz, sx, sy, h, sides=4, rz=0.):
        if sides == 4:
            hx, hy = sx * .5, sy * .5
            base = [(-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)]
        else:
            base = [(cos(2 * pi * i / sides) * sx * .5, sin(2 * pi * i / sides) * sy * .5)
                    for i in range(sides)]
        if rz:
            c, s = cos(rz), sin(rz)
            base = [(x * c - y * s, x * s + y * c) for x, y in base]
        v = [(x + cx, y + cy, cz) for x, y in base] + [(cx, cy, cz + h)]
        f = [tuple(range(sides - 1, -1, -1))]
        for i in range(sides):
            f.append((i, (i + 1) % sides, sides))
        self.add(v, f)

    def prism_xz(self, pts, y0, y1):
        n = len(pts)
        v = [(x, y0, z) for x, z in pts] + [(x, y1, z) for x, z in pts]
        f = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))]
        for i in range(n):
            j = (i + 1) % n
            f.append((i, j, n + j, n + i))
        self.add(v, f)

    def prism_yz(self, pts, x0, x1):
        n = len(pts)
        v = [(x0, y, z) for y, z in pts] + [(x1, y, z) for y, z in pts]
        f = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))]
        for i in range(n):
            j = (i + 1) % n
            f.append((i, j, n + j, n + i))
        self.add(v, f)

    def lathe(self, cx, cy, cz, rings, sides=8):
        n = sides
        v, f = [], []
        for r, z in rings:
            for i in range(n):
                a = 2 * pi * i / n
                v.append((cx + cos(a) * r, cy + sin(a) * r, cz + z))
        for k in range(len(rings) - 1):
            a, b = k * n, (k + 1) * n
            for i in range(n):
                j = (i + 1) % n
                f.append((a + i, a + j, b + j, b + i))
        f.append(tuple(range(n - 1, -1, -1)))
        top = (len(rings) - 1) * n
        f.append(tuple(range(top, top + n)))
        self.add(v, f)

    def sphere(self, cx, cy, cz, r, sub=2):
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
        bm.verts.index_update()
        vv = [(v.co.x + cx, v.co.y + cy, v.co.z + cz) for v in bm.verts]
        ff = [tuple(v.index for v in fc.verts) for fc in bm.faces]
        bm.free()
        self.add(vv, ff)

    def ring_xz(self, cx, cz, y0, y1, r_out, r_in, segs=40):
        v, f = [], []
        for y in (y0, y1):
            for i in range(segs):
                a = 2 * pi * i / segs
                v.append((cx + cos(a) * r_out, y, cz + sin(a) * r_out))
                v.append((cx + cos(a) * r_in, y, cz + sin(a) * r_in))
        n = segs * 2
        for i in range(segs):
            j = (i + 1) % segs
            a0, a1 = i * 2, j * 2
            f.append((a0, a1, a1 + 1, a0 + 1))
            f.append((n + a0, n + a0 + 1, n + a1 + 1, n + a1))
            f.append((a0, n + a0, n + a1, a1))
            f.append((a0 + 1, a1 + 1, n + a1 + 1, n + a0 + 1))
        self.add(v, f)

    def disc_xz(self, cx, cz, y, r, segs=40):
        v = [(cx, y, cz)]
        for i in range(segs):
            a = 2 * pi * i / segs
            v.append((cx + cos(a) * r, y, cz + sin(a) * r))
        f = [(0, i + 1, (i + 1) % segs + 1) for i in range(segs)]
        self.add(v, f)

    def bar(self, cx, cy, cz, ln, thick, depth, ang):
        """bar in the XZ plane, long axis at `ang`, extruded along Y"""
        c, s = cos(ang), sin(ang)
        hx, hz = ln * .5, thick * .5
        pts = [(-hx, -hz), (hx, -hz), (hx, hz), (-hx, hz)]
        pts = [(x * c - z * s + cx, x * s + z * c + cz) for x, z in pts]
        self.prism_xz(pts, cy - depth * .5, cy + depth * .5)

    def build(self, name, mat):
        ob = mesh_obj(name, self.v, self.f, mat)
        if not ob.data.polygons:
            return None
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        ng = [f for f in bm.faces if len(f.verts) > 4]
        if ng:
            bmesh.ops.triangulate(bm, faces=ng, ngon_method='BEAUTY')
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.to_mesh(ob.data)
        bm.free()
        ob.data.update()
        return ob


def add_arch_band(G, x0, x1, zs, thick, y0, y1, steps=10, z_bot=None, axis="x"):
    """a concentric arch moulding; z_bot extends it into jamb piers.
    axis="x": the arch spans along X and is extruded along Y (front facades).
    axis="y": the arch spans along Y and is extruded along X (aisle walls)."""
    inner = arch_pts(x0, x1, zs, steps=steps)
    outer = arch_pts(x0 - thick, x1 + thick, zs, steps=steps)
    if z_bot is not None:
        inner = [(x1, z_bot)] + inner + [(x0, z_bot)]
        outer = [(x1 + thick, z_bot)] + outer + [(x0 - thick, z_bot)]
    n = len(inner)
    v = []
    for y in (y0, y1):
        for i in range(n):
            if axis == "x":
                v.append((inner[i][0], y, inner[i][1]))
                v.append((outer[i][0], y, outer[i][1]))
            else:
                v.append((y, inner[i][0], inner[i][1]))
                v.append((y, outer[i][0], outer[i][1]))
    N = 2 * n
    f = []
    for i in range(n - 1):
        a0, a1 = i * 2, (i + 1) * 2
        f.append((N + a0, N + a1, N + a1 + 1, N + a0 + 1))
        f.append((a0, a0 + 1, a1 + 1, a1))
        f.append((N + a0, N + a0 + 1, a0 + 1, a0))
        f.append((N + a1 + 1, N + a1, a1, a1 + 1))
    f.append((0, 1, N + 1, N))
    f.append(((N - 2), N + N - 2, N + N - 1, N - 1))
    G.add(v, f)


def pinnacle(G, cx, cy, cz, w, h, rot=0.):
    """square shaft + fine crockets + needle spire"""
    bw = h * .30
    G.box(cx, cy, cz + bw * .5, w, w, bw, rz=rot)
    G.box(cx, cy, cz + bw * 1.02, w * 1.24, w * 1.24, h * .04, rz=rot)
    G.pyr(cx, cy, cz + bw * 1.06, w * .95, w * .95, h - bw * 1.06, sides=4, rz=rot)
    c, s = cos(rot), sin(rot)
    for k in range(4):
        t = .34 + k * .145
        r = w * .40 * (1. - t * .50)
        z = cz + bw + (h - bw) * t
        for sx2, sy2 in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
            ox, oy = sx2 * r, sy2 * r
            px = cx + ox * c - oy * s
            py = cy + ox * s + oy * c
            G.pyr(px, py, z - h * .03, w * .17, w * .17, h * .06, sides=4,
                  rz=rot + pi * .25)


def figure(G, cx, cy, cz, h, w=1.0, yaw=0.):
    """draped standing statue"""
    G.lathe(cx, cy, cz, [(w * 1.15, 0.), (w * 1.02, h * .10), (w * .82, h * .38),
                         (w * .74, h * .62), (w * .58, h * .70)], sides=6)
    G.lathe(cx, cy, cz + h * .70, [(w * .58, 0.), (w * .74, h * .04),
                                   (w * .62, h * .09)], sides=6)
    G.sphere(cx, cy, cz + h * .87, w * .40, sub=1)


def lancet(G, cx, z0, z1, w, y0, y1, steps=8):
    """pointed window between sill z0 and apex z1"""
    zs = z1 - 0.768 * w
    if zs <= z0:
        zs = z0 + (z1 - z0) * .5
    a = arch_pts(cx - w * .5, cx + w * .5, zs, steps=steps)
    pts = [(cx - w * .5, z0)] + a[::-1] + [(cx + w * .5, z0)]
    G.prism_xz(pts, y0, y1)


class Face:
    """a vertical plane on a box side. local u = along the plane, d = outward."""

    def __init__(self, cx, cy, nx, ny, off):
        self.cx, self.cy = cx, cy
        self.nx, self.ny = nx, ny
        self.off = off

    def p(self, u, d, z):
        tx, ty = -self.ny, self.nx
        return (self.cx + self.nx * (self.off + d) + tx * u,
                self.cy + self.ny * (self.off + d) + ty * u, z)

    def box(self, G, u, z, su, sz, d0=0., d1=1.):
        a, b = u - su * .5, u + su * .5
        v = [self.p(a, d0, z - sz * .5), self.p(b, d0, z - sz * .5),
             self.p(b, d0, z + sz * .5), self.p(a, d0, z + sz * .5),
             self.p(a, d1, z - sz * .5), self.p(b, d1, z - sz * .5),
             self.p(b, d1, z + sz * .5), self.p(a, d1, z + sz * .5)]
        G.add(v, [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4),
                  (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)])

    def prism(self, G, pts, d0, d1):
        n = len(pts)
        v = [self.p(u, d0, z) for u, z in pts] + [self.p(u, d1, z) for u, z in pts]
        f = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))]
        for i in range(n):
            j = (i + 1) % n
            f.append((i, j, n + j, n + i))
        G.add(v, f)

    def ring(self, G, u, z, r_out, r_in, d0, d1, segs=32):
        v, f = [], []
        for d in (d0, d1):
            for i in range(segs):
                a = 2 * pi * i / segs
                v.append(self.p(u + cos(a) * r_out, d, z + sin(a) * r_out))
                v.append(self.p(u + cos(a) * r_in, d, z + sin(a) * r_in))
        n = segs * 2
        for i in range(segs):
            j = (i + 1) % segs
            a0, a1 = i * 2, j * 2
            f.append((a0, a1, a1 + 1, a0 + 1))
            f.append((n + a0, n + a0 + 1, n + a1 + 1, n + a1))
            f.append((a0, n + a0, n + a1, a1))
            f.append((a0 + 1, a1 + 1, n + a1 + 1, n + a0 + 1))
        G.add(v, f)


def face_band(F, G, u0, u1, zs, thick, d0, d1, steps=9, z_bot=None):
    """arch moulding lying in a Face plane"""
    inner = arch_pts(u0, u1, zs, steps=steps)
    outer = arch_pts(u0 - thick, u1 + thick, zs, steps=steps)
    if z_bot is not None:
        inner = [(u1, z_bot)] + inner + [(u0, z_bot)]
        outer = [(u1 + thick, z_bot)] + outer + [(u0 - thick, z_bot)]
    n = len(inner)
    v = []
    for d in (d0, d1):
        for i in range(n):
            v.append(F.p(inner[i][0], d, inner[i][1]))
            v.append(F.p(outer[i][0], d, outer[i][1]))
    N = 2 * n
    f = []
    for i in range(n - 1):
        a0, a1 = i * 2, (i + 1) * 2
        f.append((N + a0, N + a1, N + a1 + 1, N + a0 + 1))
        f.append((a0, a0 + 1, a1 + 1, a1))
        f.append((N + a0, N + a0 + 1, a0 + 1, a0))
        f.append((N + a1 + 1, N + a1, a1, a1 + 1))
    f.append((0, 1, N + 1, N))
    f.append((N - 2, N + N - 2, N + N - 1, N - 1))
    G.add(v, f)


def face_lancet(F, GL, S, u, z0, z1, w, d_gl=.12, frame=.55):
    """recessed lancet: dark glass plate + stone surround + sill"""
    zs = z1 - .768 * w
    if zs <= z0:
        zs = z0 + (z1 - z0) * .5
    a = arch_pts(u - w * .5, u + w * .5, zs, steps=8)
    pts = [(u - w * .5, z0)] + a[::-1] + [(u + w * .5, z0)]
    F.prism(GL, pts, d_gl, d_gl + .18)
    face_band(F, S, u - w * .5, u + w * .5, zs, frame, d_gl - .10, d_gl + .58,
              steps=8, z_bot=z0)
    F.box(S, u, z0 - .45, w + frame * 2.6, 1.0, d_gl - .20, d_gl + .62)


def face_gablet(F, S, u, z0, w, h, d0=.0, d1=.6):
    """small triangular gable in relief, with a finial"""
    F.prism(S, [(u - w * .5, z0), (u + w * .5, z0), (u, z0 + h)], d0, d1)
    px, py, _ = F.p(u, d1 * .55, 0.)
    S.pyr(px, py, z0 + h - .4, 1.1, 1.1, 2.6, sides=4)


def flyer(G, sx, y, x_pier, x_wall, z_pier, z_wall, thick=2.2, bulge=9., half=1.7):
    n = 8
    out = []
    for k in range(n + 1):
        t = k / n
        x = x_pier + (x_wall - x_pier) * t
        z = z_pier + (z_wall - z_pier) * t + bulge * sin(pi * t)
        out.append((sx * x, z))
    inn = [(x, z - thick) for (x, z) in reversed(out)]
    G.prism_xz(out + inn, y - half, y + half)


# ------------------------------------------------------------------ cathedral
def cathedral(origin, rot_z, stone, roofm, glass, brass):
    S, R, GL, B = Geo(), Geo(), Geo(), Geo()
    W2, LEN = 40., 300.
    FH = 116.          # facade parapet
    TX, TW = 60., 48.  # tower centre-x, tower width
    TY = -16.          # tower centre-y (proud of the screen wall)
    FACE = -32.0       # front plane of the projecting central bay

    # ---------------- terrace + west steps
    S.box(0, LEN * .5, -2.0, 2 * (TX + TW * .5) + 30., LEN + 108., 4.5)
    for i in range(4):
        S.box(0, FACE - 4.5 - i * 3.2, -1.2 - i * 1.1, 96. + i * 5.,
              3.4, 2.2 - i * .5)

    # ---------------- nave + aisles + roofs
    S.box(0, LEN * .5, 33, W2 * 2, LEN, 66)
    S.box(0, LEN * .5, 71, W2 * 2 - 12, LEN - 8, 10)
    R.pyr(0, LEN * .5, 76, W2 * 2 + 4, LEN + 10, 54)
    for sx in (-1, 1):
        S.box(sx * (W2 + 12), LEN * .5, 21, 24, LEN - 20, 42)
        R.pyr(sx * (W2 + 12), LEN * .5, 42, 26, LEN - 18, 10)

    # aisle lancets
    y = 26.
    while y < LEN - 22.:
        for sx in (-1, 1):
            GL.box(sx * 59.8, y, 19, .8, 7., 24)
            S.box(sx * 60.2, y, 19, 1.6, 1.6, 24)
            S.box(sx * 60.0, y, 31.4, 1.4, 8.4, 1.6)
            add_arch_band(S, y - 3.9, y + 3.9, 30.6, 1.3, sx * 61.2, sx * 60.4,
                          steps=6, axis="y")
        y += 12.
    # clerestory lancets (twin lights + oculus)
    y = 24.
    while y < LEN - 16.:
        for sx in (-1, 1):
            for dy in (-2.4, 2.4):
                GL.box(sx * 29.6, y + dy, 71.5, .7, 4.2, 9)
                S.box(sx * 29.9, y + dy, 71.5, .9, .9, 9)
            S.box(sx * 29.9, y, 71.5, 1.1, 1.4, 9)
            S.ring_xz(0., 0., 0., 0., 0., 0., 3) if False else None
        y += 12.

    # ---------------- west facade: main wall + projecting central bay
    S.box(0, -12, FH * .5, 2 * (TX + TW * .5), 24, FH)
    S.box(0, -16., 58., 60., 32., 116.)

    # vertical buttresses dividing the three portals
    for sx in (-1, 1):
        for (bx, w0) in ((14., 3.6), (27.5, 3.4)):
            x = sx * bx
            S.box(x, FACE - 1.2, 25., w0, 2.8, 50.)
            S.box(x, FACE - .9, 62., w0 * .88, 2.4, 24.)
            S.box(x, FACE - .6, 92., w0 * .74, 2.0, 36.)
            pinnacle(S, x, FACE - 1.2, 110., 4.2, 28.)

    # ---------------- portals: dark mouth + concentric mouldings stepping forward
    def portal(xc, half, zs, nbands, y_front):
        # dark cavity so the mouldings read as a hole, not as applique
        GL.prism_xz(arch_poly(xc - half, xc + half, zs), y_front - .60, y_front - .05)
        # stone tympanum lunette
        S.prism_xz(arch_poly(xc - half * .66, xc + half * .66, zs + half * .42),
                   y_front - 1.05, y_front - .60)
        for i in range(5):
            figure(S, xc - half * .44 + i * half * .22, y_front - 1.55,
                   zs + half * .52, half * .26, half * .048)
        # door leaves + trumeau
        for sx in (-1, 1):
            GL.box(xc + sx * half * .19, y_front - 1.20, zs * .40,
                   half * .30, .45, zs * .80)
        S.box(xc, y_front - 1.25, zs * .40, half * .11, .75, zs * .80)
        S.box(xc, y_front - 1.30, zs * .82, half * 1.0, .9, 1.6)
        for k in range(nbands):
            w = half * (1. - .17 * k)
            yk = y_front - 3.6 + k * .9
            add_arch_band(S, xc - w, xc + w, zs - k * 1.0, 2.2 - k * .2,
                          yk, yk + .9, steps=10, z_bot=0.)

    portal(0., 11., 26., 4, FACE)
    for sx in (-1, 1):
        portal(sx * 21.5, 5.5, 19., 3, FACE)

    # horizontal string courses so the flat wall gets shadow lines
    for z0 in (16., 46., 68., 110.):
        S.box(0, FACE - .35, z0, 61., 1.1, 1.4)

    # statue niches flanking the rose
    for sx in (-1, 1):
        for i in range(3):
            nx = sx * (21.5 + i * 0.)
            nz = 74. + i * 12.
            S.box(sx * 24.5, FACE - .8, nz, 5.0, 2.2, 9.0)
            S.box(sx * 24.5, FACE - 1.6, nz, 4.0, 1.2, 7.6)
            figure(S, sx * 24.5, FACE - 2.1, nz - 3.6, 7.0, .95)
            S.pyr(sx * 24.5, FACE - 1.5, nz + 4.5, 4.6, 1.6, 3.0, sides=4)

    # ---------------- king's gallery
    S.box(0, FACE - .6, 48.5, 62, 3.2, 2.6)
    S.box(0, FACE - .7, 65.0, 63, 3.6, 2.6)
    for i in range(12):
        gx = -27.5 + i * 5.
        S.box(gx, FACE - .35, 56.5, 4.4, 1.4, 13.)
        figure(S, gx, FACE - 1.35, 50.5, 9.0, 1.05)
        add_arch_band(S, gx - 2.2, gx + 2.2, 59.6, .8, FACE - 1.5, FACE - .8, steps=6)
        if i < 11:
            pinnacle(S, gx + 2.5, FACE - 1.0, 61.5, 2.4, 9.)

    # ---------------- rose window
    RZ, RR = 88., 18.
    S.ring_xz(0., RZ, FACE - 2.2, FACE - .2, RR, RR - 2.4, 56)
    S.ring_xz(0., RZ, FACE - 1.9, FACE - .4, RR - 1.0, RR - 1.6, 56)  # inner bead
    GL.disc_xz(0., RZ, FACE - .3, RR - 1.9, 56)
    for i in range(16):
        a = 2 * pi * i / 16
        S.bar(cos(a) * RR * .60, FACE - 1.55, RZ + sin(a) * RR * .60,
              RR * .80, 1.15, 1.5, a)
    S.ring_xz(0., RZ, FACE - 1.9, FACE - .5, RR * .30, RR * .30 - 1.8, 28)
    for i in range(12):
        a = 2 * pi * i / 12 + pi / 12
        cx2, cz2 = cos(a) * RR * .62, RZ + sin(a) * RR * .62
        S.ring_xz(cx2, cz2, FACE - 1.8, FACE - .6, 3.1, 2.3, 16)
        GL.disc_xz(cx2, cz2, FACE - 1.85, 2.4, 16)

    # ---------------- gable + crockets
    S.prism_xz([(-22., FH), (22., FH), (0., FH + 40.)], FACE, -2.)
    for sx in (-1, 1):
        slope = math.atan2(40., 22.)
        ang = slope if sx < 0 else pi - slope
        S.bar(sx * 11., FACE - .8, FH + 20., 46., 3.0, 3.2, ang)
    # crockets along the gable slope
    for k in range(1, 7):
        t = k / 7.
        for sx in (-1, 1):
            G_ = FH + 40. * t
            Gx = sx * 22. * (1. - t)
            pinnacle(S, Gx, FACE - .9, G_ + 1.0, 2.0, 6.5)
    # gable oculus
    S.ring_xz(0., FH + 17., FACE - 1.2, FACE - .2, 5.4, 3.8, 24)
    GL.disc_xz(0., FH + 17., FACE - .3, 4.0, 24)
    # apex finial
    S.pyr(0., FACE - .8, FH + 40., 3.4, 3.4, 14., sides=4, rz=pi * .25)
    B.sphere(0., FACE - .8, FH + 55., 1.1, sub=1)

    for sx in (-1, 1):
        for i in range(2):
            bx = sx * (24.5 + i * 4.6)
            pinnacle(S, bx, FACE - .4, FH, 3.0, 12.)
    # ---------------- towers: dense vertical articulation on all four faces
    THALF = TW * .5
    TS, VS = TW / 23., 1.0769        # detail scale: x = tower width, z = storey
    SH = 130. * VS                    # shaft height
    for sx in (-1, 1):
        tx, ty = sx * TX, TY
        S.box(tx, ty, SH * .5, TW, TW, SH)
        FACES = [Face(tx, ty, 0., -1., THALF), Face(tx, ty, 0., 1., THALF),
                 Face(tx, ty, -1., 0., THALF), Face(tx, ty, 1., 0., THALF)]
        FY = ty - THALF

        # corner buttresses: stepped, fluted with twin sub-pilasters
        for cx2 in (-1, 1):
            for cy2 in (-1, 1):
                ox, oy = cx2 * (THALF - 1.6 * TS), cy2 * (THALF - 1.6 * TS)
                for (z0, z1, w0) in ((0., 62., 6.0), (62., 98., 5.2), (98., 130., 4.4)):
                    z0, z1, w1 = z0 * VS, z1 * VS, w0 * TS
                    S.box(tx + ox, ty + oy, (z0 + z1) * .5, w1, w1, z1 - z0)
                    for (fnx, fny) in ((cx2, 0.), (0., cy2)):
                        Fb = Face(tx + ox, ty + oy, fnx, fny, w1 * .5)
                        for uu in (-w1 * .26, w1 * .26):
                            Fb.box(S, uu, (z0 + z1) * .5, w1 * .16, z1 - z0 - .3,
                                   -.05, .55 * TS)
                S.pyr(tx + ox, ty + oy, SH, 5.0 * TS, 5.0 * TS, 6. * VS, sides=4,
                      rz=pi * .25)

        # ---- per-face articulation (all four sides identical)
        for F in FACES:
            # horizontal stage divisions
            for zc, hh, dd in ((30., 1.8, .85), (92., 1.8, .85), (129., 2.4, 1.05)):
                F.box(S, 0., zc * VS, TW + 1.5 * TS, hh * VS, -.15, dd * TS)
            for zc in (8., 34., 108.):
                F.box(S, 0., zc * VS, TW + .9 * TS, 1.0 * VS, -.15, .52 * TS)

            # base register: three blind lancets, each under a gablet
            for u0 in (-5.2, 0., 5.2):
                face_lancet(F, GL, S, u0 * TS, 10. * VS, 27. * VS, 3.2 * TS,
                            d_gl=.10, frame=.55 * TS)
                face_gablet(F, S, u0 * TS, 27.8 * VS, 4.8 * TS, 3.6 * VS,
                            .05, .75 * TS)

            # main register: twin tracery windows
            for u0 in (-3.9, 3.9):
                face_lancet(F, GL, S, u0 * TS, 36. * VS, 88. * VS, 5.8 * TS,
                            d_gl=.10, frame=.62 * TS)
                for mu in (-2.45, 0., 2.45):
                    F.box(S, (u0 + mu) * TS, 58.5 * VS, .52 * TS, 45. * VS,
                          .05, .50 * TS)
                rr = 1.25 * TS
                circ = [(u0 * TS + cos(2 * pi * i / 12) * rr,
                         84.0 * VS + sin(2 * pi * i / 12) * rr) for i in range(12)]
                F.prism(GL, circ, .06, .22)
                F.ring(S, u0 * TS, 84.0 * VS, 1.72 * TS, 1.26 * TS, .0, .55 * TS, 16)
                face_gablet(F, S, u0 * TS, 89.2 * VS, 7.4 * TS, 5.2 * VS,
                            .05, .85 * TS)

            # belfry louvers
            for u0 in (-5.7, -1.9, 1.9, 5.7):
                face_lancet(F, GL, S, u0 * TS, 111. * VS, 127. * VS, 2.5 * TS,
                            d_gl=.14, frame=.45 * TS)
                for bz in (114., 118., 122.):
                    F.box(S, u0 * TS, bz * VS, 2.5 * TS, .42 * VS, .16, .52 * TS)

            # pinnacles crowning the stage
            for u0 in (-6.3, 6.3):
                px, py, _ = F.p(u0 * TS, .55 * TS, 0.)
                pinnacle(S, px, py, SH, 2.8 * TS, 10. * VS)

        # clock on the front face
        clock_z = 100. * VS
        S.ring_xz(tx, clock_z, FY - 1.0 * TS, FY - .1, 3.9 * TS, 3.0 * TS, 24)
        GL.disc_xz(tx, clock_z, FY - .40 * TS, 3.1 * TS, 24)
        for (ln, ang) in ((2.4 * TS, pi * .5), (2.9 * TS, pi * .10)):
            S.bar(tx + cos(ang) * ln * .5, FY - 1.25 * TS, clock_z + sin(ang) * ln * .5,
                  ln, .42 * VS, .42 * TS, ang)

        # cornice + belfry stage
        BW = 24. * TS
        S.box(tx, ty, 131.5 * VS, TW + 2.4 * TS, TW + 2.4 * TS, 3. * VS)
        S.box(tx, ty, 154. * VS, BW, BW, 44. * VS)
        for F in (Face(tx, ty, 0., -1., BW * .5), Face(tx, ty, 0., 1., BW * .5),
                  Face(tx, ty, -1., 0., BW * .5), Face(tx, ty, 1., 0., BW * .5)):
            F.box(S, 0., 136. * VS, BW, 1.2 * VS, -.1, .55 * TS)
            F.box(S, 0., 175. * VS, BW, 1.4 * VS, -.1, .7 * TS)
            for u0 in (-6.0, 6.0):
                face_lancet(F, GL, S, u0 * TS, 137. * VS, 173.5 * VS, 5.8 * TS,
                            d_gl=.14, frame=.5 * TS)
                for mu in (-2.35, 2.35):
                    F.box(S, (u0 + mu) * TS, 151.5 * VS, .5 * TS, 29. * VS,
                          .07, .52 * TS)
                rr = 1.2 * TS
                circ = [(u0 * TS + cos(2 * pi * i / 12) * rr,
                         168.5 * VS + sin(2 * pi * i / 12) * rr) for i in range(12)]
                F.prism(GL, circ, .08, .24)
                F.ring(S, u0 * TS, 168.5 * VS, 1.65 * TS, 1.2 * TS, .0, .58 * TS, 16)
                face_gablet(F, S, u0 * TS, 174.6 * VS, 7.0 * TS, 4.6 * VS,
                            -.05, .8 * TS)
            F.box(S, 0., 155. * VS, 1.5 * TS, 38. * VS, -.05, .8 * TS)
        for cx2 in (-1, 1):
            for cy2 in (-1, 1):
                S.box(tx + cx2 * 11.4 * TS, ty + cy2 * 11.4 * TS, 155. * VS,
                      2.6 * TS, 2.6 * TS, 46. * VS)
        S.box(tx, ty, 179. * VS, 28. * TS, 28. * TS, 5. * VS)
        for cx2 in (-1, 1):
            for cy2 in (-1, 1):
                pinnacle(S, tx + cx2 * 12. * TS, ty + cy2 * 12. * TS, 181. * VS,
                         5.0 * TS, 24. * VS, rot=pi * .25)
        for i in range(4):
            a = pi * .5 * i
            pinnacle(S, tx + cos(a) * 12.5 * TS, ty + sin(a) * 12.5 * TS,
                     181. * VS, 3.6 * TS, 15. * VS)

        # octagonal spire + lucarnes + ridge crockets
        SPH = 132. * VS
        S.pyr(tx, ty, 181. * VS, 22. * TS, 22. * TS, SPH, sides=8)
        S.box(tx, ty, 182.4 * VS, 24.5 * TS, 24.5 * TS, 3.2 * VS)
        for i in range(4):
            a = pi * .5 * i + pi * .25
            F = Face(tx, ty, cos(a), sin(a), 11.0 * TS)
            F.box(S, 0., 192. * VS, 8.6 * TS, 18. * VS, -1.6 * TS, .7 * TS)
            face_lancet(F, GL, S, 0., 184. * VS, 196. * VS, 4.2 * TS,
                        d_gl=.78 * TS, frame=.45 * TS)
            face_gablet(F, S, 0., 200. * VS, 8.6 * TS, 6.0 * VS, .1 * TS, 1.0 * TS)
        for k in range(1, 10):
            t = k / 10.
            r = (11.0 * (1. - t) + .35) * TS
            z = 181. * VS + SPH * t
            for i in range(8):
                a = pi * .25 * i
                pinnacle(S, tx + cos(a) * r, ty + sin(a) * r, z - 1.1 * VS,
                         (.95 + 1.0 * (1. - t)) * TS, (2.2 + 2.8 * (1. - t)) * VS)
        B.sphere(tx, ty, 314. * VS, 1.6 * TS, sub=1)
        B.box(tx, ty, 320. * VS, .7 * TS, .7 * TS, 9. * VS)
        B.box(tx, ty, 323. * VS, 4.6 * TS, .7 * TS, .7 * VS)

    # ---------------- flying buttresses
    y = 28.
    while y < LEN - 24.:
        if abs(y - 105.) < 22.:
            y += 26.
            continue
        for sx in (-1, 1):
            S.box(sx * 66., y, 36., 11., 9., 72.)
            S.box(sx * 66., y, 74., 12., 10., 4.)
            pinnacle(S, sx * 66., y, 76., 7.4, 24.)
            flyer(S, sx, y, 64., 31., 68., 74., thick=3.4, bulge=12., half=2.2)
            S.box(sx * 30.6, y, 71.5, 3.6, 7., 15.)
        y += 33.

    # ---------------- chevet: hemicycle ambulatory + radiating chapels + buttress fan
    ACY, AR = LEN - 6., 48.
    S.lathe(0., ACY, 0., [(AR, 0.), (AR, 58.), (AR - 5., 66.)], sides=16)
    for i in range(11):
        a = -pi * .5 + pi * i / 10.
        lancet(GL, sin(a) * (AR - .6), 16., 46., 6.4,
               ACY + cos(a) * (AR - .6) - .4, ACY + cos(a) * (AR - .6) + .4)
    R.pyr(0., ACY, 66., AR * 2.04, AR * 2.04, 34., sides=16)
    for i in range(7):
        a = -pi * .5 + pi * i / 6.
        dx, dy = sin(a), cos(a)
        # radiating chapel
        S.lathe(dx * (AR + 4.), ACY + dy * (AR + 4.), 0.,
                [(11., 0.), (11., 32.), (9., 37.)], sides=8)
        R.pyr(dx * (AR + 4.), ACY + dy * (AR + 4.), 37., 23., 23., 13., sides=8)
        pinnacle(S, dx * (AR + 6.), ACY + dy * (AR + 6.), 48., 6., 16.)
        # buttress pier with a stepped flying arch reaching the clerestory
        pr = AR + 28.
        px, py = dx * pr, ACY + dy * pr
        for (z0, z1, w0, d0) in ((0., 30., 12., 15.), (30., 46., 10.5, 13.)):
            S.box(px, py, (z0 + z1) * .5, w0, d0, z1 - z0, rz=a)
        S.box(px, py, 47.5, 12.5, 16.5, 3., rz=a)
        pinnacle(S, px, py, 49., 8.5, 26.)
        for k in range(3):
            t = (k + .5) / 3.
            rx = dx * (pr - 16. * t)
            ry = ACY + dy * (pr - 16. * t)
            S.box(rx, ry, 52. + 8. * t, 9.5, 7., 3.4, rz=a)
    S.pyr(0., ACY, 86., 9., 9., 46., sides=8)

    # ---------------- transept
    TXY = 105.
    S.box(0, TXY, 28., 132., 34., 56.)
    S.prism_yz([(-17.5, 56.), (0., 84.), (17.5, 56.)], -66., 66.)
    for sx in (-1, 1):
        for sy in (-1, 1):
            pinnacle(S, sx * 63., TXY + sy * 14., 56., 5.2, 24.)
            S.box(sx * 63., TXY + sy * 14., 28., 6.0, 6.0, 56.)
    for sx in (-1, 1):
        S.box(sx * 66.5, TXY, 42., 2.4, 20., 40.)

    # ---------------- crossing fleche
    S.lathe(0., TXY, 80., [(7.5, 0.), (7.5, 52.), (6.6, 56.)], sides=8)
    S.pyr(0., TXY, 136., 14., 14., 62., sides=8)
    for i in range(4):
        a = pi * .5 * i + pi * .25
        pinnacle(S, cos(a) * 12., TXY + sin(a) * 12., 84., 4.6, 22.)
    B.sphere(0., TXY, 199., 1.0, sub=1)

    # ---------------- ridge pinnacle forest
    y = 22.
    while y < LEN - 8.:
        pinnacle(S, 0., y, 127., 7.0, 26.)
        y += 26.
    S.box(0, LEN * .5, 132., 3.2, LEN - 10, 4.)

    # ---------------- merge + place
    CS = 1.25     # fantasy scale: the reference cathedral dwarfs the viaduct
    mat = (Matrix.Translation(Vector(origin)) @ Matrix.Rotation(rot_z, 4, 'Z')
           @ Matrix.Scale(CS, 4))
    objs = []
    for G, nm, m in ((S, "Cat_Stone", stone), (R, "Cat_Roof", roofm),
                     (GL, "Cat_Glass", glass), (B, "Cat_Brass", brass)):
        ob = G.build(nm, m)
        if ob:
            ob.data.transform(mat)
            ob.data.update()
            objs.append(ob)
    return objs


def colonnade(center, radius, a0, a1, ncols, z, stone):
    """arc of columns + entablature on the plateau edge"""
    objs = []
    prev = None
    for i in range(ncols):
        a = a0 + (a1 - a0) * i / (ncols - 1)
        x = center.x + sin(a) * radius
        y = center.y + cos(a) * radius
        h = 26.
        bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=1.5, depth=h,
                                            location=(x, y, z + h * .5))
        ob = bpy.context.object
        ob.name = "Col"
        ob.data.materials.append(stone)
        objs.append(ob)
    # entablature as segmented boxes
    for i in range(ncols - 1):
        a0i = a0 + (a1 - a0) * i / (ncols - 1)
        a1i = a0 + (a1 - a0) * (i + 1) / (ncols - 1)
        x0 = center.x + sin(a0i) * radius
        y0 = center.y + cos(a0i) * radius
        x1 = center.x + sin(a1i) * radius
        y1 = center.y + cos(a1i) * radius
        mx, my = (x0 + x1) * .5, (y0 + y1) * .5
        L = hypot(x1 - x0, y1 - y0) * 1.15
        rz = math.atan2(y1 - y0, x1 - x0)
        objs.append(box("Entab", mx, my, z + 27., L, 5., 3.5, rz=rz, material=stone))
    return objs

def bell_tower(x, y, z, H, W, stone, glass, name="BellTower", rot=0.):
    """slender square campanile: tall blank shaft with corner buttresses,
    one lancet per face, a huge traceried belfry, arcaded cornice, steep spire"""
    G, D = Geo(), Geo()
    r = W * .5
    SH = H * .560              # shaft top
    B0, B1 = H * .560, H * .800
    T0 = H * .822
    RB = W * .465              # belfry half-width

    def put(geo, u0, u1, z0, z1, axis, sgn, rf, d0, d1, arch=True):
        """u0..u1 span the face width (relative to the tower centre);
        d0..d1 are offsets outward from the face plane rf"""
        if arch:
            zs = z0 + (z1 - z0) * .68
            bp = [(u0, z0)] + list(reversed(arch_pts(u0, u1, zs))) + [(u1, z0)]
        else:
            bp = [(u0, z0), (u1, z0), (u1, z1), (u0, z1)]
        if axis == 'y':
            pts = [(x + u, zz) for u, zz in bp]
            a, b = y + sgn * (rf + d0), y + sgn * (rf + d1)
            geo.prism_xz(pts, min(a, b), max(a, b))
        else:
            pts = [(y + u, zz) for u, zz in bp]
            a, b = x + sgn * (rf + d0), x + sgn * (rf + d1)
            geo.prism_yz(pts, min(a, b), max(a, b))

    def prism4(bp, axis, sgn, rf, d0, d1):
        if axis == 'y':
            pts = [(x + u, zz) for u, zz in bp]
            a, b = y + sgn * (rf + d0), y + sgn * (rf + d1)
            G.prism_xz(pts, min(a, b), max(a, b))
        else:
            pts = [(y + u, zz) for u, zz in bp]
            a, b = x + sgn * (rf + d0), x + sgn * (rf + d1)
            G.prism_yz(pts, min(a, b), max(a, b))

    def face_lancet(u0, u1, z0, z1, rf, axis, sgn, fr=.10, dp=.05, arch=True):
        """dark glass set against the wall, a moulded stone surround standing
        proud of it - the depth step is what makes it read as a real opening"""
        put(D, u0, u1, z0, z1, axis, sgn, rf, 0., dp * .32, arch)
        b0, b1 = u0 - fr * W, u1 + fr * W
        ztop = z1 + fr * W * .55
        for (a, b) in ((b0, u0), (u1, b1)):
            put(G, a, b, z0 - fr * W, ztop, axis, sgn, rf, 0., dp, arch=False)
        zs = z0 + (z1 - z0) * .68
        inner = arch_pts(u0, u1, zs, steps=8)
        outer = arch_pts(b0, b1, zs, steps=8)
        for k in range(len(inner) - 1):
            prism4([inner[k], inner[k + 1], outer[k + 1], outer[k]], axis, sgn, rf, 0., dp)

    # ---------------------------------------------------------------- shaft
    G.box(x, y, z + SH * .5, W, W, SH)
    for sx in (-1, 1):
        for sy in (-1, 1):
            ox, oy = x + sx * (r - W * .048), y + sy * (r - W * .048)
            G.box(ox, oy, z + SH * .5, W * .096, W * .096, SH)
    G.box(x, y, z + H * .010, W * 1.10, W * 1.10, H * .022)
    for t in (.245, .400, SH / H):
        G.box(x, y, z + H * t, W * 1.055, W * 1.055, H * .010)

    # one tall blind lancet per face, plus a small one under it
    for ax in ('y', 'x'):
        for sg in (-1, 1):
            rf = r if ax == 'y' else r
            face_lancet(-W * .105, W * .105, z + H * .285, z + H * .440,
                        rf, ax, sg, fr=.11, dp=.055)
            face_lancet(-W * .048, W * .048, z + H * .150, z + H * .235,
                        rf, ax, sg, fr=.10, dp=.05)
            # centre mullion of the big lancet
            put(G, -W * .012, W * .012, z + H * .285, z + H * .425,
                ax, sg, rf, .018, .032, arch=False)

    # ---------------------------------------------------------------- belfry
    G.box(x, y, (B0 + B1) * .5, W * .93, W * .93, B1 - B0)
    for ax in ('y', 'x'):
        for sg in (-1, 1):
            for uc in (-W * .175, W * .175):
                face_lancet(uc - W * .125, uc + W * .125,
                            z + H * .585, z + H * .775,
                            RB, ax, sg, fr=.075, dp=.06)
                # tracery: three transoms + one mullion per opening
                for tt in (.640, .695, .740):
                    put(G, uc - W * .125, uc + W * .125,
                        z + H * tt, z + H * (tt + .009), ax, sg, RB, .020, .034,
                        arch=False)
                put(G, uc - W * .012, uc + W * .012, z + H * .585, z + H * .765,
                    ax, sg, RB, .020, .034, arch=False)
            # corner pilaster between the two openings
            put(G, -W * .022, W * .022, z + H * .585, z + H * .800,
                ax, sg, RB, .0, .10, arch=False)

    # ------------------------------------------------------- arcaded cornice
    G.box(x, y, z + H * .812, W * 1.12, W * 1.12, H * .016)
    G.box(x, y, z + H * .806, W * .86, W * .86, H * .012)
    m = 7
    for ax in ('y', 'x'):
        for sg in (-1, 1):
            for i in range(m):
                uu = -W * .44 + (W * .88) * i / (m - 1.)
                put(G, uu - W * .014, uu + W * .014, z + H * .800, z + H * .812,
                    ax, sg, RB + W * .005, .05, .42, arch=False)
            put(G, -W * .47, W * .47, z + H * .812, z + H * .820,
                ax, sg, RB, .04, .16, arch=False)

    # ------------------------------------------------------------- spire
    for sx in (-1, 1):
        for sy in (-1, 1):
            ox, oy = x + sx * RB * .93, y + sy * RB * .93
            G.box(ox, oy, z + H * .838, W * .13, W * .13, H * .042)
            G.pyr(ox, oy, z + H * .859, W * .155, W * .155, H * .062,
                  sides=4, rz=pi * .25)
    G.pyr(x, y, z + T0, W * .72, W * .72, H - T0, sides=8, rz=pi * .125)
    for k in range(5):
        t = .06 + k * .085
        rr = W * .72 * (1. - t) * .52
        for i in range(8):
            a = pi * .25 * i + pi * .125
            G.pyr(x + cos(a) * rr, y + sin(a) * rr, z + T0 + (H - T0) * t - 1.0,
                  W * .075, W * .075, H * .030, sides=4, rz=a)
    G.sphere(x, y, z + H + H * .004, W * .035, sub=1)

    for nm, g, mm in ((name + "_Stone", G, stone), (name + "_Glass", D, glass)):
        g.build(nm, mm)

def tower_min(origin, height, width, stone, glass):
    x, y, z = origin
    box("T_Shaft", x, y, z + height * .34, width, width, height * .68, material=stone)
    box("T_Corn", x, y, z + height * .69, width * 1.12, width * 1.12, 2.6, material=stone)
    box("T_Belfry", x, y, z + height * .785, width * .9, width * .9, height * .18,
        material=stone)
    pyramid("T_Spire", x, y, z + height * .875, width * .8, width * .8, height * .34,
            material=stone, sides=8)
    for cx in (-1, 1):
        for cy in (-1, 1):
            pyramid("T_Pin", x + cx * width * .48, y + cy * width * .48,
                    z + height * .70, 2.8, 2.8, 12., material=stone)

# ------------------------------------------------------------------ town / veg
def house(x, y, z, w, d, h, roofm, wallm, rz):
    box("House", x, y, z + h * .5, w, d, h, rz=rz, material=wallm)
    pyramid("HRoof", x, y, z + h, w * 1.14, d * 1.14, h * .40, material=roofm, rz=rz)

RAD_CATH = radians(-58.)

def build_town(wallm, roofm):
    random.seed(7)
    n = 0
    tries = 0
    ca, sa = cos(-RAD_CATH), sin(-RAD_CATH)
    while n < 2100 and tries < 40000:
        tries += 1
        ang = random.uniform(-pi, pi)
        r = (random.uniform(150. ** 2, 840. ** 2)) ** .5
        x = CATH.x + sin(ang) * r
        y = CATH.y - cos(ang) * r * .95
        if y > 1520. or y < 470.:
            continue
        # cathedral-local test so the town hugs the terrace wall
        dx, dy = x - CATH.x, y - CATH.y
        lx = dx * ca - dy * sa
        ly = dx * sa + dy * ca
        if -165. < lx < 170. and -70. < ly < 395.:
            continue
        # keep the viaduct corridor clear
        vpx, _vs = path_x_at(y)
        if abs(x - vpx) < 27.:
            continue
        z = terrain_h(x, y)
        if z > MESA_Z + 30. or z < -130.:
            continue
        house(x, y, z - 5.0, random.uniform(9., 21.), random.uniform(9., 19.),
              random.uniform(9., 18.), roofm, wallm, random.uniform(0, pi))
        n += 1
    return n

def build_lower_town(wallm, roofm):
    """dense grid of houses filling the slope between the viaduct and the cathedral:
    the reference reads as a city climbing toward the west front"""
    random.seed(41)
    n = 0
    for gy in range(22):
        for gx in range(18):
            x = -72. + gx * 25. + random.uniform(-6., 6.)
            y = 468. + gy * 29. + random.uniform(-6., 6.)
            vpx, _v = path_x_at(y)
            if abs(x - vpx) < 30.:
                continue
            if hypot(x - CATH.x, y - CATH.y) < 185.:
                continue
            z = terrain_h(x, y)
            if z > MESA_Z + 30. or z < -95.:
                continue
            if random.random() < .10:
                continue
            house(x, y, z - 5.0, random.uniform(9., 17.), random.uniform(9., 16.),
                  random.uniform(8., 15.), roofm, wallm, random.uniform(0, pi))
            n += 1
    return n


def build_terrace_walls(wallm, stonem):
    """low rubble retaining walls stepping down the valley bank, so the green
    slope behind the viaduct stops reading as an empty field"""
    random.seed(77)
    n = 0
    for row in range(7):
        y0 = 520. + row * 66.
        for seg in range(26):
            x0 = -10. + seg * 13.5
            x1 = x0 + 13.5
            if random.random() < .18:
                continue
            z0, z1 = terrain_h(x0, y0), terrain_h(x1, y0)
            if max(z0, z1) > 70. or min(z0, z1) < -80.:
                continue
            vpx, _v = path_x_at(y0)
            if x0 < vpx + 16.:
                continue
            mx = (x0 + x1) * .5
            box("Terrace", mx, y0 + random.uniform(-2., 2.),
                (z0 + z1) * .5 + .5, 13.0, 1.1, 2.8 + abs(z1 - z0),
                material=stonem)
            n += 1
    return n


def build_mesa_skirt(wallm, roofm, n=520):
    """ring of houses clinging to the cathedral's mesa skirt, facing the camera:
    the reference shows the city climbing right up to the west front"""
    random.seed(303)
    k = 0
    tries = 0
    while k < n and tries < 9000:
        tries += 1
        a = radians(random.uniform(-185., -35.))
        r = random.uniform(292., 472.)
        x = CATH.x + cos(a) * r
        y = CATH.y + sin(a) * r
        if y < 430.:
            continue
        vpx, _v = path_x_at(y)
        if abs(x - vpx) < 22.:
            continue
        z = terrain_h(x, y)
        if z > MESA_Z + 12. or z < -70.:
            continue
        house(x, y, z - 7.5, random.uniform(9., 17.), random.uniform(9., 16.),
              random.uniform(9., 16.), roofm, wallm, random.uniform(0, pi))
        k += 1
    return k


def build_tower_town(wallm, roofm, tx, ty, n=76):
    """houses clustered round the campanile so it rises out of the city"""
    random.seed(131)
    k = 0
    tries = 0
    while k < n and tries < 2600:
        tries += 1
        a = random.uniform(0, 2 * pi)
        r = random.uniform(26., 105.)
        x = tx + cos(a) * r
        y = ty + sin(a) * r * .85
        vpx, _v = path_x_at(y)
        if abs(x - vpx) < 20.:
            continue
        z = terrain_h(x, y)
        if z > MESA_Z + 10. or z < -80.:
            continue
        house(x, y, z - 4.0, random.uniform(9., 16.), random.uniform(9., 15.),
              random.uniform(8., 15.), roofm, wallm, random.uniform(0, pi))
        k += 1
    return k


def build_rampart(pts, wallm, h=6.5, t=3.2):
    """rubble terrace wall stepping with the slope, with square towers at the nodes"""
    for i in range(len(pts) - 1):
        x0, y0 = pts[i]
        x1, y1 = pts[i + 1]
        z0, z1 = terrain_h(x0, y0), terrain_h(x1, y1)
        mx, my = (x0 + x1) * .5, (y0 + y1) * .5
        L = hypot(x1 - x0, y1 - y0) + 1.8
        rz = math.atan2(y1 - y0, x1 - x0)
        zb, zt = min(z0, z1) - 2.5, max(z0, z1) + h
        box("Rampart", mx, my, (zb + zt) * .5, L, t, zt - zb, rz=rz, material=wallm)
    for (x, y) in pts:
        z = terrain_h(x, y)
        box("RamTower", x, y, z + h * .62, t * 2.1, t * 2.1, h * 2.4, material=wallm)
        pyramid("RamCap", x, y, z + h * 1.82, t * 2.5, t * 2.5, t * 1.3,
                material=wallm, sides=4, rz=pi * .25)

def conifer(x, y, z, h, green):
    box("Trunk", x, y, z + h * .15, 1.5, 1.5, h * .3, material=green)
    for k in range(3):
        r = h * (.30 - k * .07)
        pyramid("Conif", x, y, z + h * (.20 + k * .21), r * 2, r * 2, h * .45,
                material=green, sides=7)

def rock(x, y, z, s, stonem):
    me = bpy.data.meshes.new("Rock")
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.)
    for v in bm.verts:
        v.co.x *= s * random.uniform(.7, 1.6)
        v.co.y *= s * random.uniform(.7, 1.5)
        v.co.z *= s * random.uniform(.4, .9)
        v.co += Vector((x, y, z))
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("Rock", me)
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(stonem)

def bush(x, y, z, s, green):
    me = bpy.data.meshes.new("Bush")
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=1, radius=1.)
    for v in bm.verts:
        v.co.x *= s * random.uniform(.8, 1.4)
        v.co.y *= s * random.uniform(.8, 1.4)
        v.co.z *= s * random.uniform(.55, .95)
        v.co += Vector((x, y, z + s * .45))
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("Bush", me)
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(green)


def build_veg(green, stonem, cx0, cy0):
    random.seed(31)
    centers = []
    for i in range(26):
        centers.append((random.uniform(-330., 520.), random.uniform(-520., 1000.),
                        random.uniform(30., 90.)))
    for (cx, cy, rad) in centers:
        for k in range(random.randint(6, 16)):
            a = random.uniform(0, 2 * pi)
            r = random.uniform(0., rad)
            x, y = cx + cos(a) * r, cy + sin(a) * r * .8
            z = terrain_h(x, y)
            if z > 130. or z < -70. or hypot(x - cx0, y - cy0) < 120.:
                continue
            conifer(x, y, z, random.uniform(13., 27.), green)
    for i in range(150):
        x, y = random.uniform(120., 1000.), random.uniform(620., 1500.)
        z = terrain_h(x, y)
        if z > MESA_Z - 4. or z < -110.:
            continue
        conifer(x, y, z, random.uniform(12., 22.), green)
    for i in range(250):
        x = random.uniform(-140., 250.)
        y = random.uniform(-60., 470.)
        z = terrain_h(x, y)
        rock(x, y, z, random.uniform(0.7, 2.6), stonem)
    for i in range(620):
        x = random.uniform(-160., 300.)
        y = random.uniform(-70., 560.)
        z = terrain_h(x, y)
        if hypot(x - cx0, y - cy0) < 8.:
            continue
        bush(x, y, z, random.uniform(0.7, 1.5), green)
    for i in range(620):
        x, y = random.uniform(110., 580.), random.uniform(900., 1260.)
        z = terrain_h(x, y)
        if z < -20. or z > MESA_Z + 6.:
            continue
        if hypot(x - CATH.x, y - CATH.y) < 210.:
            continue
        conifer(x, y, z, random.uniform(14., 26.), green)
    for i in range(340):
        x, y = random.uniform(20., 360.), random.uniform(560., 1010.)
        z = terrain_h(x, y)
        if z > MESA_Z - 6. or z < -95.:
            continue
        vpx, _v = path_x_at(y)
        if abs(x - vpx) < 24.:
            continue
        conifer(x, y, z, random.uniform(11., 22.), green)
    for i in range(170):
        x, y = random.uniform(-300., 60.), random.uniform(300., 960.)
        z = terrain_h(x, y)
        if z < 60.:
            continue
        conifer(x, y, z, random.uniform(14., 26.), green)
    for i in range(110):
        x, y = random.uniform(-560., -160.), random.uniform(-300., 1100.)
        rock(x, y, terrain_h(x, y), random.uniform(6., 26.), stonem)


# ------------------------------------------------------------------ main
# ------------------------------------------------------------------ sky / clouds / path
def build_sky(sc):
    w = bpy.data.worlds.new("W")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    sky = nt.nodes.new("ShaderNodeTexSky")
    for t in ("MULTIPLE_SCATTERING", "NISHITA", "HOSEK_WILKIE"):
        try:
            sky.sky_type = t
            break
        except Exception:
            continue
    try:
        sky.sun_elevation = radians(38.)
        sky.sun_rotation = radians(150.)
        sky.altitude = 200.
        sky.dust_density = 1.6
    except Exception:
        pass
    nt.links.new(sky.outputs[0], bg.inputs[0])
    bg.inputs[1].default_value = 0.16
    return w

def build_clouds(white, n=20):
    random.seed(99)
    sc = bpy.context.scene
    cam = sc.camera
    for i in range(n):
        for _try in range(60):
            cx = random.uniform(-2000., 2400.)
            cy = random.uniform(3200., 6800.)
            cz = random.uniform(980., 1750.)
            span = random.uniform(240., 430.)
            _v = world_to_camera_view(sc, cam, Vector((cx, cy, cz)))
            _u, _vv = _v.x, 1. - _v.y
            if 0.10 < _u < 0.50 and _vv < 0.75:
                continue
            break
        bm = bmesh.new()
        for j in range(random.randint(8, 14)):
            r = span * random.uniform(.30, .55)
            ox = random.uniform(-1., 1.) * span * .42
            oy = random.uniform(-1., 1.) * span * .24
            oz = random.uniform(-.10, .70) * span * .55
            b2 = bmesh.new()
            bmesh.ops.create_icosphere(b2, subdivisions=3, radius=1.)
            for v in b2.verts:
                v.co = v.co * r
                v.co.z *= .92
                v.co.x += ox
                v.co.y += oy
                v.co.z += oz
            me2 = bpy.data.meshes.new("t")
            b2.to_mesh(me2)
            b2.free()
            tmp = bpy.data.objects.new("t", me2)
            bpy.context.scene.collection.objects.link(tmp)
            bm.from_mesh(me2, use_shape_key=False)
            bpy.data.objects.remove(tmp, do_unlink=True)
            bpy.data.meshes.remove(me2)
        for v in bm.verts:
            v.co.x += cx
            v.co.y += cy
            v.co.z += cz
        m2 = bpy.data.meshes.new("CloudPart")
        bm.to_mesh(m2)
        bm.free()
        ob = bpy.data.objects.new("Cloud", m2)
        bpy.context.scene.collection.objects.link(ob)
        ob.data.materials.append(white)
        for p in ob.data.polygons:
            p.use_smooth = True

def build_path_ribbon(path_pts, width, material, z_off=0.35):
    n = len(path_pts)
    verts, faces = [], []
    for i, (x, y) in enumerate(path_pts):
        if i == 0:
            dx, dy = path_pts[1][0] - x, path_pts[1][1] - y
        elif i == n - 1:
            dx, dy = x - path_pts[-2][0], y - path_pts[-2][1]
        else:
            dx, dy = path_pts[i + 1][0] - path_pts[i - 1][0], path_pts[i + 1][1] - path_pts[i - 1][1]
        L = max(1e-6, hypot(dx, dy))
        nx, ny = -dy / L, dx / L
        for sgn in (-1, 1):
            px = x + nx * width * .5 * sgn
            py = y + ny * width * .5 * sgn
            verts.append((px, py, terrain_h(px, py) + z_off))
    for i in range(n - 1):
        a = i * 2
        faces.append((a, a + 1, a + 3, a + 2))
    return mesh_obj("CobblePath", verts, faces, material)



def build_atmos(sc, color=(.84, .89, .95), start=500., end=5200., amount=.72):
    """aerial perspective via mist pass + compositor"""
    try:
        sc.view_layers[0].use_pass_mist = True
        sc.world.mist_settings.use_mist = True
        sc.world.mist_settings.start = start
        sc.world.mist_settings.depth = end - start
        sc.world.mist_settings.falloff = 'QUADRATIC'
        sc.use_nodes = True
        nt = sc.node_tree
        for n in list(nt.nodes):
            nt.nodes.remove(n)
        rl = nt.nodes.new("CompositorNodeRLayers")
        comp = nt.nodes.new("CompositorNodeComposite")
        mix = nt.nodes.new("CompositorNodeMixRGB")
        mix.blend_type = 'MIX'
        mix.use_clamp = True
        mr = nt.nodes.new("CompositorNodeMapRange")
        mr.inputs[1].default_value = 0.0
        mr.inputs[2].default_value = 1.0
        mr.inputs[3].default_value = 0.0
        mr.inputs[4].default_value = amount
        nt.links.new(rl.outputs["Mist"], mr.inputs[0])
        nt.links.new(mr.outputs[0], mix.inputs[0])
        nt.links.new(rl.outputs["Image"], mix.inputs[1])
        mix.inputs[2].default_value = (color[0], color[1], color[2], 1)
        nt.links.new(mix.outputs[0], comp.inputs[0])
        print("ATMOS ok")
    except Exception as e:
        print("ATMOS failed:", e)




def ground_mat():
    """terrain material with three noise scales so the foreground meadows get
    soil patches, bare rock and grass mottling instead of one flat green"""
    m = proc_mat("Ground", (.075, .135, .055), (.20, .27, .11), scale=.012,
                 rough=.95, bump=.14, bump_scale=1.6, detail=8.)
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tc = nt.nodes["Texture Coordinate"]
    src = bsdf.inputs["Base Color"].links[0].from_socket

    def mix_noise(src, col, scale, amt, detail=4, p0=.46, p1=.60):
        nn = nt.nodes.new("ShaderNodeTexNoise")
        nn.inputs["Scale"].default_value = scale
        nn.inputs["Detail"].default_value = detail
        nt.links.new(tc.outputs["Object"], nn.inputs["Vector"])
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].position = p0
        ramp.color_ramp.elements[1].position = p1
        ramp.color_ramp.elements[0].color = (0., 0., 0., 1.)
        ramp.color_ramp.elements[1].color = (amt, amt, amt, 1.)
        nt.links.new(nn.outputs["Fac"], ramp.inputs["Fac"])
        mx = nt.nodes.new("ShaderNodeMixRGB")
        mx.blend_type = 'MIX'
        mx.inputs[2].default_value = (col[0], col[1], col[2], 1.)
        nt.links.new(src, mx.inputs[1])
        nt.links.new(ramp.outputs["Color"], mx.inputs[0])
        return mx.outputs[0]

    o = mix_noise(src, (.33, .27, .16), .045, .60, 5, .44, .62)
    o = mix_noise(o, (.30, .30, .27), .150, .45, 6, .50, .66)
    o = mix_noise(o, (.115, .195, .070), .620, .55, 7, .40, .60)

    # high ground sheds the meadow and turns to bare rock
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(geo.outputs["Position"], sep.inputs[0])

    def by_z(src, col, z0, z1, amt):
        mr = nt.nodes.new("ShaderNodeMapRange")
        mr.inputs[1].default_value = z0
        mr.inputs[2].default_value = z1
        mr.inputs[3].default_value = 0.
        mr.inputs[4].default_value = amt
        nt.links.new(sep.outputs["Z"], mr.inputs[0])
        mx = nt.nodes.new("ShaderNodeMixRGB")
        mx.blend_type = 'MIX'
        mx.inputs[2].default_value = (col[0], col[1], col[2], 1.)
        nt.links.new(src, mx.inputs[1])
        nt.links.new(mr.outputs[0], mx.inputs[0])
        return mx.outputs[0]

    o = by_z(o, (.175, .185, .175), 95., 185., .78)
    o = by_z(o, (.33, .34, .36), 215., 340., .85)
    nt.links.new(o, bsdf.inputs["Base Color"])
    return m


def fog_mat(mat, c1=(.66, .75, .86), y0=1250., y1=4200., amt=.88):
    """mix the material toward a hazy blue by distance so far ridges read as
    distant mountains instead of a green wall"""
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    src = bsdf.inputs["Base Color"].links
    prev = src[0].from_socket if src else None
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs[1].default_value = y0
    mr.inputs[2].default_value = y1
    mr.inputs[3].default_value = 0.
    mr.inputs[4].default_value = amt
    mix = nt.nodes.new("ShaderNodeMixRGB")
    mix.blend_type = 'MIX'
    mix.inputs[2].default_value = (c1[0], c1[1], c1[2], 1.)
    nt.links.new(geo.outputs["Position"], sep.inputs[0])
    nt.links.new(sep.outputs["Y"], mr.inputs[0])
    nt.links.new(mr.outputs[0], mix.inputs[0])
    if prev:
        nt.links.new(prev, mix.inputs[1])
    nt.links.new(mix.outputs[0], bsdf.inputs["Base Color"])


def build():
    wipe()
    sc = bpy.context.scene
    stone = proc_mat("Stone", (.32, .315, .295), (.46, .44, .40), scale=.55, rough=.84,
                     bump=.30, bump_scale=9.)
    cath_stone = proc_mat("CathStone", (.62, .615, .585), (.78, .77, .73), scale=.42,
                          rough=.78, bump=.26, bump_scale=11.)
    cath_roof = proc_mat("CathRoof", (.115, .125, .135), (.20, .21, .225), scale=.9,
                         rough=.72, bump=.22)
    stonem = proc_mat("StoneDark", (.30, .29, .27), (.42, .40, .37), scale=.4, rough=.85,
                      bump=.35, bump_scale=8.)
    roofm = proc_mat("Roof", (.16, .085, .065), (.30, .155, .105), scale=1.2, rough=.82,
                     bump=.25)
    wallm = proc_mat("Plaster", (.58, .53, .45), (.72, .67, .57), scale=1.6, rough=.85, bump=.2)
    green = proc_mat("Green", (.10, .18, .08), (.22, .30, .12), scale=.5, rough=.92, bump=.5,
                     bump_scale=22.)
    tower_stone = proc_mat("TowerStone", (.085, .095, .115), (.165, .175, .200),
                           scale=.55, rough=.80, bump=.30, bump_scale=9.)
    glass = M("Dark", (.055, .075, .105), .28)
    brass = M("Brass", (.48, .38, .18), .35, .7)

    cathedral(Vector((CATH.x, CATH.y, MESA_Z)), radians(-58.),
              cath_stone, cath_roof, glass, brass)
    # (ring colonnade dropped: the long terrace arcade replaces it)

    # ---------------- bounds of the finished cathedral
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for ob in sc.objects:
        if ob.type != 'MESH':
            continue
        for c in ob.bound_box:
            w = ob.matrix_world @ Vector(c)
            for k in range(3):
                lo[k] = min(lo[k], w[k])
                hi[k] = max(hi[k], w[k])
    C = (lo + hi) * .5
    S = hi - lo
    print("BOUNDS", [round(v) for v in lo], [round(v) for v in hi],
          "size", [round(v) for v in S])

    # neutral display plinth so the model is not floating in the void
    box("DisplayBase", C.x, C.y, lo.z - .55, S.x * 1.20, S.y * 1.14, 1.1,
        material=M("BaseGrey", (.235, .245, .255), .82))

    # west front normal: local -Y rotated by the cathedral's -58 deg
    NRM = Vector((sin(radians(-58.)), -cos(radians(-58.)), 0.)).normalized()
    RIGHT = Vector((-NRM.y, NRM.x, 0.))
    # frame on the silhouette, not just the plan: the twin spires make the
    # model taller than it is wide, so height has to feed the distance too
    D = max(S.x, S.y, S.z * 1.45) * 1.85

    def mkcam(name, loc, look, lens, ortho=None):
        cd = bpy.data.cameras.new(name + "_d")
        cd.lens = lens
        cd.sensor_width = 36.
        cd.clip_start = 1.
        cd.clip_end = 20000.
        if ortho:
            cd.type = 'ORTHO'
            cd.ortho_scale = ortho
        ob = bpy.data.objects.new(name, cd)
        sc.collection.objects.link(ob)
        ob.location = Vector(loc)
        ob.rotation_euler = (Vector(look) - Vector(loc)).normalized().to_track_quat('-Z', 'Y').to_euler()
        return ob

    ZC = C.z
    mkcam("VIEW_01_正立面", C + NRM * D + Vector((0, 0, ZC * .12)), C, 34.)
    mkcam("VIEW_02_三分之四",
          C + (NRM * .82 + RIGHT * .57).normalized() * D + Vector((0, 0, ZC * .42)), C, 34.)
    mkcam("VIEW_03_侧立面",
          C + (RIGHT * .95 - NRM * .30).normalized() * D + Vector((0, 0, ZC * .40)), C, 34.)
    mkcam("VIEW_04_正交立面", C + NRM * D, C, 50., ortho=S.z * 1.10)
    mkcam("VIEW_05_鸟瞰",
          C + (NRM * .70 + RIGHT * .70).normalized() * D * 1.05 + Vector((0, 0, D * .62)),
          C + Vector((0, 0, S.z * .05)), 35.)
    mkcam("VIEW_06_塔冠",
          C + (NRM * .70 + RIGHT * .50).normalized() * D * .55 + Vector((0, 0, ZC * .72)),
          C + Vector((0, 0, ZC * .58)), 50.)
    mkcam("VIEW_07_高塔全景",
          C + (NRM * .90 + RIGHT * .44).normalized() * D * 1.30 + Vector((0, 0, ZC * .55)),
          C + Vector((0, 0, ZC * .10)), 28.)

    sc.camera = bpy.data.objects["VIEW_01_正立面"]

    eye = C + (NRM * .60 + RIGHT * .62).normalized() * D * 1.15 + Vector((0, 0, D * .55))
    for scr in bpy.data.screens:
        for area in scr.areas:
            if area.type != 'VIEW_3D':
                continue
            for sp in area.spaces:
                if sp.type != 'VIEW_3D':
                    continue
                r = sp.region_3d
                r.view_perspective = 'PERSP'
                r.view_location = C
                r.view_distance = D * 1.25
                r.view_rotation = (C - eye).normalized().to_track_quat('-Z', 'Y')
                sp.clip_start = .5
                sp.clip_end = 20000.
                sp.shading.type = 'MATERIAL'

    sd = Vector((.62, .38, -.68)).normalized()
    sl = bpy.data.lights.new("Sun", 'SUN')
    sl.energy = 2.7
    sl.color = (1.0, .94, .86)
    sl.angle = radians(1.0)
    sun = bpy.data.objects.new("Sun", sl)
    sc.collection.objects.link(sun)
    sun.rotation_euler = sd.to_track_quat('-Z', 'Y').to_euler()

    build_sky(sc)
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE"):
        try:
            sc.render.engine = eng
            print("ENGINE", eng)
            break
        except Exception:
            continue
    try:
        sc.view_settings.view_transform = 'AgX'
        sc.view_settings.look = 'AgX - Punchy'
        sc.view_settings.exposure = -0.35
    except Exception:
        try:
            sc.view_settings.view_transform = 'Filmic'
        except Exception:
            pass
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720
    sc.render.film_transparent = False
    try:
        sc.eevee.taa_render_samples = 24
    except Exception:
        pass

    build_atmos(sc)
    bpy.ops.wm.save_as_mainfile(filepath=BLEND)
    print("SAVED", BLEND)

if __name__ == "__main__":
    build()
