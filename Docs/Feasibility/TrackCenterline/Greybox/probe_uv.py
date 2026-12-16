import bpy, math, json

print("=== OBJECTS ===")
for ob in bpy.data.objects:
    if ob.type != 'MESH':
        print(f"{ob.name:28s} type={ob.type}")
        continue
    me = ob.data
    print(f"{ob.name:28s} verts={len(me.vertices):6d} polys={len(me.polygons):6d} "
          f"uv_layers={[l.name for l in me.uv_layers]} mats={[m.name if m else None for m in me.materials]}")

print("\n=== ROAD_DECK PROBE ===")
ob = bpy.data.objects.get("Road_Deck")
if ob:
    me = ob.data
    print("verts", len(me.vertices), "div4", len(me.vertices) / 4.0)
    for i in range(8):
        v = me.vertices[i].co
        print(f"  v{i}: ({v.x:.3f}, {v.y:.3f}, {v.z:.3f})")
    print("  first polys:")
    for p in list(me.polygons)[:8]:
        print("   poly", p.index, "verts", list(p.vertices), "normal", tuple(round(x, 2) for x in p.normal))
