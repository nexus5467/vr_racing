"""核对 FBX、隧道网格、材质和 R14.48 代码所依据的数据。Python 3 标准库，传入 Assets 路径。"""
import struct, re, sys, zlib
from pathlib import Path
from collections import defaultdict
assets=Path(sys.argv[1])
staged=Path(__file__).resolve().parent.parent/'Assets'
if not staged.is_dir():staged=assets
data=(assets/'_Import/Leviathan/MoonHarvest_Leviathan.fbx').read_bytes()
assert data[:18]==b'Kaydara FBX Binary' and struct.unpack_from('<I',data,23)[0]==7400
def nodes(start,end):
    while start+13<end:
        off,_,size,n=struct.unpack_from('<IIIB',data,start)
        if not off: break
        key=data[start+13:start+13+n].decode()
        i=start+13+n
        yield key,data[i:i+size],i+size,off
        start=off
def arr(b):
    n,compressed,_=struct.unpack_from('<III',b,1)
    return struct.unpack('<'+str(n)+chr(b[0]),zlib.decompress(b[13:]) if compressed else b[13:])
def meshes():
    for k,b,i,e in nodes(27,len(data)):
        if k!='Objects':continue
        for k,b,i,e in nodes(i,e):
            if k!='Geometry' or not b.endswith(b'Mesh'):continue
            uv=ui=vcount=None
            for k,b,j,h in nodes(i,e):
                if k=='Vertices':vcount=len(arr(b))//3
                if k=='LayerElementUV':
                    for k,b,_,_ in nodes(j,h):
                        if k=='UV':
                            points=arr(b)
                            uv=list(zip(points[::2],points[1::2]))
                        if k=='UVIndex':ui=arr(b)
            yield vcount,uv,ui

def check_head(uv,ui,expected_count):
    # Use connected UV islands, independent of the shader thresholds.
    parent=list(range(len(uv)))
    def root(k):
        while k!=parent[k]:k=parent[k]
        return k
    for j in range(0,len(ui),4):
        quad=ui[j:j+4]
        for k in quad[1:]:parent[root(k)]=root(quad[0])
    islands=defaultdict(list)
    for idx in ui:islands[root(idx)].append(uv[idx])
    teeth=0
    selected=0
    for points in islands.values():
        matches=sum((u<.28 and v<.806) or (.488<u<.628 and v<.65) or (.523<u<.595 and v<.691) for u,v in points)
        # The sixteen small islands have 204 to 876 face corners.
        assert matches==(len(points) if len(points)<1000 else 0)
        teeth+=matches>0
        selected+=matches
    assert teeth==expected_count
    print('PASS tooth islands',teeth,'selected/total corners',selected,len(ui))
def check_eyes(uv,ui,big):
    for offset in range(0,len(ui),1560):
        r=[((abs(uv[j][0]-.29425)-.03046)*88)**2+((uv[j][1]-.66937)*79)**2 for j in ui[offset:offset+1560]]
        assert (min(r)<.074 and max(r)>.91) if big else min(r)>1.37
        print('PASS eye', 'main' if big else 'satellite',offset//1560,'min(rr)',round(min(r),5))

sizes=[]
for nv,uv,ui in meshes():
    sizes.append(nv)
    if nv in (1928,8866):check_head(uv,ui,6 if nv==1928 else 10)
    if nv in (2292,764):check_eyes(uv,ui,nv==764)
assert sorted(sizes)==[764,1928,2292,8866,13924]
ocean=assets/'_Game/Environment/OceanTunnel'
for name in ('ArchRibs','GlassCanopy','CaveTunnel'):
    mesh=(ocean/'Meshes'/('Ocean_'+name+'.asset')).read_text(encoding='utf8')
    nv=int(re.search(r'm_VertexCount: (\d+)',mesh).group(1))
    buf=bytes.fromhex(re.search(r'_typelessdata: (\w+)',mesh).group(1))
    assert len(buf)==nv*32
    pts=list(struct.iter_unpack('<8f',buf))
    if name=='CaveTunnel':
        assert all(-7870<x<-7545 and y<-46 and -805<z<-595 for x,y,z,*_ in pts)
    else:
        divisions=12 if name=='GlassCanopy' else 36
        arc={round(v[6]*divisions) for v in pts}
        assert arc==set(range(divisions+1))
        assert all(abs(v[6]*divisions-round(v[6]*divisions))<.00001 for v in pts)
    print('PASS',name,nv,'vertices')
stone=(ocean/'Materials'/'M_OceanCaveRock.mat').read_text(encoding='utf8')
assert all(('- '+key) in stone for key in ('_NORMALMAP','_SPECULARHIGHLIGHTS_OFF','_ENVIRONMENTREFLECTIONS_OFF','_Smoothness: 0.11'))
assert '_R186Frame: 1' in (ocean/'Materials'/'M_OceanArchRib.mat').read_text(encoding='utf8')
assert 'M_OceanCaveRock' in (assets/'NEW_R10/Runtime/R160Scatter.cs').read_text(encoding='utf8')
print('PASS material references and keywords')
for file in ['NEW_R10/Resources/R145Abyss','NEW_R10/Resources/R160Solid','_Game/Environment/OceanTunnel/Shaders/OceanTunnelGlass','_Game/Environment/OceanTunnel/Shaders/OceanSeabedCaustics']:
    f=Path(file+'.shader')
    shader=(staged/f).read_text(encoding='utf8')
    assert '#pragma multi_compile_instancing' in shader
    assert shader.count('HLSLPROGRAM')==1 and shader.count('ENDHLSL')==1
    if f.stem=='R160Solid':assert 'LitPassFragment' in shader and 'SAMPLE_TEXTURE2D_GRAD' in shader
    else:
        assert 'UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO' in shader
        assert 'UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX' in shader
    print('PASS stereo entry points',f.name,'integrated', (assets/f).read_text(encoding='utf8')==shader)
