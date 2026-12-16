"""Feasibility prototype: 15-degree ring-wall unit + coiled stone beam, real scale.
Runs headless in Blender 5.x. Writes .blend, textures, FBX, stats JSON.
"""
import bpy, bmesh, math, os, json, time
import numpy as np
from mathutils import Vector, Matrix

T0 = time.time()
OUT = r"D:\Unity\vr_racing\Docs\Feasibility\RingWall_Prototype"
TEX = os.path.join(OUT, "textures")
os.makedirs(TEX, exist_ok=True)
PHASES = {}

# factory startup ships a cube/camera/light; the file must contain the ring only
for _ob in list(bpy.data.objects):
    bpy.data.objects.remove(_ob, do_unlink=True)

def mark(name, t):
    PHASES[name] = round(time.time() - t, 2)

def srgb_to_linear(c):
    c = np.clip(c, 0.0, 1.0)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)

def value_noise(n, cx, cy, seed):
    rng = np.random.default_rng(seed)
    g = rng.random((cy, cx))
    # make periodic
    g = np.vstack([g, g[:1, :]])
    g = np.hstack([g, g[:, :1]])
    xs = np.linspace(0, cx, n, endpoint=False)
    ys = np.linspace(0, cy, n, endpoint=False)
    x0 = np.floor(xs).astype(int); y0 = np.floor(ys).astype(int)
    fx = xs - x0; fy = ys - y0
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
    x1 = (x0 + 1) % cx; y1 = (y0 + 1) % cy
    x0 = x0 % cx; y0 = y0 % cy
    a = g[np.ix_(y0, x0)]; b = g[np.ix_(y0, x1)]
    c = g[np.ix_(y1, x0)]; d = g[np.ix_(y1, x1)]
    top = a + (b - a) * fx[None, :]
    bot = c + (d - c) * fx[None, :]
    return top + (bot - top) * fy[:, None]

def fbm(n, seed):
    return (0.55 * value_noise(n, 48, 48, seed) +
            0.28 * value_noise(n, 112, 112, seed + 1) +
            0.17 * value_noise(n, 256, 256, seed + 2))

def value_noise_rect(nx, ny, cx, cy, seed):
    rng = np.random.default_rng(seed)
    g = rng.random((cy, cx))
    g = np.vstack([g, g[:1, :]])
    g = np.hstack([g, g[:, :1]])
    xs = np.linspace(0, cx, nx, endpoint=False)
    ys = np.linspace(0, cy, ny, endpoint=False)
    x0 = np.floor(xs).astype(int); y0 = np.floor(ys).astype(int)
    fx = xs - x0; fy = ys - y0
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy)
    x1 = (x0 + 1) % cx; y1 = (y0 + 1) % cy
    x0 = x0 % cx; y0 = y0 % cy
    a = g[np.ix_(y0, x0)]; b = g[np.ix_(y0, x1)]
    c = g[np.ix_(y1, x0)]; d = g[np.ix_(y1, x1)]
    top = a + (b - a) * fx[None, :]
    bot = c + (d - c) * fx[None, :]
    return top + (bot - top) * fy[:, None]

def fbm_rect(nx, ny, seed):
    return (0.55 * value_noise_rect(nx, ny, 96, 36, seed) +
            0.30 * value_noise_rect(nx, ny, 224, 84, seed + 1) +
            0.15 * value_noise_rect(nx, ny, 512, 192, seed + 2))

def smooth_mask(v, edge, soft):
    # 1 inside groove (distance < edge), 0 outside (distance > edge+soft)
    return np.clip(1.0 - (v - edge) / soft, 0.0, 1.0)

def save_img(name, arr, w, h, colorspace):
    img = bpy.data.images.new(name, w, h, alpha=False, float_buffer=False)
    img.colorspace_settings.name = colorspace
    rgba = np.ones((h, w, 4), dtype=np.float32)
    rgba[:, :, 0] = arr[:, :, 0]
    rgba[:, :, 1] = arr[:, :, 1]
    rgba[:, :, 2] = arr[:, :, 2]
    img.pixels.foreach_set(rgba.ravel())
    path = os.path.join(TEX, name + ".png")
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)
    return path

# ---------------------------------------------------------------- textures
t = time.time()
N = 2048
TILE = 32.0
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
u = xx / N; v = yy / N           # tile = 32 m
um = u * TILE; vm = v * TILE

