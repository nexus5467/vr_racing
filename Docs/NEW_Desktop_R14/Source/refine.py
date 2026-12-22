from panels import *
def subdivide(a,t,budget):
 p=a[:,:3];n=a[:,3:6]
 directed=np.stack([t,np.roll(t,-1,axis=1)],axis=-1).reshape(-1,2)
 e,key,c=np.unique(np.sort(directed,axis=1),axis=0,return_inverse=True,return_counts=True)
 mid=p[e].mean(1);delta=p[e[:,1]]-p[e[:,0]];size=norm(delta)
 u,v=e.T
 cos=np.sum(n[u]*n[v],1)
 k=np.sum(n[u]*delta,1);b=np.sum(n[v]*delta,1)
 bend=(b[:,None]*n[v]-k[:,None]*n[u])*.122
 merit=(norm(bend)+.0021*size**.63)*(.54+ramp(mid[:,2],-.1,1.2))
 mask=(c==2)&(size>.018)&(cos>.58)&(mid[:,1]>.142)&(abs(k+b)<size*.37)&(a[e,6].max(1)<.01)
 fn=unit(np.cross(p[t[:,1]]-p[t[:,0]],p[t[:,2]]-p[t[:,0]]))
 bevel=(np.sum(fn[:,None,:]*n[t],2).min(1)<.49)
 mask[key.reshape(-1,3)[bevel]]=False
 sel=np.flatnonzero(mask)
 chosen=sel[np.argsort(-merit[sel])[:budget]]
 pick=np.zeros(len(e),bool);pick[chosen]=True
 # Cubic tangent interpolation for shared edges, bounded by the
 # altitude of the two incident triangles to prevent local foldover.
 adjust=bend.copy()
 safe=np.full(len(e),.0042)
 heights=norm(np.cross(p[t[:,1]]-p[t[:,0]],p[t[:,2]]-p[t[:,0]]))
 np.minimum.at(safe,key.reshape(-1),np.repeat(heights,3)/np.maximum(size[key.reshape(-1)],1e-7)*.134)
 adjust*=np.minimum(1,safe/np.maximum(norm(adjust),1e-12))[:,None]
 verts=a[e[pick]].mean(1)
 verts[:,:3]+=adjust[pick]
 axis=unit(delta[pick]);normal=verts[:,3:6]
 verts[:,3:6]=unit(normal-.23*axis*np.sum(axis*normal,axis=1)[:,None])
 tags=np.full(len(e),-1,int);tags[pick]=np.arange(len(verts))+len(p)
 ids=tags[key.reshape(-1)].reshape(-1,3);faces=[]
 for z in range(8):
  keep=((ids>=0)@[1,2,4])==z
  if not np.any(keep):continue
  if z==0:faces.append(t[keep]);continue
  rot={1:0,2:1,4:2,3:0,6:1,5:2,7:0}[z]
  u,v,w=np.roll(t[keep],-rot,axis=1).T;A,B,C=np.roll(ids[keep],-rot,axis=1).T
  if z==7:faces.extend([np.c_[u,A,C],np.c_[A,v,B],np.c_[C,B,w],np.c_[A,B,C]])
  elif z in (1,2,4):faces.extend([np.c_[u,A,w],np.c_[A,v,w]])
  else:faces.extend([np.c_[u,A,w],np.c_[v,B,A],np.c_[A,B,w]])
 return np.vstack([a,verts]),np.vstack(faces)
if __name__=='__main__':
 old,tri,tail=mesh(Path('R13Kit.bytes').read_bytes())
 a,t=rebuild(old,tri)
 print('R13',metric(old,tri))
 print('R14',metric(a,t))
 for count in [10900,4100]:
  a,t=subdivide(a,t,count)
  print('curves',metric(a,t))
 Path('R14Kit.bytes').write_bytes(pack(a,t)+tail)
