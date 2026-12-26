"""Check original mesh signatures, opened segments, surface profiles and recorded test data.
Run: python audit.py PATH_TO_PROJECT/Assets. Python 3.10+, NumPy. Read-only.
"""
from pathlib import Path
import csv,hashlib,json,re,sys,zlib
import numpy as np
src=Path(sys.argv[1]);here=Path(__file__).resolve().parent
geo=src/'NEW_R06/Geometry'
code=(src/'NEW_R10/Runtime/R161Isles.cs').read_text('utf-8-sig')
def mesh(name):
    text=(geo/(name+'.asset')).read_text('utf-8-sig')
    assert 'm_IsReadable: 1' in text
    raw=bytes.fromhex(re.search('_typelessdata: ([0-9a-fA-F]+)',text)[1])
    v=np.frombuffer(raw,'<f4').reshape(-1,6)[:,:3]
    idx=bytes.fromhex(re.search('m_IndexBuffer: ([0-9a-fA-F]+)',text)[1])
    f=np.frombuffer(idx,'<i4' if 'm_IndexFormat: 1' in text else '<u2').reshape(-1,3)
    counts=[int(x)//3 for x in re.findall(r'indexCount: (\d+)',text)]
    assert sum(counts)==len(f)
    return v,f,np.repeat(np.arange(len(counts)),counts)
def field(name):
    return np.float32(re.search(r'\b'+name+r'=(-?[\d.]+)f',code)[1])
def centre(z):
    t=np.clip((2945-z)/90,0,1)
    return field('CentreX')-t**3*(.212759+t*(7.298288-2.861115*t))
def ease(a,b,z):
    t=np.clip((z-a)/(b-a),0,1)
    return t*t*(3-2*t)
start,split,l,z1,merge,end=map(field,['StartZ','SplitZ','LipZ','LandZ','MergeZ','EndZ'])
openZ,fork,join,close=map(field,['Open','Fork','Join','Close'])
lo,hi=map(field,['BypassStart','BypassEnd'])
assert tuple((start,split,l,z1,merge,end))==(2855,3050,3082,3096,3130,3320)
result={}
v,f,_=mesh('Road')
assert len(v)==13508
span=v[(v[:,2]>2901)&(v[:,2]<=close+.01)]
assert np.all(span[:,1]==126)
for name,n in [('Barriers',81056),('Markings',37692),('FinishFins',3528),('Ribs_Pylons',41328)]:
    verts,idx,section=mesh(name)
    assert len(verts)==n
    c=verts[idx].mean(axis=1);x,y,z=c.T
    gates=((z>openZ)&(z<fork))|((z>join)&(z<close))
    mask=gates
    if name=='Markings':mask=gates&(abs(x-centre(z))>8)
    elif name=='FinishFins':mask=((z>2960)&(z<3005))|((z>3175)&(z<3278))
    elif name=='Ribs_Pylons':mask=gates&(section==2)
    else:
        assert np.all(np.bincount(section[mask])==304)
        assert not np.any(((z>2905)&(z<fork)|(z>join)&(z<3275))&~mask)
    result[name+'_cut_triangles']=int(mask.sum())
    assert mask.any()
assert 'part.collider.sharedMesh=part.clone' in code
assert 'if(solid)obj.AddComponent<MeshCollider>().sharedMesh=mesh' in code
assert 'Road_R161_Support' in code and 'Road_R161_Bridge' in code
def rise(z):
    t=(z-l)/(z1-l)
    d=field('LandY')-field('LipY')
    span=field('LipY')-126+d*t*t*(3-2*t)+(z1-l)*t*(1-t)*(.086*(1-t)+.055*t)
    return np.select([z<=3026,z<=l,z<z1,z<3126,z<3137.2],[0,(z-3026)**2*.086/112,span,1.958-.055*(z-z1),(3137.2-z)**2*.055/22.4],0.)
def lanes(z):
    off=field('Offset')*(ease(start,split,z)-ease(merge,end,z))
    left=6*(ease(fork,split,z)-ease(merge,join,z))
    return off,left,rise(z)
grid=np.arange(2855,3320.001,.025)
off,left,right=lanes(grid)
assert abs(off.max()-23)<1e-6 and abs(left.max()-6)<1e-6
assert np.allclose(rise(np.array([lo,l,z1,hi],float)),[0,2.408,1.958,0],atol=.00002)
assert np.allclose(lanes(np.array([start,end],float)),0)
assert np.allclose(lanes(np.array([l,z1,3126],float))[0],23)
for side in (-1,1):
    stations=span[(span[:,0]-field('CentreX'))*side>7,2]
    z=np.unique(np.r_[stations,fork+.5*np.arange(448),3072+.25*np.arange(237) if side>0 else []])
    assert not np.any(np.diff(z)<.001)
    x0=centre(z)+side*11
    f,h,r=lanes(z)
    inside=(z>=fork)&(z<=join)
    shift=ease(fork,fork+35,z)-ease(join-36,join,z)
    inner=11+(f-6-11)*shift
    outer=11+np.maximum(0,f-5)*(ease(z[0],z[0]+47,z)-ease(close-48,close,z))
    innerClear=(f-inner)[inside].min()
    outerClear=(outer-f)[inside].min()
    assert innerClear>4 and outerClear>5.99
    if side>0:
        assert all(i in z for i in (l,z1,lo,hi))
        gap=(z[:-1]>=l)&(z[1:]<=z1)
        assert np.allclose(np.diff(z)[gap].sum(),14)
        result['support_triangles']=int(2*gap.sum())
    else:
        assert not np.any(h[~inside]>.001)
    # Nominal offset from the design line to the closest lane edge.
    result['min_lane_edge_from_design_line_m']=round(float(min(innerClear,outerClear)),3)
result['left_rise_m']=float(left.max())
result['lip_grade_percent']=round(float(field('TakeGrade')*100),2)
result['catch_grade_percent']=round(float(field('CatchGrade')*100),2)
result['gap_m']=int(z1-l)
result['clear_after_merge_to_bell_m']=round(3345.376-float(end),3)
texture=(src/'NEW_R10/Resources/R161Waymark.bytes').read_bytes()
raw=zlib.decompress(texture,-15);assert len(raw)==768*1024
result['sign_texture_unpacked_sha256']=hashlib.sha256(raw).hexdigest()
for fname in ['white','tune','suite']:
    with (here/(fname+'.csv')).open('r',encoding='utf-8-sig') as file:rows=list(csv.DictReader(file))
    assert all(row['result']=='True' for row in rows)
    result[fname+'_cases']=len(rows)
    for case in sorted(set(row['case'] for row in rows)):
        subset=[row for row in rows if row['case']==case]
        samples=[float(row['no_wheels_s']) for row in subset]
        if case=='jump':
            assert len(subset)==12
            assert all(int(row['flights'])==int(row['landings'])==1 for row in subset)
        if fname=='tune' and case=='assist':assert len(subset)==12 and max(samples)==0
        if fname=='suite':
            assert len(rows)==86
            assert len(subset)==(1 if case in ('brake','over') else 12)
            if case in ('jump','edge'):
                for row in subset:
                    assert l<float(row['takeoff_z'])<z1 and z1<float(row['landing_z'])<=3126
                    assert int(row['lost_again'])==0 and int(row['flights'])==int(row['landings'])==1
            elif case=='fall':assert all(int(row['resets'])==1 for row in subset)
            else:assert max(samples)==0
        result[fname+'_'+case]={'n':len(subset),'no_wheels_s_min':min(samples),'no_wheels_s_max':max(samples)}
print(json.dumps(result,indent=2))
