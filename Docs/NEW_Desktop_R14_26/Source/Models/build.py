"""PG86 and S34 club-race rivals. Uses the unmodified 13/15 mesh
exports from R13/datum and R152/R155 optics and running gear.
python build.py path/to/Assets output_dir
Python 3, NumPy, SciPy, fast-simplification 0.2.0.
"""
from pathlib import Path
import re, numpy as np, struct, sys, json, hashlib, zlib,io
from scipy.spatial import cKDTree
import fast_simplification as fs
assets=Path(sys.argv[1]); out=Path(sys.argv[2]); out.mkdir(parents=True,exist_ok=True)
def resource(n):return (assets/'NEW_R10/Resources'/(n+'.bytes')).read_bytes()
rims=resource('R155RimData')
def rim(slot,static):
 offset=struct.unpack_from('<i',rims,4+(slot*2+static)*4)[0]
 n,m=struct.unpack_from('<ii',rims,offset)
 u=np.frombuffer(rims,dtype=[('p','<i2',3),('n','i1',3),('info','u1',6)],count=n,offset=offset+8)
 f=np.frombuffer(rims,'<u2',m,offset+8+n*15).astype('i4').reshape(-1,3)
 return u['p']*.00001,u['n']/127.,u['info'][:,4],f
def lamps(slot,back):
 src=resource('R152TailFit') if back else zlib.decompress(resource('R152FrontOptics'),-15)
 offset=0 if back else 4
 for _ in range(slot+1):
  n,m=struct.unpack_from('<ii',src,offset)
  start=offset+8
  end=start+n*(20 if back else 9)
  offset=end+m*2
 f=np.frombuffer(src,'<u2',m,end).astype('i4').reshape(-1,3)
 if back:
  v=np.frombuffer(src,'<f4',5*n,start).reshape(-1,5)
  return v[:,:3],v[:,3],f
 v=np.frombuffer(src,dtype=[('p','<i2',3),('uv','i1',2),('c','u1')],count=n,offset=start)
 return v['p']*.0001,v['c'],f