ROW = 4.0
nrow = 8
row = np.floor(vm / ROW).astype(int) % nrow
vloc = vm - row * ROW
off = np.where(row % 2 == 0, 0.0, 4.0)
BOUNDS = np.array([0.0, 8.0, 16.0, 24.0, 32.0])
su = (um + off) % TILE
bid = np.clip(np.searchsorted(BOUNDS, su, side='right') - 1, 0, 3)
dleft = np.minimum(su - BOUNDS[bid], BOUNDS[bid + 1] - su)
dj = np.minimum(dleft, np.minimum(vloc, ROW - vloc))
groove = smooth_mask(dj, 0.10, 0.08)
edge_hi = np.clip(1.0 - np.abs(dj - 0.22) / 0.07, 0.0, 1.0)

h_hash = ((row * 73856093) ^ (bid * 19349663)) & 0xFFFF
shade = 0.34 + 0.12 * (h_hash / 65535.0)

pitting = fbm(N, 11)
streak = value_noise(N, 96, 5, 23)
dust = fbm(N, 31)
weather = value_noise(N, 16, 16, 71)

H = 0.014 * (shade - 0.5) - 0.160 * groove + 0.034 * edge_hi
H -= 0.010 * pitting - 0.005 * streak
col = shade * (0.86 + 0.24 * weather) + 0.06 * (pitting - 0.5) - 0.08 * (dust - 0.5)
col *= (1.0 - 0.62 * groove) * (1.0 - 0.12 * streak)
col = np.clip(col, 0.0, 1.0)
base = np.dstack([col * 0.96, col, col * 1.05 + 0.012])

rough = np.clip(0.74 + 0.12 * pitting + 0.16 * groove, 0.0, 1.0)
rough_rgb = np.dstack([rough, rough, rough])

px = TILE / N
gx = np.gradient(H, axis=1) / px
gy = np.gradient(H, axis=0) / px
k = 0.28
nx = -gx * k; ny = -gy * k
ln = np.sqrt(nx * nx + ny * ny + 1.0)
nrm = np.dstack([nx / ln * 0.5 + 0.5, ny / ln * 0.5 + 0.5, 1.0 / ln * 0.5 + 0.5])

base_lin = base  # byte image already encodes sRGB; writing linear would double-darken it
p_base = save_img("T_Stone_BaseColor", base_lin, N, N, 'sRGB')
p_rough = save_img("T_Stone_Roughness", rough_rgb, N, N, 'Non-Color')
p_norm = save_img("T_Stone_Normal", nrm, N, N, 'Non-Color')
mark("textures_stone", t)

# ---------------------------------------------------------------- materials
t = time.time()
def stone_material(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    def setv(key, val):
        if key in bsdf.inputs:
            bsdf.inputs[key].default_value = val
    setv("Metallic", 0.0)
    setv("Roughness", 0.82)
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.32
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(p_base)
    tex.interpolation = 'Linear'
    tex.extension = 'REPEAT'
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    rt = nt.nodes.new("ShaderNodeTexImage")
    rt.image = bpy.data.images.load(p_rough)
    rt.image.colorspace_settings.name = 'Non-Color'
    nt.links.new(rt.outputs["Color"], bsdf.inputs["Roughness"])
    nm = nt.nodes.new("ShaderNodeTexImage")
    nm.image = bpy.data.images.load(p_norm)
    nm.image.colorspace_settings.name = 'Non-Color'
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.inputs["Strength"].default_value = 1.0
    nt.links.new(nm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])
    return m

M_STONE = stone_material("M_Stone")

M_GROUND = bpy.data.materials.new("M_Ground")
M_GROUND.use_nodes = True
gb = M_GROUND.node_tree.nodes.get("Principled BSDF")
gt = M_GROUND.node_tree.nodes.new("ShaderNodeTexImage")
gt.image = bpy.data.images.load(p_base)
gdark = M_GROUND.node_tree.nodes.new("ShaderNodeMixRGB")
gdark.blend_type = 'MULTIPLY'
gdark.inputs["Fac"].default_value = 1.0
gdark.inputs["Color2"].default_value = (0.42, 0.44, 0.40, 1.0)
M_GROUND.node_tree.links.new(gt.outputs["Color"], gdark.inputs["Color1"])
M_GROUND.node_tree.links.new(gdark.outputs["Color"], gb.inputs["Base Color"])
gb.inputs["Roughness"].default_value = 0.9
mark("materials", t)

