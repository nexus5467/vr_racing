r"""
验证 entry_h550w.fbx 导入后的坐标是否与 design_h550w.json 的 Unity 世界坐标重合。
Blender 顶点 (x,y,z) -> Unity (-x, z, -y)。
"""
import bpy
import json
import numpy as np
import os

HERE = r"D:\Unity\vr_racing\Docs\Design\TrackExt"
FBX = os.path.join(HERE, "entry_h550w.fbx")

for ob in list(bpy.data.objects):
    bpy.data.objects.remove(ob, do_unlink=True)
bpy.ops.import_scene.fbx(filepath=FBX)

verts = []
names = []
for ob in bpy.data.objects:
    if ob.type != 'MESH':
        continue
    names.append(ob.name)
    mw = ob.matrix_world
    for v in ob.data.vertices:
        p = mw @ v.co
        # Blender (x,y,z) -> Unity (-x, z, -y)（项目既定映射）
        verts.append((-p.x, p.z, -p.y))
A = np.asarray(verts)
d = json.load(open(os.path.join(HERE, "design_h550w.json"), encoding='utf-8'))
P = np.asarray(d['path'])

print("objects:", names)
print("FBX verts (Unity world):", len(A))
print("  x %.2f .. %.2f" % (A[:, 0].min(), A[:, 0].max()))
print("  y %.2f .. %.2f" % (A[:, 1].min(), A[:, 1].max()))
print("  z %.2f .. %.2f" % (A[:, 2].min(), A[:, 2].max()))
print("design path (Unity world):")
print("  x %.2f .. %.2f" % (P[:, 0].min(), P[:, 0].max()))
print("  y %.2f .. %.2f" % (P[:, 1].min(), P[:, 1].max()))
print("  z %.2f .. %.2f" % (P[:, 2].min(), P[:, 2].max()))

# 每个 FBX 顶点到设计中心线的最近距离（抽样）
sel = A[::37]
D = np.sqrt(((sel[:, None, :2] - P[None, :, :2]) ** 2).sum(axis=2)).min(axis=1)
print("FBX->design centerline horizontal distance: max %.2f m  mean %.2f m" % (D.max(), D.mean()))
