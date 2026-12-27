"""Static triangle overlap checks for the modified R14.41 paint sections.
Windows: python -B overlap181.py R1440_RESOURCES PATCH_RESOURCES [COMMON].
Compare pre-existing contacts separately. All computations in double.
"""
import zlib
from panel181 import *
src,patch=map(Path,sys.argv[1:3])
common=Path(sys.argv[3]) if len(sys.argv)>3 else src
def touching(a,b):
    # Separating axes: two face normals, edge-edge axes, in-plane edge
    # normals for the coplanar case. Include boundary contacts to 1 nm.
    da=np.roll(a,-1,1)-a;db=np.roll(b,-1,1)-b
    na=np.cross(da[:,0],da[:,1]);nb=np.cross(db[:,0],db[:,1])
    rows=np.arange(len(a))
    def prune(rows,axes):
        norm=length(axes)
        zero=norm<1.e-20
        axis=axes/np.maximum(1.e-20,norm)[:,None]
        x=dot(a[rows],axis[:,None]);y=dot(b[rows],axis[:,None])
        valid=(x.max(1)+1.e-9>=y.min(1))&(y.max(1)+1.e-9>=x.min(1))
        return rows[zero|valid]
    rows=prune(rows,na);rows=prune(rows,nb[rows])
    if not len(rows):return rows
    for i in range(3):
        rows=prune(rows,np.cross(na[rows],da[rows,i]))
        rows=prune(rows,np.cross(nb[rows],db[rows,i]))
        for j in range(3):
            if not len(rows):return rows
            rows=prune(rows,np.cross(da[rows,i],db[rows,j]))
    return rows

def assembly(common):
    r=(common/'R10Kit.bytes').read_bytes();p=0
    for j in range(10):
        v,t,p=read(r,p)
        if j in [1,4,6,7,8,9]:
            yield 'R10-'+str(j),v[:,:3],t
    v,t,_=read((common/'R155AeroData.bytes').read_bytes())
    yield 'R155',v[:,:3],t
    r=zlib.decompress((common/'R152FrontOptics.bytes').read_bytes(),-15)
    cnt,n,m=struct.unpack_from('<iii',r);assert cnt==12
    offset=np.array([-.006969452,.05169989,.016266823])
    p=np.frombuffer(r,'3i2,2i1,u1',n,12)['f0']*.0001-offset
    t=np.frombuffer(r,'<u2',m,12+9*n).reshape(-1,3)
    yield 'R152front',p,t
    for name in ['R152TailFit','R177Ruby']:
        r=(common/(name+'.bytes')).read_bytes()
        n,m=struct.unpack_from('<ii',r)
        p=np.frombuffer(r,'<f4',5*n,8).reshape(-1,5)[:,:3]-offset
        t=np.frombuffer(r,'<u2',m,8+n*20).reshape(-1,3)
        yield name,p,t

def overlaps(v,t,rows):
    A=v[t[rows],:3]
    alo=A.min(1)-1.e-9;ahi=A.max(1)+1.e-9
    radA=((ahi-alo)/2).max(1)
    buckets=np.ceil(np.log2(np.maximum(1.e-6,radA))).astype('i4')
    index=[]
    for k in np.unique(buckets):
        at=np.flatnonzero(buckets==k)
        index.append((at,cKDTree((ahi[at]+alo[at])*.5),radA[at].max()))
    report={}
    def check(name,p,u,same=False):
        B=p[u]
        lo=B.min(1);hi=B.max(1)
        active=((lo<=ahi.max(0))&(hi>=alo.min(0))).all(1)
        centres=(lo+hi)/2
        work=np.ceil(np.log2(np.maximum(1.e-6,((hi-lo)/2).max(1)))).astype('i4')
        total=0;hits=[]
        for bucket in np.unique(work[active]):
            chosen=np.flatnonzero((work==bucket)&active)
            size=1900 if bucket<-4 else (128 if bucket<-2 else 6)
            for begin in range(0,len(chosen),size):
                cur=chosen[begin:begin+size]
                for at,tree,r in index:
                    found=tree.query_ball_point(centres[cur],2.**bucket+r,p=np.inf)
                    sizes=np.fromiter(map(len,found),dtype=int)
                    if not sizes.sum():continue
                    y=np.repeat(cur,sizes);x=at[np.concatenate([s for s in found if len(s)])]
                    inside=((lo[y]<=ahi[x])&(hi[y]>=alo[x])).all(1)
                    x=x[inside];y=y[inside]
                    if same:
                        inside=~(t[rows[x],:,None]==u[y,None,:]).any((1,2))
                        x=x[inside];y=y[inside]
                    if len(x)==0:continue
                    total+=len(x)
                    tests=touching(A[x],B[y])
                    hits.extend(zip(rows[x[tests]].tolist(),y[tests].tolist()))
        report[name]={'pairs':total,'contacts':sorted(set(hits))}
    check('paint',v[:,:3],t,True)
    for item in assembly(common):check(*item)
    return report

report={}
for key in HASH:
    v,t,_=read((src/(key+'.bytes')).read_bytes())
    w,f,_=read((patch/(key+'.bytes')).read_bytes())
    changed=np.flatnonzero((t!=f).any(1)|(v[t,:3]!=w[f,:3]).any((1,2)))
    new=overlaps(w,f,changed)
    # Check prior contacts only for the same triangle pairs. No need
    # to repeat broadphase when both candidate face IDs are known.
    before={}
    all_parts={'paint':(v[:,:3],t)}
    all_parts.update({k:(p,u) for k,p,u in assembly(common)})
    for k,d in new.items():
        hits=d['contacts']
        prior=[]
        if hits:
            x,y=np.array(hits).T
            pp,uu=all_parts[k]
            keep=touching(v[t[x],:3],pp[uu[y]])
            prior=[hits[j] for j in keep]
        before[k]={'contacts':prior}
    report[key]={'tested_faces':int(len(changed)),'checks':{}}
    for k,d in new.items():
        hit=set(d['contacts'])
        old=set(before[k]['contacts']) if before else None
        add=hit-old if old is not None else hit
        report[key]['checks'][k]={'AABB_pairs':d['pairs'],'contacts_now':len(hit),'new':len(add)}
        if add:print(key,k,'new',len(add),'sample',sorted(add)[:10],file=sys.stderr)
print(json.dumps(report,indent=2))
assert not any(entry['new'] for it in report.values() for entry in it['checks'].values())
