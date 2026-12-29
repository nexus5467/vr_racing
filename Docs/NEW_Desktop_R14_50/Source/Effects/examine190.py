from sculpt190 import File,asset,geometry,graph,info,sys,np,Path
f=File(Path(sys.argv[1])/asset)
for g in f.meshes():
 p,idx,uv,n,reg,root=info(f,g)
 if len(p) not in (764,8866,1928):continue
 if len(p)==764:
  q=np.array([abs(uv[:,0]-.29425)-.03305,uv[:,1]-.66770]).T
  aa=np.linalg.norm(q,axis=1)
  print('iris', p[idx.flatten()[np.argsort(aa)[:4]]])
  continue
 print(len(p),len(root))
 cc=graph(p,idx[reg])
 for j in np.unique(cc[idx[reg]]):
  x=np.where(cc==j)[0];s=p[x]; r=np.intersect1d(x,root)
  tooth=uv[((cc[idx].flatten()==j)&reg.repeat(4))]
  print(len(x),len(r),'xyz',s.min(0).round(3),s.max(0).round(3),'root',p[r].mean(0).round(3),'uv',tooth.min(0).round(3),tooth.max(0).round(3))
 if len(p)==8866:
  x=p[np.argsort(np.linalg.norm(p-[.332,.522,2.31],axis=1))[:34]]
  print(x.round(4))
