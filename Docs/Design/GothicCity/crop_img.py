# -*- coding: utf-8 -*-
"""crop a region of an image and upscale it (nearest) so it can be studied closely"""
import bpy, sys, numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
src, dst = argv[0], argv[1]
x0, x1, y0, y1, scale = [int(v) for v in argv[2:7]]

img = bpy.data.images.load(src)
img.colorspace_settings.name = 'Non-Color'
w, h = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
px = px[::-1]                       # top-down
y1 = min(y1, h)
x1 = min(x1, w)
crop = px[y0:y1, x0:x1]
if scale > 1:
    crop = np.repeat(np.repeat(crop, scale, axis=0), scale, axis=1)
h2, w2 = crop.shape[:2]
out = bpy.data.images.new("crop", w2, h2, alpha=True)
out.colorspace_settings.name = 'Non-Color'
out.pixels = crop[::-1].ravel().tolist()
out.filepath_raw = dst
out.file_format = 'PNG'
out.save()
print("SAVED", dst, w2, h2)
