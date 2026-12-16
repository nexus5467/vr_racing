"""只重导修正坐标的桥 FBX（不渲染、不覆盖效果图）。
修正 U() 后：Unity(x,y,z)->Blender(-x,-z,y)，导入 Unity 还原到正确世界坐标。
"""
import os, sys
import bpy
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import build_bridge_mesh as B

def main():
    B.fresh()
    m_deck = B.mat("M_Deck", (0.78, 0.80, 0.84), rough=.72)
    m_body = B.mat("M_Body", (0.66, 0.69, 0.74), rough=.8)
    m_wall = B.mat("M_Wall", (0.84, 0.85, 0.88), rough=.65)
    m_white = B.mat("M_White", (0.86, 0.87, 0.88), rough=.6)
    m_cable = B.mat("M_Cable", (0.72, 0.75, 0.80), rough=.5, metal=.2)
    g = B.Geo()
    B.build_road(g, m_deck, m_body, m_wall)
    B.build_towers(g, m_white)
    B.build_cables(g, m_cable)
    B.build_piers(g, m_white)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in bpy.data.objects:
        if ob.name.startswith("Bridge_"):
            ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(HERE, "bridge_preview.fbx"), use_selection=True,
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             apply_unit_scale=True, global_scale=1.0)
    # 打印导入后应有的 Unity bounds 中心（=设计 path 中心）
    import json
    d = json.load(open(os.path.join(HERE, "design_bridge.json"), encoding="utf-8"))
    P = d["path"]
    cx = sum(p[0] for p in P) / len(P); cz = sum(p[2] for p in P) / len(P)
    print("EXPORT_OK expect_unity_center x=%.1f z=%.1f" % (cx, cz))

if __name__ == "__main__":
    main()
