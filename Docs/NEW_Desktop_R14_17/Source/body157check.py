"""Verify a released R14.17 812 kit. Python, numpy, scipy and body157.py.
python body157check.py baseline_R14.16_directory new_resources [shape/004.dat]
The optional donor mesh gives the actual outside-lens and backing clearances.
"""
import argparse
from body157 import *

def donor(path):
    data=path.read_bytes()
    n,s=struct.unpack_from('<ii',data)
    assert (n,s)==(45471,22)
    v=np.frombuffer(data,'<f4',n*3,8).reshape(-1,3)*1000
    h=8+n*12
    slots=[]
    for k in range(s):
        count,=struct.unpack_from('<i',data,h)
        slots.append(np.frombuffer(data,'<i4',count,h+4).reshape(-1,3))
        h+=count*4+4
    return v,slots
def clearance(a,stock,origin,axis,head):
    x=unit(np.cross(Y,axis))
    basis=np.stack([x,np.cross(axis,x),axis]).T
    p=(a-origin)@basis
    tri=(stock-origin)@basis
    q=tri[(tri[:,:,:2].min(1)<75).all(1)&(tri[:,:,:2].max(1)>-75).all(1)]
    q=q[abs(np.linalg.det(q[:,1:,:2]-q[:,0:1,:2]))>1e-5]
    R=np.linalg.inv(q[:,1:,:2]-q[:,0:1,:2])
    upper=[]
    for pp in np.array_split(p,1+len(p)//70):
        uv=np.einsum('nmi,mij->nmj',pp[:,None,:2]-q[None,:,0,:2],R)
        w=np.concatenate([1-uv.sum(2,keepdims=True),uv],axis=-1)
        h=(w*q[:,:,2]).sum(2)
        h[w.min(2)<0]=1e4 if head else -1e4
        upper.extend((h.min(1)-pp[:,2]) if head else (pp[:,2]-h.max(1)))
    z=np.array(upper)
    assert z.min()>0 and (not head or z.max()<1000)
    return z.min()
def sides(kit):
    p,t=read(kit)[:2];p=p[:,:3]
    edges=np.unique(np.sort(np.stack([t,np.roll(t,1,1)],2).reshape(-1,2),axis=1),axis=0)
    # The problematic shelf is measured at the functional hinge line.
    i,j=edges.T
    hit=(p[i,2]-.291)*(p[j,2]-.291)<0
    i=i[hit];j=j[hit]
    pos=p[i]+(p[j]-p[i])*((.291-p[i,2])/(p[j,2]-p[i,2]))[:,None]
    sl=pos[(pos[:,0]>-.903)&(pos[:,0]<-.882)&(abs(pos[:,1]-.831)<.007)]
    sl=sl[sl[:,0].argsort()]
    return 1000*np.diff(np.interp([-.901,-.884],sl[:,0],sl[:,1]))[0]
def test(src,new,reference):
    old=(src/'R10Kit.bytes').read_bytes()
    now=(new/'R10Kit.bytes').read_bytes()
    print('Belt rise over 17 mm under hinge, before/after mm',round(sides(old),3),round(sides(now),3))
    net=0
    for k in range(10):
        v,t,r=read(now);prev,idx,oldr=read(old)
        if k not in (0,1,8):assert old[:len(old)-len(oldr)]==now[:len(now)-len(r)]
        if k==1:tail=prev
        if k==0:
            assert np.min(dot(faces(v[:,:3],t),v[t,3:6].mean(1)))>0
            assert len(v)==62831
        assert t.max()<len(v) and t.min()>=0 and len(v)<65536 and t.size<400000
        assert np.isfinite(v).all() and abs(length(v[:,3:6])-1).max()<2.e-5
        net+=len(t)-len(idx)
        old=oldr;now=r
    assert not old and not now
    for head,name in [(True,'R152FrontOptics.bytes'),(False,'R152TailFit.bytes')]:
        before=records((src/name).read_bytes(),head)
        after=records((new/name).read_bytes(),head)
        assert before[1:]==after[1:]
        n,m=struct.unpack_from('<ii',after[0])
        net+=(m-struct.unpack_from('<ii',before[0])[1])//3
        end=8+n*(9 if head else 20)
        if head:
            a=np.array(list(struct.iter_unpack('<hhhbbB',after[0][8:end])),float)
            a[:,:3]=a[:,:3]/10-OFFSET
            lamps=a
        else:
            a=np.frombuffer(after[0],'<f4',n*5,8).reshape(-1,5).astype(float)
            a[:,:3]=a[:,:3]*1000-OFFSET
            backs=a
        ix=np.frombuffer(after[0],'<u2',m,end).reshape(-1,3)
        assert len(a)<65536 and m<300000 and ix.max()<len(a)
        assert np.ptp(a[ix,5 if head else 3],axis=1).max()==0
        assert np.min(length(faces(a[:,:3],ix)))>1.e-9
        print(name,n,'vertices',m//3,'triangles. All 11 other records identical')
    assert net==-11383
    print('Net 812 triangles',net)
    if reference:
        body,slots=donor(reference)
        for s in [-1,1]:
            origin=np.array([24+s*730,649,1906-7*s])
            axis=unit(np.array([.163*s,.151,1]))
            for kinds in [(8,9,10,12),(11,)]:
                sample=lamps[(lamps[:,0]*s>0)&np.isin(lamps[:,5],kinds),:3]
                print('Front',s,kinds,'inside cover, sampled axial margin mm',round(clearance(sample,body[slots[15]],origin,axis,True),3))
            for outer in (False,True):
                tag=(tail[:,6]==10)&(tail[:,0]*s>0)&((abs(tail[:,0])>.63)==outer)
                pts=tail[tag,:3]*1000
                axis=unit(np.array([s*.423,0,-.906]))
                center=(pts.min(0)+pts.max(0))*.5-axis*12
                sample=backs[length(backs[:,:3]-center)<78,:3]
                print('Rear',s,outer,'above backing, sampled axial margin mm',round(clearance(sample,body[slots[3]],center,axis,False),3))
if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('baseline',type=Path)
    cli.add_argument('directory',type=Path)
    cli.add_argument('reference',type=Path,nargs='?')
    args=cli.parse_args()
    test(args.baseline,args.directory,args.reference)
