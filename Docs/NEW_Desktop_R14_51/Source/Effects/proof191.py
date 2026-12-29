import hashlib, struct, re, sys, zlib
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
data=(assets/'_Import/Leviathan/MoonHarvest_Leviathan.fbx').read_bytes()
assert hashlib.sha256(data).hexdigest()=='dcd575619078e0e74788e22b549408907c154acb5922dd37acf6624ec375d256'
if integrated:
    for asset in ('NEW_R10/Runtime/R11Companion.cs','NEW_R10/Runtime/R145Abyss.cs',
                  'NEW_R10/Resources/R145Abyss.shader','_Game/Environment/OceanTunnel/Shaders/OceanGodRay.shader'):
        a=(assets/asset).read_text(encoding='utf-8-sig').strip()
        if staged!=assets: assert a==(staged/asset).read_text(encoding='utf-8-sig').strip(),asset
        assert any(token in a for token in ['EscortResponse','_Response191','_R145Scatter']),asset
        print('PASS '+('candidate matches installed' if staged!=assets else 'installed source')+' '+asset)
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
    # Intersect a disc-space pupil and 24 boundary positions with the real
    # eye UV triangles. Cast from these points to the side and obliquely
    # forward, testing for occlusion by every upper-head triangle.
    for sign in (1,-1):
        import math
        gaze=[(0.,0.)]+[(math.cos(theta*math.pi/12),math.sin(theta*math.pi/12)) for theta in range(24)]
        targets=[(-.224*f+.072*d,.067*f+.152*d) for f,d in gaze]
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
            assert all(visible),(sign,slope,visible)
            print('PASS gaze centre side',sign,'view slope',slope,'visible',sum(visible),'of',len(visible))

assert '-.224*gaze.x+.072*gaze.y,.067*gaze.x+.152*gaze.y' in film
for nv,uv,ui,xyz in meshes():
    if nv in (2292,764):check_eyes(uv,ui,nv==764)
    if nv==764:eyes=[p+uv[j] for p,j in zip(xyz,ui)]
    if nv==8866:head=xyz
check_brow(eyes,head)
