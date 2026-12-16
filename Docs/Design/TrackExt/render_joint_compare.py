r"""渲染 v1 / v2 接入段局部对比（同一机位）。Blender -b --python 运行。"""
import bpy
import math
import os
from mathutils import Vector

HERE = r"D:\Unity\vr_racing\Docs\Design\TrackExt"

# PORT_A 世界坐标 -> Blender: (-X, -Z, Y) = (302.939, 34.571, 51.536)
JOINT = Vector((302.939, 34.571, 51.536))
# 机位：从西南上方看接入点，能看到最后 ~300 m
CAM_OFF = Vector((-95.0, -150.0, 115.0))
ORTHO = 230.0


def setup_scene():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x = 1500
    sc.render.resolution_y = 1000
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = 'PNG'
    sc.render.film_transparent = False
    sc.world.color = (0.55, 0.60, 0.65)
    sun_data = bpy.data.lights.new("Sun", type='SUN')
    sun_data.energy = 2.6
    sun_data.angle = math.radians(10)
    sun = bpy.data.objects.new("Sun", sun_data)
    sc.collection.objects.link(sun)
    sun.location = JOINT + Vector((200, -300, 500))
    sun.rotation_euler = (JOINT - sun.location).to_track_quat('-Z', 'Y').to_euler()
    cam_data = bpy.data.cameras.new("Cam")
    cam = bpy.data.objects.new("Cam", cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.location = JOINT + CAM_OFF
    cam.rotation_euler = (JOINT - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = ORTHO
    cam_data.clip_start = 1.0
    cam_data.clip_end = 10000.0


def render(fbx, out):
    setup_scene()
    bpy.ops.import_scene.fbx(filepath=fbx)
    # 统一材质：灰白便于看形变
    for ob in bpy.data.objects:
        if ob.type != 'MESH':
            continue
        mat = bpy.data.materials.new("PreviewGray")
        mat.diffuse_color = (0.62, 0.64, 0.66, 1.0)
        mat.use_nodes = True
        bsdf = next((nd for nd in mat.node_tree.nodes if nd.type == 'BSDF_PRINCIPLED'), None)
        if bsdf:
            bsdf.inputs["Base Color"].default_value = (0.62, 0.64, 0.66, 1.0)
            bsdf.inputs["Roughness"].default_value = 0.85
        ob.data.materials.clear()
        ob.data.materials.append(mat)
    bpy.context.scene.render.filepath = out
    bpy.ops.render.render(write_still=True)
    print("RENDERED", out)


render(os.path.join(HERE, "entry_h550w.fbx"), os.path.join(HERE, "joint_v1.png"))
render(os.path.join(HERE, "entry_h550w_v2.fbx"), os.path.join(HERE, "joint_v2.png"))
