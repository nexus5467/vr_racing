"""Static vertex sweeps for NEW R14.38. R14.33 clearance kernel extended
to include both 812 body tiers and rear optics.
Run python clearance.py COMMON BODY_FOLDER PREVIOUS from this directory.
"""
from pathlib import Path
import struct,sys,zlib
from scipy.spatial import cKDTree
from carve import BASE,HASH,build,pack,sha256,read,np,length,dot
folder,body=map(Path,sys.argv[1:3])
previous=Path(sys.argv[3]) if len(sys.argv)>3 else folder
raw=(folder/'R10Kit.bytes').read_bytes()
assert sha256(raw).hexdigest()==BASE
parts=[];o=0
for k in range(10):
    v,tri,o=read(raw,o);parts.append((v,tri))
assert len(raw)==o
def check(name,part,skip_self=False):
    data,idx=part
    tri=data[:,:3][idx]
    centres=tri.mean(1)
    radius=length(tri-centres[:,None]).max(1)
    buckets=np.ceil(np.log2(np.maximum(radius,1.e-6))).astype(int)
    total=0;crossed=[]
    for bucket in np.unique(buckets):
        selected=np.flatnonzero(buckets==bucket)
        for lo in range(0,len(selected),640):
            sample=selected[lo:lo+640]
            found=tree.query_ball_point(centres[sample],2.0**bucket+extent+1.e-7)
            counts=np.fromiter(map(len,found),dtype=int)
            if counts.sum()==0:continue
            row=np.repeat(sample,counts)
            at=np.concatenate([x for x in found if len(x)])
            if skip_self:
                keep=(idx[row]!=moving[at,None]).all(1)
                row,at=row[keep],at[keep]
            X,Y,Z=tri[row].transpose(1,0,2)
            E=Y-X;F=Z-X
            J=np.cross(d[at],F)
            det=dot(E,J)
            inv=np.divide(1,det,where=abs(det)>1e-17,out=np.zeros_like(det))
            W=a[at]-X
            U=dot(W,J)*inv
            K=np.cross(W,E)
            V=dot(d[at],K)*inv
            T=dot(F,K)*inv
            hit=(U>=0)&(V>=0)&(U+V<=1)&(T>1.e-7)&(T<1-1.e-7)
            total+=len(hit);crossed.extend(moving[at[hit]].tolist())
    print(name, len(idx),"facets",total,"candidate pairs",len(set(crossed)),"crossing samples")
    assert not crossed,(name,crossed[:12])

for key in HASH:
    result,start,out,f=build((previous/(key+'.bytes')).read_bytes(),key,folder)
    assert result==(body/(key+'.bytes')).read_bytes()
    p=out[:,:3];moving=np.flatnonzero(length(p-start)>0.)
    a=start[moving];d=p[moving]-a
    tree=cKDTree(a+d*.5);extent=length(d).max()*.5
    print(key,len(moving),"moving vertices same topology")
    for j in (7,8,9):check("R10 part "+str(j),parts[j])
    aero,af,_=read((folder/"R155AeroData.bytes").read_bytes())
    check("R155 aero",(aero,af))
    data=zlib.decompress((folder/'R152FrontOptics.bytes').read_bytes(),-15)
    amount,nv,ni=struct.unpack_from('<iii',data)
    assert amount==12
    verts=np.frombuffer(data,dtype=np.dtype([('p','<i2',3),('uv','i1',3)]),offset=12,count=nv)['p']*.0001-[-.006969452,.05169989,.016266823]
    tri=np.frombuffer(data,'<u2',offset=12+9*nv,count=ni).reshape(-1,3)
    check("R152 optics",(verts,tri))
    for lamp in ('R177Ruby','R152TailFit'):
        blob=((body if lamp=='R177Ruby' else folder)/(lamp+'.bytes')).read_bytes()
        count,size=struct.unpack_from('<ii',blob)
        pos=np.frombuffer(blob,'<f4',offset=8,count=count*5).reshape(-1,5)[:,:3]-[-.006969452,.05169989,.016266823]
        tris=np.frombuffer(blob,'<u2',offset=8+count*20,count=size).reshape(-1,3)
        check(lamp,(pos,tris))
    check("other fitted shell faces",(out,f),True)
