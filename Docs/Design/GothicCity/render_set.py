import bpy

sc = bpy.context.scene
sc.render.resolution_x, sc.render.resolution_y = 1280, 720
sc.render.image_settings.file_format = 'PNG'
OUT = "D:/Unity/vr_racing/Docs/Design/GothicCity/"
for name, tag in (("VIEW_01_正立面", "cath_VIEW_01_正立面"),
                  ("VIEW_02_三分之四", "cath_VIEW_02_三分之四"),
                  ("VIEW_03_侧立面", "cath_VIEW_03_侧立面"),
                  ("VIEW_05_鸟瞰", "cath_VIEW_05_鸟瞰"),
                  ("VIEW_07_高塔全景", "cath_VIEW_07_高塔全景")):
    sc.camera = bpy.data.objects[name]
    sc.render.filepath = OUT + tag + ".png"
    bpy.ops.render.render(write_still=True)
    print("SHOT", tag)
