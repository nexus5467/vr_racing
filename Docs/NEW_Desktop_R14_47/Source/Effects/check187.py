"""Check delivered pressure frames, shading budget and jaw bindings without launching the engine."""
import re,sys,math,struct,json,collections
from pathlib import Path
base=Path(sys.argv[1])
overlay=Path(sys.argv[2]) if len(sys.argv)>2 else base
def read(k):return (overlay/k).read_text('utf-8-sig')
mesh=read('_Game/Environment/OceanTunnel/Meshes/Ocean_ArchRibs.asset')
def number(k):return int(re.search(k+r': (\d+)',mesh)[1])
def vector(k):
    pairs=re.findall(k+r': \{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}',mesh)
    pairs=[p for p in pairs if p[0]!="NaN"]
    assert len(pairs)==2 and pairs[0]==pairs[1]
    return list(map(float,pairs[0]))
def triples(pattern,fmt):
    buf=bytes.fromhex(re.search(pattern,mesh)[1])
    return list(struct.iter_unpack(fmt,buf))
v=triples(r'_typelessdata: ([0-9a-f]{256,})','<8f')
t=triples(r'm_IndexBuffer: ([0-9a-f]+)','<3H')
assert len(v)==number('vertexCount')==number('m_VertexCount')==151*37*8
assert len(t)*3==number('indexCount') and number('m_IndexFormat')==0
assert len(v)*32==number('m_DataSize')
assert 'offset: 24\n      format: 0\n      dimension: 2' in mesh
ctr=vector('m_Center');ext=vector('m_Extent')
for j,q in enumerate(v):
    assert all(map(math.isfinite,q))
    assert max(abs(q[k]-ctr[k])-ext[k] for k in range(3))<=0
    assert abs(math.hypot(*q[3:6])-1)<1e-5
    assert abs(q[6]-((j//8)%37)/36)<1e-6 and q[7] in (0,1)
def sub(a,b):return tuple(a[j]-b[j] for j in range(3))
def cross(a,b):
    x,y,z=a;u,w,r=b
    return (y*r-z*w,z*u-x*r,x*w-y*u)
def dot(a,b):return sum(u*v for u,v in zip(a,b))
minimum=1
edges=collections.Counter()
for ids in t:
    a,b,c=[v[j] for j in ids]
    assert len(set(j//296 for j in ids))==1
    normal=cross(sub(b,a),sub(c,a))
    length=math.hypot(*normal)
    assert length>.02
    minimum=min(minimum,min(dot(normal,v[j][3:6])/length for j in ids))
    for i,j in zip(ids,ids[1:]+ids[:1]):edges[i,j]+=1
assert minimum>.65 and max(edges.values())==1
open_edges=[(i,j) for i,j in edges if not edges[j,i]]
assert len(open_edges)==2*8*151
assert all((i//8)%37==(j//8)%37 and (i//8)%37 in [0,36] for i,j in open_edges)
fbx=base/'_Import/Leviathan/MoonHarvest_Leviathan.fbx'
models={i.decode('ascii') for i in re.findall(rb'([a-zA-Z0-9_.: -]+)\x00\x01Model',fbx.read_bytes())}
names=['chest','hips','jaw_top','Head_top_low','Head_bottom_low','Eyes_big_low','Eyes_small_low']
assert set(names)<=models
script=read('NEW_R10/Runtime/R145Abyss.cs')
assert all(s in script for s in ('"chest"','"hips"','"jaw_top"','hinges[6].Set(jaw)','hinges[7].Set(eco?0','hinges[8].Set(eco?0','foreach(var film in masks.Values)if(film)Object.Destroy(film)'))
shader=read('NEW_R10/Resources/R145Abyss.shader')
assert shader.count('SAMPLE_TEXTURE2D(')==4 and shader.count('HLSLPROGRAM')==1
def jaw(t,companion,eco):
    beat=t*(1.43 if companion else 1.07)+companion*1.25
    breathe=.5+.5*math.sin(beat*.78+.35)
    return (.74 if eco else 1)*(.16+1.62*breathe*breathe)
cases=[]
for hz in [60,72,90,120,144]:
    for comp in [0,1]:
        for eco in [0,1]:
            poly=[jaw(i/hz,comp,eco) for i in range(20*hz)]
            assert min(poly)>=.118 and max(poly)<=1.781
            cases.append(max(abs(a-b)*hz for a,b in zip(poly,poly[1:])))
print(json.dumps(dict(arches=151,segments=36,vertices=len(v),triangles=len(t),min_dot=round(minimum,5),bad_winding=0,open_foot_edges=len(open_edges),jaw_cases=len(cases),jaw_rate_constant_envelope_deg_s=round(max(cases),5),anatomy=names),indent=2))
