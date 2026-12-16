r"""Render a quick preview of entry_h550w.fbx (Eevee, 3/4 aerial view)."""
import bpy
import math
import os
from mathutils import Vector

HERE = r"D:\Unity\vr_racing\Docs\Design\TrackExt"
FBX = os.path.join(HERE, "entry_h550w.fbx")
OUT = os.path.join(HERE, "entry_mesh_preview.png")

for ob in list(bpy.data.objects):
    bpy.data.objects.remove(ob, do_unlink=True)
bpy.ops.import_scene.fbx(filepath=FBX)

# 世界包围盒（Blender 轴）
pts = []
for ob in bpy.data.objects:
    if ob.type == 'MESH':
        for v in ob.data.vertices:
            pts.append(ob.matrix_world @ v.co)
import numpy as np
A = np.asarray([tuple(p) for p in pts])
lo, hi = A.min(axis=0), A.max(axis=0)
ctr = Vector(tuple((lo + hi) / 2))
span = hi - lo

sc = bpy.context.scene
sc.render.engine = 'BLENDER_EEVEE'
sc.render.resolution_x = 1700
sc.render.resolution_y = 1050
sc.render.resolution_percentage = 100
sc.render.image_settings.file_format = 'PNG'
sc.render.filepath = OUT
sc.render.film_transparent = False
sc.world.color = (0.72, 0.76, 0.80)

# 太阳光
sun_data = bpy.data.lights.new("Sun", type='SUN')
sun_data.energy = 2.3
sun_data.angle = math.radians(12)
sun = bpy.data.objects.new("Sun", sun_data)
sc.collection.objects.link(sun)
sun.location = ctr + Vector((300, -400, 700))
sun.rotation_euler = (ctr - sun.location).to_track_quat('-Z', 'Y').to_euler()

# 相机：从东南上方俯看整条螺旋
cam_data = bpy.data.cameras.new("Cam")
cam = bpy.data.objects.new("Cam", cam_data)
sc.collection.objects.link(cam)
sc.camera = cam
cam.location = ctr + Vector((float(span[0]) * 1.05, -float(span[1]) * 1.15, float(span[2]) * 1.25))
cam.rotation_euler = (Vector(ctr) - cam.location).to_track_quat('-Z', 'Y').to_euler()
cam_data.type = 'ORTHO'
cam_data.ortho_scale = float(max(span[0], span[1])) * 1.25
cam_data.clip_start = 1.0
cam_data.clip_end = 20000.0
cam_data.lens = 50

bpy.ops.render.render(write_still=True)
print("RENDERED", OUT)