def norm(q):return q/np.maximum(1e-12,np.linalg.norm(q,axis=1,keepdims=True))
report=[]
panels=np.load(Path(__file__).with_name('panels.npz'),allow_pickle=False)
for slot,pack in [(9,'R166PG86'),(10,'R166S34')]:
 dst=io.BytesIO()
 preset=[(.695,.32,1.264),(.685,.32,-1.133)] if slot==9 else [(.82,.34,1.353),(.82,.34,-1.311)]
 lift=np.array([0,.0 if slot==9 else .037,0])
 shift=np.array([0,.09517111,-.0035583973] if slot==9 else [0,.13718177,.018342495])-lift
 for lod in [0,1]:
  blocks=[];faces=[];counts={}
  def add(name,p,f,tag,goal,n=None):
   if not len(f):return
   before=np.array(p,float)
   ids,indices=np.unique(f,return_inverse=True)
   p,ix=np.unique(before[ids].round(5),axis=0,return_inverse=True);f=ix.ravel()[indices.reshape(-1,3)]
   m=goal[lod]
   cell=(.008,.02) if 10<=tag<18 and tag%2==0 else None
   if cell:
    _,labels=np.unique(np.rint(p/cell[lod]),axis=0,return_inverse=True)
    labels=labels.ravel();den=np.bincount(labels)
    p=np.column_stack([np.bincount(labels,weights=axis)/den for axis in p.T])
    f=labels[f];f=f[np.all(np.diff(np.sort(f,axis=1),axis=1)>0,axis=1)]
    f=f[np.unique(np.sort(f,axis=1),axis=0,return_index=True)[1]]
   if len(f)>m:
    p,f=fs.simplify(p,f.astype('i4'),target_count=m,agg=12)
   if not len(f):return
   # Ill-conditioned edge collapses can leave a face beyond the outer skin.
   lo,hi=before[ids].min(0),before[ids].max(0)
   p=np.clip(p,lo,hi)
   dist,refid=cKDTree(before[ids]).query(p)
   bad=dist>(.046 if lod==0 else .085)
   p[bad]=before[ids][refid[bad]]
   a,b,c=p[f].transpose(1,0,2);fnorm=np.cross(b-a,c-a)
   ok=np.linalg.norm(fnorm,axis=1)>1e-8
   f=f[ok];fnorm=fnorm[ok]
   if not len(f):return
   use,indices=np.unique(f,return_inverse=True);p=p[use];f=indices.reshape(-1,3)
   # Face-aware transfer. Do not interpolate nearly opposed normals
   # across the thin return of a panel or a machined spoke.
   ref=norm(fnorm)
   accum=np.zeros_like(p)
   for j in range(3):np.add.at(accum,f[:,j],ref)
   accum=norm(accum)
   if n is not None:
    accum=n[cKDTree(before).query(p)[1]]
   per=accum[f]
   co=np.sum(ref[:,None,:]*per,axis=-1)
   smooth=abs(co)>.8
   aligned=np.where((co>=0)[:,:,None],per,-per)
   target=np.where(smooth[:,:,None],aligned,ref[:,None,:])
   # Preserve shared smooth normals and split only highly divergent corners.
   quant=np.rint(target*5).astype('i4')
   keys=np.c_[f.ravel(),quant.reshape(-1,3)]
   unique,indices=np.unique(keys,axis=0,return_inverse=True)
   normals=np.zeros((len(unique),3))
   np.add.at(normals,indices.ravel(),target.reshape(-1,3))
   normals=norm(normals)
   p=p[unique[:,0]]
   f=indices.reshape(-1,3)
   q=np.c_[p,norm(normals),np.full(len(p),tag)]
   blocks.append(q);faces.append(f)
   counts[name]=len(f)
  for tag in (0,1,3,4,5,9):
   pos=panels[f'p{slot}_{tag}'];face=panels[f'f{slot}_{tag}']
   budget={0:(3700,1390),1:((5100,780) if slot==10 else (2100,370)),3:(850,240),4:(510,134),5:(410,90),9:(244,62)}[tag]
   add('coachwork'+str(tag),pos,face,tag,budget)
  for back in [True,False]:
   p,k,f=lamps(slot,back)
   groups=[('tail',[1],6,(1180,178)),('tailglass',[0],7,(380,87)),('tailreflector',[2],4,(128,48))] if back else [('ice',[2,3,4,7],8,(1070,160)),('beam',[5],9,(116,32)),('shell',[0,1,6],5,(321,65))]
   local=p-shift
   # Keep emitting ribbons out of the simplified lens substrate.
   if not back:local[:,2]+=.004
   if back:local[:,2]-=.004

   for name,labels,tag,goal in groups:add(name,local,f[np.isin(k[f[:,0]],labels)],tag,goal)
  for j in range(4):
   side=1 if j%2 else -1
   x,r,z=preset[j//2];centre=np.array((x*side,r,z))
   scale=np.array((side*(.85 if slot==9 else .99),r/.325,r/.325))
   p,n,c,f=rim(slot,0)
   p=p*scale+centre;n=norm(n/scale)
   tyre=np.isin(c[f[:,0]],[3,4])
   add('rim%d'%j,p,f[~tyre],10+2*j,(885,152),n)
   # Resample the original R155 section into regular rings. The tread
   # remains concentric in both LODs, including the four cardinal points.
   inner=(.207 if slot==9 else .243)-.004
   profile=[(-.117,inner),(-.123,.268),(-.117,.310),(-.096,.323),(-.076,.325),(.076,.325),(.099,.323),(.116,.314),(.122,.302),(.125,.268),(.114,inner)]
   if lod==1:profile=[profile[k] for k in (0,2,4,5,7,10)]
   count=28 if lod==0 else 16
   circle=np.arange(count)*np.pi*2/count
   sidewall=np.vstack([np.c_[np.full(count,x),rad*np.cos(circle),rad*np.sin(circle)] for x,rad in profile])
   a=np.arange((len(profile)-1)*count)
   b=np.where(a%count==count-1,a-count+1,a+1)
   tyreFaces=np.vstack([np.c_[a,b,b+count],np.c_[a,b+count,a+count]])
   add('tyre%d'%j,sidewall*scale+centre,tyreFaces,11+2*j,(2000,1000))
   p,n,c,f=rim(slot,1)
   add('caliper%d'%j,p*scale+centre,f,18+j,(103,21),norm(n/scale))
  vertex=np.vstack(blocks).astype('<f4')
  tri=np.vstack([a+b for a,b in zip(faces,np.cumsum([0]+[len(m) for m in blocks]))]).astype('<i4')
  assert np.isfinite(vertex).all() and len(vertex)<65535 and tri.max()<len(vertex) and tri.min()>=0 and np.ptp(vertex[tri,6],axis=1).max()==0
  assert all(k in counts for k in ('tail','ice','shell'))
  assert all('tyre%d'%k in counts and 'rim%d'%k in counts for k in range(4))
  dst.write(struct.pack('<ii',len(vertex),tri.size));dst.write(vertex.tobytes());dst.write(tri.tobytes())
  report.append({'slot':slot,'lod':lod,'vertices':len(vertex),'triangles':len(tri),'parts':counts,'bounds':[vertex[:,:3].min(0).tolist(),vertex[:,:3].max(0).tolist()]})
  print(report[-1],flush=True)
 data=dst.getvalue();(out/(pack+'.bytes')).write_bytes(data)
 report.append({'pack':pack,'sha256':hashlib.sha256(data).hexdigest()})
(out/'meshes.json').write_text(json.dumps(report,indent=2))
