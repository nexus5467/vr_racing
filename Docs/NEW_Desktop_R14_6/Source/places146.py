"""Append R14.6 tiles to R14.5 R10Places.bytes. Run from this directory."""
from pathlib import Path
from io import BytesIO
import math,sys
import city146,karst146,crown146,upland146
from outdoor import Mesh,stats

bins = {}
def group(kind,p):
    pitch = {5:96,6:170,7:170,8:270}[kind]
    tile = bins.setdefault((kind,math.floor(p[0]/pitch),math.floor(p[2]/pitch)),[])
    if not tile or len(tile[-1].vertices)>54000:
        tile.append(Mesh())
    return tile[-1]

city146.build(group)
crown146.build(group)
karst146.build(group)
upland146.build(group)
raw = Path(sys.argv[1]).read_bytes()
out = BytesIO()
for (kind,x,z),blocks in sorted(bins.items()):
    for g in blocks:
        if g.vertices:
            g.save(out,kind)
            stats['tiles '+str(kind)]+=1
            stats['tris '+str(kind)]+=len(g.triangles)
print(len(raw), out.tell(),dict(stats))
Path(sys.argv[2]).write_bytes(raw+out.getvalue())
