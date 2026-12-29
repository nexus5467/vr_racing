"""Independent verification of the mounted 812 panels and their moving highlight."""
from form193 import *
from csv import writer
src,assets,out=map(Path,sys.argv[1:4])
new=assets/'NEW_R10/Resources'
def view_jump(pp,nn,q,camera):
    a,b,c,d=q.T
    e=pp[b]-pp[a]
    le=length(e)
    def tria(k):
        leg=pp[k]-pp[a]
        x=dot(leg,e)/(le*le)
        return x,length(leg-e*x[:,None])
    x,h=tria(c); y,g=tria(d)
    # Compare unit reflected directions, including change of direction to
    # a finite camera. Normalise the four coefficients independently on
    # each mesh. No colour, occlusion, material or anti-aliasing is assumed.
    H=unit(np.c_[(x-1)/h+(y-1)/g,-x/h-y/g,1/h,1/g])
    view=unit(camera-pp)
    reflect=nn*(2*dot(nn,view))[:,None]-view
    return length(np.einsum('ij,ijk->ik',H,reflect[q]))
rows=[]
rearRows=[]
for name,digest in HASH.items():
 data=(src/(name+'.bytes')).read_bytes()
 assert sha256(data).hexdigest()==digest
 old,f,_=read(data);now,t,_=read((new/(name+'.bytes')).read_bytes())
 assert np.array_equal(f,t) and np.array_equal(old[:,6],now[:,6])
 assert np.array_equal(status(old)>0,status(now)>0)
 p=old[:,:3];P=now[:,:3];n=unit(old[:,3:6]);N=unit(now[:,3:6])
 q,edge,bd,_=pairs(f)
 assert np.array_equal(old[bd],now[bd])
 assert np.min(dot(unit(face(p,f)),unit(face(P,f))))>.991
 assert np.max(length(p-P))<.000161
 seams=(abs(p[:,2]-.291)<.004)|(abs(status(old))<.006)
 assert np.array_equal(old[seams],now[seams])
 assert np.isfinite(now).all()
 # Independent fixed spatial aperture. Include unmodified neighbours in
 # the side flank rather than using the fitter's selected faces.
 center=p[q].mean(1);side=np.sign(center[:,0]);normal=n[q].mean(1)
 flank=(abs(center[:,0])>.807)&(center[:,1]>.255)&(center[:,1]<.896)
 flank&=(normal[:,0]*side>.46)&(shape(p,f)[edge//3].min(1)>.18)
 band=flank&(center[:,2]>-.24)&(center[:,2]<.87)
 back=flank&(center[:,2]>-.94)&(center[:,2]<=-.24)
 for hand in [-1,1]:
    select=band&(side==hand)
    subset=q[select]
    assert len(subset)>800
    for z in (-1.4,-.7,.28,1.,1.9):
        eye=np.array([2.55*hand,1.23,z])
        a=view_jump(p,n,subset,eye);b=view_jump(P,N,subset,eye)
        line=[name,'left' if hand<0 else 'right',z,len(subset)]
        for key in (a,b):
            line.extend([round(float(q),8) for q in np.percentile(key,[50,90,95,99])])
        rows.append(line)
        rear=q[back&(side==hand)]
        rb=view_jump(p,n,rear,eye);ra=view_jump(P,N,rear,eye)
        l=[name,'left' if hand<0 else 'right',z,len(rear)]
        for measure in (rb,ra):l.extend([round(float(q),8) for q in np.percentile(measure,[50,90,95,99])])
        rearRows.append(l)
assert len(rows)==len(rearRows)==20
with out.with_name('rear193.csv').open('w',newline='',encoding='utf8') as stream:
 outcsv=writer(stream,lineterminator='\n')
 outcsv.writerow('asset side eye_z_m edges before_p50 before_p90 before_p95 before_p99 after_p50 after_p90 after_p95 after_p99'.split())
 outcsv.writerows(rearRows)
with out.open('w',newline='',encoding='utf8') as stream:
 outcsv=writer(stream,lineterminator='\n')
 outcsv.writerow('asset side eye_z_m edges before_p50 before_p90 before_p95 before_p99 after_p50 after_p90 after_p95 after_p99'.split())
 outcsv.writerows(rows)
for name,group in [('front',rows),('rear',rearRows)]:
 for c in [4,5,6,7]:
  print(name,'p'+str([50,90,95,99][c-4]),'lower',sum(line[c+4]<line[c] for line in group),'equal',sum(line[c+4]==line[c] for line in group),'higher',sum(line[c+4]>line[c] for line in group),'of',len(group),'median change percent',round(np.median([(line[c+4]/line[c]-1)*100 for line in group]),3))
print('Body topology, cut, clip thresholds, edge normals verified.')
