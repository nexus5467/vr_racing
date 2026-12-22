import numpy as np,struct,bpy,bmesh
from pathlib import Path
from inspect10 import get
# Split edges at feature lines, keep position on seams, refine tangent midpoints inside each patch.
def unit(x):return x/np.maximum(1.e-10,np.linalg.norm(x,axis=-1,keepdims=True))
def skin():
 v,fs=get(4);p,ids=np.unique(np.round(v,5),axis=0,return_inverse=True)
 f=ids.reshape(-1)[fs[0]];p=p.astype('f8')
 abc=p[f];raw=np.cross(abc[:,1]-abc[:,0],abc[:,2]-abc[:,0])
 f=f[np.linalg.norm(raw,axis=-1)>1e-8];abc=p[f]
 fn=unit(np.cross(abc[:,1]-abc[:,0],abc[:,2]-abc[:,0]))
 import scipy.sparse as sp
 from scipy.sparse.csgraph import connected_components
 edge=np.stack([f,np.roll(f,-1,axis=1)],axis=-1).reshape(-1,2)
 e,first,ref,counts=np.unique(np.sort(edge,axis=1),axis=0,return_index=True,return_inverse=True,return_counts=True)
 ref=ref.reshape(-1);paired=np.where(counts==2)[0];row=np.argsort(ref)[np.cumsum(counts)[paired,None]-[2,1]]
 good=np.einsum('ij,ij->i',fn[row[:,0]//3],fn[row[:,1]//3])>np.cos(.735)
 row=row[good];paired=paired[good]
 nx=lambda r:r//3*3+(r+1)%3
 u=np.r_[row[:,0],nx(row[:,0])];w=np.r_[nx(row[:,1]),row[:,1]]
 ok=f.reshape(-1)[u]==f.reshape(-1)[w];u=u[ok];w=w[ok]
 _,tags=connected_components(sp.coo_matrix((np.ones(len(u)),(u,w)),(f.size,f.size)),directed=False)
 a=unit(abc-np.roll(abc,1,axis=1));b=unit(abc-np.roll(abc,-1,axis=1))
 angles=np.arccos(np.sum(a*b,axis=-1).clip(-1,1))
 sn=np.zeros((tags.max()+1,3));np.add.at(sn,tags,(fn[:,None,:]*angles[:,:,None]).reshape(-1,3));sn=unit(sn)
 q=f.reshape(-1);vs=p[q];ns=sn[tags]
 smooth=np.zeros(len(e),bool);smooth[paired]=True
 n1=ns;n2=ns[nx(np.arange(len(ns)))];d=p[edge[:,1]]-p[edge[:,0]]
 adjust=(np.sum(n2*d,axis=-1)[:,None]*n2-np.sum(n1*d,axis=-1)[:,None]*n1)*.117
 adj=adjust[first];adj[~smooth]=0
 adj*=np.minimum(1,.006/np.maximum(np.linalg.norm(adj,axis=1,keepdims=True),1.e-7))
 pos=(p[e[:,0]]+p[e[:,1]])*.5+adj
 tangent=unit(d);mean=(n1+n2)*.5
 mid=unit(mean-tangent*np.sum(tangent*mean,axis=1,keepdims=True)*.86)
 mid[~smooth[ref]]=unit(mean[~smooth[ref]])
 v2=np.vstack([vs,pos[ref]]);n=np.vstack([ns,mid])
 orig=np.arange(f.size).reshape(-1,3);m=orig+f.size
 tri=np.vstack([np.stack([orig,m,np.roll(m,1,axis=1)],-1).reshape(-1,3),m])
 # Radius correction at both arch lips. Ease the correction out through the adjacent fender.
 for axle in (-1,):
  width=np.abs(v2[:,0]-.011)
  centreZ=axle*1.356
  r=np.hypot(v2[:,1]-.363,v2[:,2]-centreZ)
  fac=np.clip((width-.803)/.082,0,1)*np.clip((.535-r)/.103,0,1)*np.clip((v2[:,1]-.29)/.25,0,1)*np.clip((r-.29)/.073,0,1)
  v2[:,1]-=.030*fac
 a,inv=np.unique(np.c_[v2,n,np.zeros(len(n))].round(6),axis=0,return_inverse=True)
 t=inv.reshape(-1)[tri]
 from curvature import correct
 a,t=correct(a,t)
 # Normal smoothing is isolated to the connected surface, with fixed crease vertices.
 p=a[:,:3];n=a[:,3:6]
 edges=np.unique(np.sort(np.stack([t,np.roll(t,1,axis=1)],-1).reshape(-1,2),axis=-1),axis=0)
 r,s=edges.T;d=np.linalg.norm(p[r]-p[s],axis=1)
 k=np.exp(-d*5)*np.maximum(0,(np.sum(n[r]*n[s],axis=1)-.87)/.13)**2
 op=sp.coo_matrix((np.r_[k,k],(np.r_[r,s],np.r_[s,r])),shape=(len(p),len(p))).tocsr()
 for _ in range(3):n[:]=unit(n*.56+unit(op@n)*.44)
 # Bilateral normal fairing. Constrain it to the continuous painted wing, not the lip underside.
 from scipy.spatial import cKDTree
 # Local normal smoothing cannot cross a seam, even when neighbouring panels touch.
 component=connected_components(op,directed=False,return_labels=True)[1]
 for hand in (-1,1):
  rad=np.hypot(p[:,1]-.317,p[:,2]-1.358)
  ii=np.flatnonzero((hand*p[:,0]>.746)&(rad<.723)&(p[:,1]>.187)&(n[:,0]*hand>.08))
  pts=p[ii];norms=n[ii]
  d,ids=cKDTree(pts).query(pts,k=68)
  dots=np.sum(norms[:,None,:]*norms[ids],axis=-1)
  lam=np.exp(-(d/.039)**2)*np.clip((dots-.592)/.388,0,1)
  lam*=component[ii,None]==component[ii][ids]
  alpha=np.clip((.634-rad[ii])/.133,0,1)*np.clip((pts[:,1]-.204)/.15,0,1)
  alpha*=np.clip((pts[:,0]*hand-.777)/.104,0,1)
  for _ in range(3):
   goal=unit(np.sum(norms[ids]*lam[:,:,None],axis=1))
   norms=unit(norms+.68*alpha[:,None]*(goal-norms))
  n[ii]=norms
 # Limited edge-aware smoothing across the lower nose. Keep bonnet shut lines crisp.
 zone=np.clip((p[:,2]-1.46)/.43,0,1)*np.clip((.76-p[:,1])/.17,0,1)*np.clip((p[:,1]-.135)/.095,0,1)
 for _ in range(3):
  n[:]=unit(n+zone[:,None]*.45*(unit(op@n)-n))
 assert len(a)<65536 and np.isfinite(a).all()
 print('coachwork',len(f),'to',len(t),'triangles',len(a),'vertices',len(paired),'smooth edges',np.linalg.norm(adj,axis=1).max())
 print('normal at hood',n[(p[:,1]>.69)&(p[:,2]>1.3)&(abs(p[:,0])<.32)].mean(0))
 Path('parts/Coachwork.bin').write_bytes(struct.pack('<ii',len(a),t.size)+a.astype('<f4').tobytes()+t.astype('<i4').tobytes())
 mesh=bpy.data.meshes.new('Coachwork')
 mesh.from_pydata(p[:,[0,2,1]].tolist(),[],t[:,::-1].tolist());mesh.update()
 obj=bpy.data.objects.new('Coachwork',mesh);bpy.context.scene.collection.objects.link(obj)
 for poly in mesh.polygons:poly.use_smooth=True
 mesh.normals_split_custom_set_from_vertices(n[:,[0,2,1]].tolist())
 m=bpy.data.materials.new(name='Garnet');m.diffuse_color=(.42,.006,.009,1);m.metallic=.26;m.roughness=.181;mesh.materials.append(m)
if __name__=='__main__':
 import coach
 skin()
 bpy.ops.wm.save_as_mainfile(filepath=str(Path('R10_Fit.blend').resolve()),compress=True)
