from pathlib import Path
import numpy as np,sys,json,hashlib
from build import read,unit,angle,face,shape,length,dot,HASH,pairs
def q95(x,wt):
    idx=np.argsort(x)
    cum=np.cumsum(wt[idx])
    return round(float(np.interp(.95*cum[-1],cum,x[idx])),5)
def profile(raw):
 v,t,end=read(raw)
 assert end==len(raw) and len(v)<=110000 and t.size<622800
 assert t.min()==0 and t.max()<len(v)
 p=v[:,:3];n=v[:,3:6]
 assert (dot(face(p,t),n[t].mean(1))>0).all()
 assert np.max(abs(length(n)-1))<2e-5
 q,rows,boundary,code=pairs(t)
 u,w=(rows//3).T
 i,j=q[:,:2].T
 F=face(p,t);A=length(F)
 bend=angle(unit(F[u]),unit(F[w]))
 area=A[u]+A[w]
 x,y,z=((p[i]+p[j])*.5).T
 X=np.abs(x-.012)
 mask=(bend<18)&(length(p[i]-p[j])>.001)
 groups={
    'door':(X>.803)&(y>.346)&(y<.825)&(z>-.59)&(z<.21),
    'wing':(X>.742)&(y>.477)&(z>.56)&(z<1.826)&(np.hypot(z-1.357,y-.308)>.458),
    'quarter':(X>.79)&(y>.449)&(y<1.012)&(z<-1.11)&(z>-1.9),
    'tail':(y>.32)&(y<1.09)&(z<-1.94)}
 stats={'vertices':len(p),'faces':len(t),'digest':hashlib.sha256(raw).hexdigest()}
 for name,region in groups.items():
    sel=region&mask
    stats[name]=dict(edges=int(sel.sum()),bend_deg_P95=q95(bend[sel],area[sel]))
 return stats
if __name__=='__main__':
 report={}
 for key in HASH:
    report[key]=profile((Path(sys.argv[1])/(key+'.bytes')).read_bytes())
 print(json.dumps(report,indent=2))
