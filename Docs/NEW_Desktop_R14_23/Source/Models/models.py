"""Rebuild V8 and rally R163 competitors from unmodified project meshes.
python models.py <path/to/Assets> <output-directory>
Python 3.10+, NumPy, SciPy, fast-simplification 0.2.0.
"""
from pathlib import Path
import re, numpy as np, struct, sys, json, hashlib, zlib,io
from scipy.spatial import cKDTree
import fast_simplification as fs
assets=Path(sys.argv[1]); out=Path(sys.argv[2]); out.mkdir(parents=True,exist_ok=True)
def mesh(name):
 t=(assets/'NEW_R08_Garage/Meshes'/(name+'.asset')).read_text()
 n=int(re.search('m_VertexCount: (\\d+)',t)[1])
 v=np.frombuffer(bytes.fromhex(max(re.findall('_typelessdata: (.*)',t),key=len)),'<f4').reshape(n,-1)
 ft='<i4' if 'm_IndexFormat: 1' in t else '<u2'
 f=np.frombuffer(bytes.fromhex(max(re.findall('m_IndexBuffer: (.*)',t),key=len)),ft).astype('i4').reshape(-1,3)
 return v,np.split(f,np.cumsum([int(x)//3 for x in re.findall('    indexCount: (\\d+)',t)])[:-1])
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
for slot,key,pack,z0 in [(1,'ClassicV8Fastback','R163Fastback',.07478285),(5,'RallyHatchback','R163Rally',-.0563612)]:
 v,s=mesh(key+'_Body')
 dst=io.BytesIO()
 preset=[(.795,.35,1.45),(.8,.36,-1.34)] if slot==1 else [(.775,.325,1.32),(.775,.325,-1.28)]
 shift=np.array([0,.015,z0])
 for lod in [0,1]:
  blocks=[];faces=[];counts={}
  def add(name,p,f,tag,goal,n=None):
   if not len(f):return
   before=np.array(p,float)
   ids,indices=np.unique(f,return_inverse=True)
   p,ix=np.unique(before[ids].round(5),axis=0,return_inverse=True);f=ix.ravel()[indices.reshape(-1,3)]
   m=goal[lod]
   cell={0:(.011,.038),1:(.017,.048),2:(.035,.090),10:(.008,.02)}.get(tag if tag<10 else (10 if tag%2==0 else 11))
   if tag>=18:cell=None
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
   if tag==0:
    # Filter source normals within each panel, preserving creases and seams.
    dist,index=cKDTree(before[ids]).query(p,k=24)
    sample=n[ids[index]]
    score=(sample*normals[:,None,:]).sum(2)
    weight=np.exp(-np.square(dist/.061))*np.clip((np.abs(score)-.73)*4,0,1)
    mean=(sample*(np.sign(score)*weight)[:,:,None]).sum(1)
    normals=norm(.38*normals+norm(mean))
   q=np.c_[p,norm(normals),np.full(len(p),tag)]
   blocks.append(q);faces.append(f)
   counts[name]=len(f)
  def body(label,parts,tag,near,far):
   add(label,v[:,:3],np.vstack([s[i] for i in parts]),tag,(near,far),v[:,3:6])
  if slot==1:
   body('orange',[15],0,11900,3250)
   body('ivory',[16],22,1350,395)
   body('chrome',[0,9],23,8100,2010)
   body('trim',[1,7,8,11,12,13,14],1,3160,805)
   body('glass',[2],3,810,205)
   body('inside',[10],2,620,180)
   body('red backing',[4,5],4,450,156)
   body('front backing',[6],5,522,143)
  else:
   body('silver',[0],0,11600,3350)
   body('cobalt',[17],24,355,153)
   body('chrome',[1,11],23,8140,2150)
   body('trim',[2,5,9,10,13,14,15,16],1,3340,918)
   body('glass',[3],3,940,246)
   body('inside',[12],2,712,160)
   body('red backing',[6,7],4,325,105)
   body('front backing',[8],5,144,75)
  for back in [True,False]:
   p,k,f=lamps(slot,back)
   groups=[('tail',[1],6,(1270,396)),('tailglass',[0],7,(605,187)),('tailreflector',[2],4,(168,72))] if back else [('ice',[2,3,4,7],8,(1600,556)),('beam',[5],9,(126,52)),('shell',[0,1,6],5,(512,122))]
   local=p-shift
   # Keep emitting ribbons out of the simplified lens substrate.
   if slot==1 and not back:local[:,2]+=.104
   if slot==1 and back:local[:,2]-=.014
   if slot==5 and not back:local[:,2]-=.078
   for name,labels,tag,goal in groups:add(name,local,f[np.isin(k[f[:,0]],labels)],tag,goal)
  for j in range(4):
   side=1 if j%2 else -1
   x,r,z=preset[j//2];centre=np.array((x*side,r,z))
   scale=np.array((side*((1.12 if j<2 else 1.28) if slot==1 else 1),r/.325,r/.325))
   p,n,c,f=rim(slot,0)
   p=p*scale+centre;n=norm(n/scale)
   tyre=np.isin(c[f[:,0]],[3,4])
   add('rim%d'%j,p,f[~tyre],10+2*j,(1170,288),n)
   # Resample the original R155 section into regular rings. The tread
   # remains concentric in both LODs, including the four cardinal points.
   inner=(.227 if slot==1 else .235)-.004
   profile=[(-.117,inner),(-.123,.268),(-.117,.310),(-.096,.323),(-.076,.325),(.076,.325),(.099,.323),(.116,.314),(.122,.302),(.125,.268),(.114,inner)]
   if lod==1:profile=[profile[k] for k in (0,2,4,5,7,10)]
   count=32 if lod==0 else 20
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
