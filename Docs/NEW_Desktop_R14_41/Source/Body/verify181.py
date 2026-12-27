"""Independent R14.41 mesh integrity, contour and wheel-envelope checks.
Usage: python -B verify181.py R1440_RESOURCES PATCH_RESOURCES [COMMON].
"""
from panel181 import *
src,patch=map(Path,sys.argv[1:3])
common=Path(sys.argv[3]) if len(sys.argv)>3 else src
# NEW_R147_Showroom.unity, R147Catalogue car 0. The tyres use R10Kit
# piece 5 scaled 1.03 in width at the rear. Round bounds outwards.
hubs=np.array([[.8299528,.32330012,1.3577175],[-.83002067,.32330012,1.3577126],
               [.8499703,.33189988,-1.3534929],[-.8500373,.33189988,-1.3534724]])
def cylinder(q,yaw,width):
    sn,cs=np.sin(np.radians(yaw)),np.cos(np.radians(yaw))
    x=q[:,:,0]*cs-q[:,:,2]*sn;z=q[:,:,0]*sn+q[:,:,2]*cs;y=q[:,:,1]
    a,b=y.mean(1),z.mean(1)
    # Separating-plane lower bound on the distance between any point
    # of a triangle and a capped cylinder. Split unresolved faces.
    radial=(y*a[:,None]+z*b[:,None])/np.maximum(np.hypot(a,b)[:,None],1.e-10)
    return np.maximum((x*np.sign(x.mean(1))[:,None]).min(1)-width,radial.min(1)-.3603)
def tyres(tris):
    out={}
    for k,hub in enumerate(hubs):
        arr=tris[(length(tris-hub).min(1)<.66)]
        rear=k>=2
        gaps=[]
        for lift in [0,.012,.020]:
            for yaw in ([0] if rear else range(-40,41,10)):
                q=arr-hub-[0,lift,0]
                lower=1.
                for _ in range(6):
                    bound=cylinder(q,yaw,.146 if rear else .142)
                    if bound.min()>0 or _==5:
                        lower=min(lower,float(bound.min()));break
                    lower=min(lower,float(bound[bound>0].min(initial=1.)))
                    q=q[bound<=0]
                    j=length(q-np.roll(q,-1,1)).argmax(1)
                    i=np.arange(len(j));mid=.5*(q[i,j]+q[i,(j+1)%3])
                    new=q.copy();q[i,j]=mid;new[i,(j+1)%3]=mid
                    q=np.vstack([q,new])
                gaps.append(round(lower*1000,4))
        out[['front_R','front_L','rear_R','rear_L'][k]]=gaps
    return out

def evaluate(v,t,z,pin):
    p,n=v[:,:3],unit(v[:,3:6]);quad,rows,edges,_=pairs(t)
    a,b,c,d=quad.T;i,j=(rows//3).T
    normals=face(p,t);sizes=length(normals)
    assert min(sizes)>0
    assert min(dot(unit(normals),n[t].mean(1)))>0
    area=sizes[i]+sizes[j]
    turn=angle(unit(normals[i]),unit(normals[j]))
    nx=angle(n[a],n[b])
    regions={}
    for k,label in enumerate(names,1):
        use=(z[a]==k)&(z[b]==k)&(~pin[a])&(~pin[b])
        def percentile(u):
            order=np.argsort(u[use]);w=np.cumsum(area[use][order])
            return float(np.interp(w[-1]*.95,w,u[use][order]))
        regions[label]={'samples':int(use.sum()),'hinge_P95_deg':percentile(turn),'normal_P95_deg':percentile(nx)}
    return regions,edges
def graph(t):
    return connected_components(coo_matrix((np.ones(t.size),(t.ravel(),np.roll(t,-1,1).ravel())),shape=(t.max()+1,t.max()+1)),directed=False)
results={}
for name,digest in HASH.items():
    initial=(src/(name+'.bytes')).read_bytes()
    new=(patch/(name+'.bytes')).read_bytes()
    assert len(new)==len(initial) and sha256(initial).hexdigest()==digest
    old,t,_=read(initial);v,f,end=read(new)
    assert end==len(new) and len(v)==len(old) and f.shape==t.shape
    assert f.min()==0 and len(np.unique(f))==len(v) and np.isfinite(v).all()
    assert 65536<=len(v)<=110000 and 354552<=f.size<=622800
    assert np.array_equal(old[:,6],v[:,6])
    assert np.max(abs(length(v[:,3:6])-1))<2.e-5
    oldc,oldid=graph(t);newc,newid=graph(f)
    assert oldc==newc and np.array_equal(oldid,newid)
    z,pin=shells(old,t,common)
    before,boundary=evaluate(old,t,z,pin)
    after,newboundary=evaluate(v,f,z,pin)
    assert np.array_equal(boundary,newboundary)
    assert np.array_equal(old[boundary],v[newboundary]) and np.array_equal(old[pin],v[pin])
    affected=(t!=f).any(1)|(old[t,:3]!=v[f,:3]).any((1,2))
    assert np.array_equal(f[(pin[t]).all(1)],t[(pin[t]).all(1)])
    # Verify all material and door cut thresholds, including both fades.
    for tol in [-.0008,0,.0008]:
        assert np.array_equal(status(old)>tol,status(v)>tol)
    split=(status(old)[t]>-.016).any(1)
    assert not np.any(affected&split)
    for k in names:
        assert after[k]['hinge_P95_deg']<before[k]['hinge_P95_deg']
    gaps=tyres(v[f[affected],:3])
    results[name]={'components':int(newc),'opening_edges':len(boundary),'affected_triangles':int(affected.sum()),
        'before':before,'after':after,'tyre_gap_lower_bounds_mm':gaps}
print(json.dumps(results,indent=2))
assert all(min(vals)>0 for car in results.values() for vals in car['tyre_gap_lower_bounds_mm'].values())
