"""核对 FBX、隧道网格、材质和 R14.50 代码所依据的数据。Python 3 标准库，传入 Assets 路径。"""
import struct, re, sys, zlib
from pathlib import Path
from collections import defaultdict
assets=Path(sys.argv[1])
staged=Path(__file__).resolve().parent.parent/'Assets'
if not staged.is_dir():staged=assets
if not __debug__:raise RuntimeError("Run without optimization to enable assertions")
integrated='--integrated' in sys.argv
film=(staged/'NEW_R10/Resources/R145Abyss.shader').read_text(encoding='utf8')
assert 'abs(i.uv.x-.29425)-.03305,i.uv.y-.66770' in film
assert 'q.x+.38*q.y,q.y-.38*q.x)*float2(149,174)' in film
assert 'tooth188=(lower || upper)?1:-max(roof,floorMask)' in film
assert film.count('SAMPLE_TEXTURE2D(')==4
assert 'if(_Lens186<.5 && _Water145.w<.5 && _Forward145.w>.001)' in film
data=(staged/'_Import/Leviathan/MoonHarvest_Leviathan.fbx').read_bytes()
if integrated: assert data==(assets/'_Import/Leviathan/MoonHarvest_Leviathan.fbx').read_bytes()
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
                if k=='Vertices':
                    xyz=list(zip(*[iter(arr(b))]*3))
                    vcount=len(xyz)
                if k=='PolygonVertexIndex':
                    vi=[x if x>=0 else ~x for x in arr(b)]
                if k=='LayerElementUV':
                    for k,b,_,_ in nodes(j,h):
                        if k=='UV':
                            points=arr(b)
                            uv=list(zip(points[::2],points[1::2]))
                        if k=='UVIndex':ui=arr(b)
            assert len(ui)==len(vi) and len(ui)%4==0
            yield vcount,uv,ui,[xyz[idx] for idx in vi]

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
    masked=0
    deep=0
    for points in islands.values():
        matches=sum((u<.28 and v<.806) or (.488<u<.628 and v<.65) or (.523<u<.595 and v<.691) for u,v in points)
        # The sixteen small islands have 204 to 876 face corners.
        assert matches==(len(points) if len(points)<1000 else 0)
        if not matches:
            count=sum((.30<u<.628 and .645<v<.7935 and abs(u-.466)<.066) or
                      (u<.28 and v>.809 and abs(u-.149)>.043) for u,v in points)
            shaded=sum((.30<u<.628 and .693<v<.7935 and abs(u-.466)<.043) or
                       (u<.28 and v>.856 and abs(u-.149)>.085) for u,v in points)
            assert (count>0)==(len(points) in (6288,7608)), (len(points),count)
            masked+=count
            deep+=shaded
        teeth+=matches>0
        selected+=matches
    assert teeth==expected_count and deep>100
    print('PASS palate/jaw mask corners',masked,'full weight',deep)
    print('PASS tooth islands',teeth,'selected/total corners',selected,len(ui))
def iris(uv):
    x=abs(uv[0]-.29425)-.03305
    y=uv[1]-.66770
    return (x+.38*y)*149,(y-.38*x)*174

def check_eyes(uv,ui,big):
    for offset in range(0,len(ui),1560):
        r=[sum(q*q for q in iris(uv[j])) for j in ui[offset:offset+1560]]
        assert (min(r)<.19 and max(r)>.995) if big else min(r)>1.58
        print('PASS eye', 'main' if big else 'satellite',offset//1560,'min(rr)',round(min(r),5))

def triangles(vertices):
    for k in range(0,len(vertices),4):
        a,b,c,d=vertices[k:k+4]
        yield a,b,c
        yield a,c,d

def bary(x,y,tri):
    (x0,y0),(x1,y1),(x2,y2)=tri
    a,b,c,d=x1-x0,x2-x0,y1-y0,y2-y0
    det=a*d-b*c
    if abs(det)<1e-11:return None
    u=((x-x0)*d-(y-y0)*b)/det
    v=((y-y0)*a-(x-x0)*c)/det
    return (1-u-v,u,v) if min(u,v,1-u-v)>=-1e-6 else None

def check_brow(eyes,head):
    # Intersect a disc-space pupil and its four extremities with the real
    # eye UV triangles. Cast from these points to the side and obliquely
    # forward, testing for occlusion by every upper-head triangle.
    for sign in (1,-1):
        targets=[(0,0),(.20,0),(-.20,0),(0,.26),(0,-.26),
                 (.128,.14),(.328,.14),(-.072,.14),(.128,.05),(.128,.23)]
        points=[]
        for a,b in targets:
            for tri in triangles(eyes):
                if tri[0][0]*sign<0:continue
                w=bary(a,b,[iris(pt[3:]) for pt in tri])
                if w:
                    points.append(tuple(sum(c*p[k] for c,p in zip(w,tri)) for k in range(3)))
                    break
        assert len(points)==len(targets)
        for slope in (0,.55,1.1):
            def project(pt):
                x,y,z=pt
                return z-slope*x*sign,y
            visible=[True]*len(points)
            for tri in triangles(head):
                if max(v[0]*sign for v in tri)<.21 or min(v[1] for v in tri)>.58 or max(v[1] for v in tri)<.45:continue
                flat=[project(v) for v in tri]
                for k,pt in enumerate(points):
                    w=bary(*project(pt),flat)
                    if w and (sum(c*v[0] for c,v in zip(w,tri))-pt[0])*sign>0:
                        visible[k]=False
            assert visible[0] and sum(visible[:5])>=4 and all(visible[5:]),(sign,slope,visible)
            print('PASS pupil side',sign,'view slope',slope,'visible',sum(visible[:5]),'of 5 glints',sum(visible[5:]),'of 5')

sizes=[]
for nv,uv,ui,xyz in meshes():
    sizes.append(nv)
    if nv in (1928,8866):check_head(uv,ui,6 if nv==1928 else 10)
    if nv in (2292,764):check_eyes(uv,ui,nv==764)
    if nv==764:eyes=[p+uv[j] for p,j in zip(xyz,ui)]
    if nv==8866:head=xyz
assert sorted(sizes)==[764,1928,2292,8866,13924]
check_brow(eyes,head)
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
    shader=((staged/f) if (staged/f).exists() else (assets/f)).read_text(encoding='utf8')
    assert '#pragma multi_compile_instancing' in shader
    assert shader.count('HLSLPROGRAM')==1 and shader.count('ENDHLSL')==1
    if f.stem=='R160Solid':assert 'LitPassFragment' in shader and 'SAMPLE_TEXTURE2D_GRAD' in shader
    else:
        assert 'UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO' in shader
        assert 'UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX' in shader
    same=(assets/f).read_text(encoding='utf8')==shader
    if integrated: assert same,f.name
    print('PASS stereo entry points',f.name,'integrated',same)