# ---------------------------------------------------------------- geometry
t = time.time()

def recalc_normals(ob):
    b = bmesh.new()
    b.from_mesh(ob.data)
    bmesh.ops.recalc_face_normals(b, faces=b.faces)
    b.to_mesh(ob.data)
    b.free()
    ob.data.update()

Ri = 400.0
TH = 55.0
NA = 360                      # 1.0 deg per column: one continuous 360 ring
NTILES = 78                   # integer repeats around the ring -> no UV seam
Z0 = -25.0
ZTOP = 215.0

def radius_in(z):
    if z < 9: return Ri - 1.5
    if 39.0 <= z < 41.0: return Ri - 0.9       # string course 1
    if 160.0 <= z < 162.0: return Ri - 0.8     # string course 2
    if z >= 196: return Ri - 1.0               # cornice
    return Ri

def radius_out(z):
    if z < 9: return Ri + TH + 2.0
    if z < 196: return Ri + TH
    return Ri + TH + 1.0

zrows = [-25.0, 0.0, 8.999, 9.0,
         38.999, 39.0, 41.0, 41.001,
         159.999, 160.0, 162.0, 162.001,
         195.999, 196.0, 200.0, 215.0]

verts = []
faces = []
zcount = len(zrows)
for j, z in enumerate(zrows):
    for i in range(NA + 1):
        a = 2.0 * math.pi * i / NA
        ca, sa = math.cos(a), math.sin(a)
        ri, ro = radius_in(z), radius_out(z)
        verts.append((ri * ca, ri * sa, z))
        verts.append((ro * ca, ro * sa, z))

def vid(j, i, outer):
    return (j * (NA + 1) + i) * 2 + (1 if outer else 0)

for j in range(zcount - 1):
    for i in range(NA):
        faces.append((vid(j, i, False), vid(j, i + 1, False), vid(j + 1, i + 1, False), vid(j + 1, i, False)))
        faces.append((vid(j, i, True), vid(j + 1, i, True), vid(j + 1, i + 1, True), vid(j, i + 1, True)))
for i in range(NA):
    faces.append((vid(zcount - 1, i, False), vid(zcount - 1, i, True), vid(zcount - 1, i + 1, True), vid(zcount - 1, i + 1, False)))
    faces.append((vid(0, i, False), vid(0, i + 1, False), vid(0, i + 1, True), vid(0, i, True)))
# no end caps: column NA duplicates column 0, so the ring closes on itself

