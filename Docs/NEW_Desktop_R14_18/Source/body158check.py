"""Check the R14.18 812 bake against the original R14.17 kit.
python body158check.py old/R10Kit.bytes new/R10Kit.bytes [shape/004.dat]
Optional capture validates the exact submesh spans used on the donor clone.
"""
from body158 import *
def measure(p,t):
    n=p[:,3:6];p=p[:,:3]
    _,_,adj,q,span,h,g,H=hinges(p,t)
    normal=unit(faces(p,t))
    assert (dot(normal,n[t].mean(1))>0).all()
    lab=labels(t,len(p))
    valid=(np.minimum(h,g)>.001)&(dot(normal[adj[:,0]],normal[adj[:,1]])>.977)
    valid&=dot(normal,n[t].mean(1))[adj].min(1)>.91
    d=length(H@n)
    return [np.percentile(d[valid&np.isin(lab[q[:,0]],group)],90) for group in
            ([64,73],[11,14,232,39,204],[8,200],[2,149,5,210,88,118],[41,54,80,38,202])]
def shelf(p,t):
    p=p[:,:3]
    e=np.unique(np.sort(np.stack([t,np.roll(t,1,1)],2).reshape(-1,2),axis=1),axis=0)
    i,j=e.T
    cut=(p[i,2]-.291)*(p[j,2]-.291)<0
    i,j=i[cut],j[cut]
    pt=p[i]+(p[j]-p[i])*((.291-p[i,2])/(p[j,2]-p[i,2]))[:,None]
    r=pt[(pt[:,0]>-.91)&(pt[:,0]<-.876)&(abs(pt[:,1]-.831)<.009)]
    r=r[np.argsort(r[:,0])]
    cam=np.array([-1.74,.745,.88]);target=np.array([-.78,.782,.38])
    z=unit(target-cam);x=unit(np.cross([0,1,0],z));y=np.cross(z,x)
    coord=(r-cam)@np.stack([x,y,z]).T
    uv=coord[:,:2]/coord[:,2:]*909.7
    return (np.maximum.accumulate(uv[:,1])-uv[:,1]).max()
def verify(old,new):
    before=old.read_bytes()
    after=new.read_bytes()
    if not __debug__:raise RuntimeError('Run without -O so all geometry checks are active')
    assert sha256(before).hexdigest()=='d1911f119a52122695aab7778f7faebec56c986e075e2ee5107309f1e8ed02d8'
    assert sha256(after).hexdigest()=='65b2e63ab681bb9a790a81061549912edf674379eb5a045bda666e8bad229f8a'
    orig=before;current=after
    for k in range(10):
        src,first,a=read(orig)
        dst,last,b=read(current)
        assert len(dst)<65536 and last.size<400000 and last.min()>=0 and last.max()<len(dst)
        if k==0:
            print('mesh 0',len(src),len(first),'->',len(dst),len(last))
            print('Projected retreat at driver hinge, low camera, px',round(shelf(src,first),5),'->',round(shelf(dst,last),5))
            assert shelf(dst,last)<.05
            print('Normal gradient discontinuity on each original/final surface p90 rad/m')
            for label,x,y in zip(['hood','wings','doors','rear quarters','bumpers'],measure(src,first),measure(dst,last)):
                print(label,round(x,4),'->',round(y,4))
                assert y<x
            print('max original vertex displacement mm',round(length(src[:,:3]-dst[:len(src),:3]).max()*1000,3))
        elif k==8:
            assert np.array_equal(first,last) and np.array_equal(src[:,6],dst[:,6])
            delta=length(dst[:,:3]-src[:,:3])
            print('Projector mounts changed vertices',sum(delta>1e-6),'max mm',round(delta.max()*1000,3))
            assert abs(length(dst[:,3:6])-1).max()<2e-5
        else:assert orig[:len(orig)-len(a)]==current[:len(current)-len(b)]
        orig,current=a,b
    assert not orig and not current
    assert bake(before)==after
    print('Identical regeneration, 8 untouched records')
    print('Release digest',sha256(after).hexdigest())
def donor(path):
    data=path.read_bytes()
    n,k=struct.unpack_from('<ii',data)
    assert (n,k)==(45471,22)
    p=np.frombuffer(data,'<f4',3*n,8).reshape(-1,3)
    h=8+12*n
    for i in range(k):
        count,=struct.unpack_from('<i',data,h)
        f=np.frombuffer(data,'<i4',count,h+4).reshape(-1,3)
        h+=count*4+4
        if i==7:
            assert np.array_equal(f[[0,566,1540,2104],0],[31024,31759,32837,33359])
            assert np.array_equal(f[[49,1023,2023,2127],2],[31110,32190,33293,33378])
            q=p[np.vstack([f[:50],f[566:1024],f[1540:2024],f[2104:2128]])]
            assert q[:,:,2].min()>1.79 and len(q)==1016
        if i==13:assert len(f)==120 and f[0,0]==37144 and f[-1,-1]==37290
    print('Donor signatures and optics face spans OK')
if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('old',type=Path)
    cli.add_argument('new',type=Path)
    cli.add_argument('capture',type=Path,nargs='?')
    args=cli.parse_args()
    verify(args.old,args.new)
    if args.capture:donor(args.capture)
