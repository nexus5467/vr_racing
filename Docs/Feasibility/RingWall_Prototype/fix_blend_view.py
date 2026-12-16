"""修 blend 的视口可见性：隐藏云海盒与远景幽灵物体，放大裁剪距离，视角对准主环。

用法：
    blender -b winding_rings.blend --python fix_blend_view.py
"""
import bpy, math

# 只在视口隐藏（眼睛图标），渲染仍然保留 —— 这是关键，
# hide_viewport 会连渲染一起关掉，hide_set 只关视图层。
VIEWPORT_HIDE = {"Atmo_Haze", "SunDisc", "SunHalo"}
CLIP_END = 40000.0
CLIP_START = 0.5
REFRAME_LOC = (30.0, 760.0, 320.0)
REFRAME_DIST = 2100.0

for name in VIEWPORT_HIDE:
    ob = bpy.data.objects.get(name)
    if ob:
        ob.hide_set(True)
        print(f"HIDE {name}")

n_sp = 0
for scr in bpy.data.screens:
    for area in scr.areas:
        if area.type != 'VIEW_3D':
            continue
        for sp in area.spaces:
            if sp.type != 'VIEW_3D':
                continue
            sp.clip_start = CLIP_START
            sp.clip_end = CLIP_END
            r3d = sp.region_3d
            if r3d:
                r3d.view_perspective = 'PERSP'
                r3d.view_location = REFRAME_LOC
                r3d.view_distance = REFRAME_DIST
            n_sp += 1
print("SPACES_PATCHED", n_sp)

# 渲染设置沿用原样；只确保相机裁剪够远（不影响画面，只影响远近裁切）
cam = bpy.context.scene.camera
if cam and cam.data:
    cam.data.clip_start = 0.5
    cam.data.clip_end = 40000.0

bpy.ops.wm.save_mainfile()
print("SAVED")