mesh = bpy.data.meshes.new("RingWallShell")
mesh.from_pydata(verts, [], faces)
mesh.update()
uvl = mesh.uv_layers.new(name="UVMap")
for poly in mesh.polygons:
    for li in poly.loop_indices:
        vi = mesh.loops[li].vertex_index
        x, y, z = mesh.vertices[vi].co
        i = (vi // 2) % (NA + 1)
        u = i / NA * NTILES
        n = poly.normal
        if abs(n.z) > 0.6:
            uvl.data[li].uv = (u, (math.hypot(x, y) - Ri) / TILE)
        else:
            uvl.data[li].uv = (u, z / TILE)
shell = bpy.data.objects.new("RingWall_360", mesh)
bpy.context.collection.objects.link(shell)
shell.data.materials.append(M_STONE)
recalc_normals(shell)

# bevel: wall shell only, just enough to catch light on the ledges
bpy.context.view_layer.objects.active = shell
shell.select_set(True)
mod = shell.modifiers.new("Bevel", 'BEVEL')
mod.width = 0.08
mod.segments = 2
mod.limit_method = 'ANGLE'
mod.angle_limit = math.radians(35)
bpy.ops.object.modifier_apply(modifier=mod.name)
shell.select_set(False)

# ground only: the wall is half buried, nothing else in the shot
bpy.ops.mesh.primitive_plane_add(size=12000, location=(0, 0, 0))
ground = bpy.context.object
ground.name = "Ground"
ground.data.materials.append(M_GROUND)
gm = ground.data
guv = gm.uv_layers.new(name="UVMap")
for poly in gm.polygons:
    for li in poly.loop_indices:
        co = gm.vertices[gm.loops[li].vertex_index].co
        guv.data[li].uv = (co.x / TILE, co.y / TILE)
mark("geometry", t)

# ---------------------------------------------------------------- scene / camera / light
t = time.time()
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 96
scene.cycles.use_adaptive_sampling = True
scene.cycles.adaptive_threshold = 0.02
scene.cycles.use_denoising = True
scene.cycles.max_bounces = 6
scene.render.resolution_x = 1600
scene.render.resolution_y = 900
scene.render.resolution_percentage = 100
scene.render.film_transparent = False
try:
    scene.view_settings.view_transform = 'AgX'
except Exception:
    scene.view_settings.view_transform = 'Filmic'
for _look in ('AgX - High Contrast', 'AgX - Medium High Contrast', 'Medium High Contrast', 'None'):
    try:
        scene.view_settings.look = _look
        break
    except Exception:
        continue
scene.view_settings.exposure = 0.25

def pol(r, deg, z):
    a = math.radians(deg)
    return Vector((r * math.cos(a), r * math.sin(a), z))

cam_data = bpy.data.cameras.new("Cam")
cam_data.lens = 35.0
cam_data.clip_start = 1.0
cam_data.clip_end = 20000.0
cam = bpy.data.objects.new("Cam", cam_data)
bpy.context.collection.objects.link(cam)
cam.location = Vector((0.0, -1180.0, 620.0))
target = Vector((0.0, 0.0, 40.0))
cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
scene.camera = cam

# world: cold gradient sky driven by view direction Z
world = bpy.data.worlds.new("World")
world.use_nodes = True
wnt = world.node_tree
wnt.nodes.clear()
wout = wnt.nodes.new("ShaderNodeOutputWorld")
wbg = wnt.nodes.new("ShaderNodeBackground")
wtc = wnt.nodes.new("ShaderNodeTexCoord")
wsep = wnt.nodes.new("ShaderNodeSeparateXYZ")
wmap = wnt.nodes.new("ShaderNodeMapRange")
wmap.inputs["From Min"].default_value = -0.05
wmap.inputs["From Max"].default_value = 0.80
wramp = wnt.nodes.new("ShaderNodeValToRGB")
wramp.color_ramp.elements[0].position = 0.0
wramp.color_ramp.elements[0].color = (0.42, 0.55, 0.61, 1.0)
wramp.color_ramp.elements[1].position = 1.0
wramp.color_ramp.elements[1].color = (0.030, 0.065, 0.100, 1.0)
wnt.links.new(wtc.outputs["Generated"], wsep.inputs[0])
wnt.links.new(wsep.outputs["Z"], wmap.inputs["Value"])
wnt.links.new(wmap.outputs["Result"], wramp.inputs["Fac"])
wnt.links.new(wramp.outputs["Color"], wbg.inputs["Color"])
wbg.inputs["Strength"].default_value = 0.8
wnt.links.new(wbg.outputs[0], wout.inputs["Surface"])
scene.world = world

key_data = bpy.data.lights.new("Key", 'SUN')
key_data.energy = 3.5
key_data.angle = math.radians(0.9)
key_data.color = (1.0, 0.92, 0.82)
key = bpy.data.objects.new("Key", key_data)
bpy.context.collection.objects.link(key)
key.location = pol(1600.0, -135.0, 1500.0)
key_dir = (Vector((0.0, 0.0, 80.0)) - key.location).normalized()
key.rotation_euler = key_dir.to_track_quat('-Z', 'Y').to_euler()

rim_data = bpy.data.lights.new("Rim", 'SUN')
rim_data.energy = 2.5
rim_data.angle = math.radians(1.6)
rim_data.color = (1.0, 0.90, 0.78)
rim = bpy.data.objects.new("Rim", rim_data)
bpy.context.collection.objects.link(rim)
rim.location = pol(1500.0, 105.0, 420.0)
rim_dir = (Vector((0.0, 0.0, 160.0)) - rim.location).normalized()
rim.rotation_euler = rim_dir.to_track_quat('-Z', 'Y').to_euler()

fill_data = bpy.data.lights.new("Fill", 'SUN')
fill_data.energy = 0.3
fill_data.angle = math.radians(25.0)
fill_data.color = (0.48, 0.64, 0.80)
fill_data.use_shadow = False
fill = bpy.data.objects.new("Fill", fill_data)
bpy.context.collection.objects.link(fill)
fill.location = pol(1000.0, 45.0, 700.0)
fill_dir = (Vector((0.0, 0.0, 100.0)) - fill.location).normalized()
fill.rotation_euler = fill_dir.to_track_quat('-Z', 'Y').to_euler()

# atmospheric volumes (replaces the compositor mist path)
def volume_material(name, density, color, aniso):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    pv = nt.nodes.new("ShaderNodeVolumePrincipled")
    pv.inputs["Color"].default_value = color
    pv.inputs["Density"].default_value = density
    pv.inputs["Anisotropy"].default_value = aniso
    nt.links.new(pv.outputs[0], out.inputs["Volume"])
    return m

bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, 1400.0))
haze = bpy.context.object
haze.name = "Atmo_Haze"
haze.scale = (4000.0, 4000.0, 3000.0)
haze.data.materials.append(volume_material("M_Haze", 0.00008, (0.66, 0.79, 0.85, 1.0), 0.60))

bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, 0.0, 10.0))
gndfog = bpy.context.object
gndfog.name = "Atmo_GroundFog"
gndfog.scale = (4000.0, 4000.0, 60.0)
gndfog.data.materials.append(volume_material("M_GroundFog", 0.0003, (0.60, 0.72, 0.78, 1.0), 0.45))
mark("scene_setup", t)

# ---------------------------------------------------------------- stats
deps = bpy.context.evaluated_depsgraph_get()
stats = {}
total = 0
for name, ob in (("wall_shell", shell), ("ground", ground)):
    ev = ob.evaluated_get(deps)
    me = ev.to_mesh()
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    stats[name] = {"verts": len(me.vertices), "tris": tris}
    total += tris
    ev.to_mesh_clear()
stats["total_tris_scene_geometry"] = total
stats["textures"] = {
    "stone_basecolor": "2048x2048 PNG",
    "stone_roughness": "2048x2048 PNG",
    "stone_normal": "2048x2048 PNG",
}
stats["render_setup"] = {
    "engine": "CYCLES CPU",
    "resolution": "1600x900",
    "samples": 96,
    "camera_lens_mm": cam_data.lens,
    "camera_pos": list(cam.location),
    "inner_radius_m": Ri,
    "wall_thickness_m": TH,
    "wall_arc_deg": 360.0,
    "wall_height_m": ZTOP - Z0,
    "exposed_height_m": ZTOP,
}

# ---------------------------------------------------------------- render
t = time.time()
scene.render.filepath = os.path.join(OUT, "render_hero.png")
bpy.ops.render.render(write_still=True)
mark("render", t)

# ---------------------------------------------------------------- save files
t = time.time()

# make the saved file open on a readable composition: big clip range, camera view
def setup_viewport(cam_ob):
    touched = 0
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type != 'VIEW_3D':
                continue
            for space in area.spaces:
                if space.type != 'VIEW_3D':
                    continue
                space.clip_start = 1.0
                space.clip_end = 20000.0
                sh = space.shading
                sh.type = 'MATERIAL'
                sh.use_scene_lights = True
                sh.use_scene_world = True
                if space.region_3d is not None:
                    space.region_3d.view_perspective = 'CAMERA'
                    space.region_3d.view_camera_zoom = 0.0
                touched += 1
    return touched

n_views = setup_viewport(cam)
stats["viewport_spaces"] = n_views

blend_path = os.path.join(OUT, "ring_prototype.blend")
bpy.ops.wm.save_as_mainfile(filepath=blend_path)

fbx_path = os.path.join(OUT, "ring_prototype.fbx")
try:
    bpy.ops.object.select_all(action='DESELECT')
    for ob in (shell,):
        ob.select_set(True)
    bpy.context.view_layer.objects.active = shell
    bpy.ops.export_scene.fbx(
        filepath=fbx_path, use_selection=True, apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z', axis_up='Y', object_types={'MESH'}, use_mesh_modifiers=True)
    stats["fbx"] = fbx_path
except Exception as e:
    stats["fbx_error"] = str(e)
mark("save_files", t)

stats["timings_sec"] = PHASES
stats["texture_files"] = [p_base, p_rough, p_norm]
stats["texture_bytes"] = {os.path.basename(p): os.path.getsize(p) for p in stats["texture_files"]}
stats["blend"] = blend_path
stats["render"] = scene.render.filepath
with open(os.path.join(OUT, "stats.json"), "w", encoding="utf-8") as f:
    json.dump(stats, f, indent=2, ensure_ascii=False)
print("STATS_JSON_START")
print(json.dumps(stats, indent=2, ensure_ascii=False))
print("STATS_JSON_END")
