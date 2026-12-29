from sculpt190 import File,asset,geometry,graph,info,sys,np,Path
f=File(Path(sys.argv[1])/asset)
for g in f.meshes():
 p,idx,u=geometry(f,g)
 a=graph(p,idx)
 print(f.prop(g),len(p),np.unique(a,return_counts=True))
 n=f.get(g,'LayerElementNormal')
 print([(t[0],f.prop(t)[:26]) for t in f.children(n)])
 print([t[0] for t in f.children(g)])
 if len(p)==13924:continue
 for j in set(a):
  s=p[a==j];u1=u[(a==j)[idx].flatten()]
  print(j,len(s),np.round(s.min(0),4),np.round(s.max(0),4),u1.min(0).round(4),u1.max(0).round(4))
print(f.b[-178:])
