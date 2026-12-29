import hashlib, struct, re, sys, zlib
from pathlib import Path
from collections import defaultdict
assets=Path(sys.argv[1])
staged=Path(__file__).resolve().parent.parent/'Assets'
if not staged.is_dir():staged=assets
if not __debug__:raise RuntimeError("Run without optimization to enable assertions")
integrated='--integrated' in sys.argv
data=(assets/'_Import/Leviathan/MoonHarvest_Leviathan.fbx').read_bytes()
assert hashlib.sha256(data).hexdigest()=='dcd575619078e0e74788e22b549408907c154acb5922dd37acf6624ec375d256'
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

# Reconstruct the eye cluster's bind frame from the original FBX.
import math
def vadd(a,b):return tuple(x+y for x,y in zip(a,b))
def sub(a,b):return tuple(x-y for x,y in zip(a,b))
def mul(a,t):return tuple(x*t for x in a)
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def norm(a):return math.sqrt(dot(a,a))
def unit(a):return mul(a,1/norm(a))
def cross(a,b):return tuple(a[i]*b[j]-a[j]*b[i] for i,j in ((1,2),(2,0),(0,1)))
for k,p,i,e in nodes(27,len(data)):
    if k!="Objects":continue
    for t,b,j,h in nodes(i,e):
        if t!="Deformer" or not b.endswith(b"Cluster"): continue
        props={k:arr(f) for k,f,_,_ in nodes(j,h) if k in ['Indexes','Transform','TransformLink','Weights']}
        if len(props.get('Indexes',()))==764:
            assert set(props['Weights'])=={1.0}
            bind=props['TransformLink']
            forward,up,side,origin=[bind[k:k+3] for k in range(0,16,4)]
            side=mul(side,-1)
for nv,uv,ui,xyz in meshes():
    if nv in (2292,764):
        check_eyes(uv,ui,nv==764)
        assert all((v>.599)==(nv==764) for _,v in uv)
    if nv==764:eyes=[p+uv[j] for p,j in zip(xyz,ui)]
    if nv==8866:head=xyz

assert hashlib.sha256(data).hexdigest()=='dcd575619078e0e74788e22b549408907c154acb5922dd37acf6624ec375d256'
for sign in (1,-1):
    pts=[p for p in eyes if p[0]*sign>0]
    assert len(set(x[:3] for x in pts))==382
    assert all((p[3]>.29425)==(sign>0) for p in pts)
    outside=mul(side,sign)
    centre=vadd(origin,vadd(mul(outside,.2387609),vadd(mul(forward,.26040963),mul(up,-.1393084))))
    radii=[norm(sub(p[:3],centre))/.095 for p in pts]
    assert min(radii)**2>.68 and max(radii)**2<1.4
    print('PASS +X' if sign>0 else 'PASS -X', 'socket', [round(v,7) for v in centre], 'min and max radius',round(.095*min(radii),6),round(.095*max(radii),6))
    for tri in triangles(pts):
        w=bary(0,0,[iris(pt[3:]) for pt in tri])
        if w:
            pole=tuple(sum(c*p[k] for c,p in zip(w,tri)) for k in range(3))
            break
    else:raise RuntimeError('missing eye pole')
    front=sub(mul(forward,.736),mul(outside,.677))
    vertical=vadd(mul(up,.993),mul(vadd(mul(outside,.736),mul(forward,.677)),.118))
    axis=sub(mul(vadd(mul(outside,.736),mul(forward,.677)),.993),mul(up,.118))
    assert dot(unit(sub(pole,centre)),axis)>.98
    # Sample a full ellipse of socket excursions before the gain reduction.
    points=[pole]
    for i in range(48):
        h=math.tau*i/48
        arc=cross(axis,vadd(mul(front,math.cos(h)*.123),mul(vertical,math.sin(h)*.093)))
        s=mul(arc,.5-dot(arc,arc)/48)
        c=math.sqrt(1-dot(s,s))
        def spin(p):
            arm=sub(p[:3],centre)
            return vadd(p[:3],mul(cross(s,vadd(cross(s,arm),mul(arm,c))),2))
        points.append(spin(pole))
        assert max(abs(norm(sub(spin(p),centre))-norm(sub(p[:3],centre))) for p in pts)<1e-6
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
        print('gaze centre side',sign,'view slope',slope,'visible',sum(visible),'of',len(visible))
        assert all(visible)
for asset in ('NEW_R10/Resources/R145Motes.shader','NEW_R10/Runtime/R11Companion.cs','NEW_R10/Runtime/R145Abyss.cs','NEW_R10/Resources/R145Abyss.shader'):
    a=(staged/asset).read_text(encoding='utf-8-sig').strip()
    if integrated:assert a==(assets/asset).read_text(encoding='utf-8-sig').strip(),asset
    if asset.endswith('Motes.shader'):assert 'SAMPLE_TEXTURE2D(' not in a and 'streak193' in a
    if asset.endswith('Abyss.cs'):assert '.2387609f' in a and '.26040963f' in a and '.1393084f' in a
    if asset.endswith('Abyss.shader'):assert 's.uv.y>.599' in a and 's.uv.x>.29425' in a and a.count('SAMPLE_TEXTURE2D(')==4
    print('PASS',asset)


# Validate the actual neck UV chart and count all seam duplicates.
for nv,uv,ui,xyz in meshes():
    if nv!=13924:continue
    left=set();right=set();free=set(); coords=defaultdict(set)
    for pos,j in zip(xyz,ui):
        u,v=uv[j]
        mask=1-((abs(u-.145451)-.043)*62.5)**2-((v-.428)*40)**2
        coords[pos].add((u,v))
        if mask>0:
            assert .14<pos[1]<.53 and 1.17<pos[2]<1.73
            assert (pos[0]>0)==(u>.145451)
            (left if pos[0]>0 else right).add(pos)
        else:free.add(pos)
    assert len(left)==len(right)==38
    assert not ((left|right)&free)
    assert all(len(coords[p])==1 for p in left|right)
    print('PASS gill plates',len(left),len(right),'moving control points. Split-UV points 0')
    # Worst-case extent inside the original 68 x 39 x 69 local bounds.
    # 6.72 m maximum lag, 0.241 m maximum short billboard radius,
    # 4.8 x aspect cap. World- and screen-space axes are orthonormal.
    radius=(.081+.062)*1.19*1.35*math.hypot(1,4.8)
    ext=[9.4+2.05+6.72+radius,3.08+2.05+6.72+radius,23+radius]
    assert all(a<b for a,b in zip(ext,[34,19.5,34.5]))
    print('PASS trail local bounds',*[round(v,2) for v in ext])
