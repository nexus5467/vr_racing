from utility import *
from occlusion import ambient
import bpy,struct,sys
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene;scene.unit_settings.system='METRIC'
mask=json.loads(Path('mask_back.json').read_text())
mats=[]
for label,hx in zip(labels,'39312b 16191e b7402b b3bac5 535b63 060709 674632 e2c299 24252d c1d3e9 d93a27 4eaed5 733523 28272a cccac6 814d33 17191d 253644 b89564 28252a'.split()):
 m=bpy.data.materials.new(label)
 m.diffuse_color=tuple((int(hx[k:k+2],16)/255)**2.2 for k in (0,2,4))+(1,)
 mats.append(m)
report=['id,vertices,triangles,edges,unpaired_edges,profile']
with Path('R14Rear.bytes').open('wb') as f:
 f.write(b'REA1')
 for i in range(20):
  result=make_back(i)
  if result is None:f.write(bytes(20));continue
  v,tri,n,mt=result
  ao=ambient(v,tri,n)
  cfg=mask.get(str(i),{'ranges':[],'count':0,'slot':0})
  f.write(struct.pack('<iiiii',len(v),tri.size,cfg['count'],cfg['slot'],len(cfg['ranges'])))
  f.write(np.array(cfg['ranges'],dtype='<i4').tobytes())
  verts=np.zeros((len(v),17),'u1')
  verts[:,:12]=(v*.001).astype('<f4').view('u1').reshape(-1,12)
  verts[:,12:15]=np.rint(n*127).astype('i1').view('u1')
  verts[:,15]=mt;verts[:,16]=ao
  assert np.isfinite(v).all() and tri.max()<len(v) and tri.min()>=0
  edges=np.sort(np.stack((tri,np.roll(tri,1,1)),axis=2).reshape(-1,2),axis=1)
  _,c=np.unique(edges,axis=0,return_counts=True)
  assert (c==2).all()
  f.write(verts.tobytes());f.write(tri.astype('<u2').tobytes())
  profile='bench' if i in bench else 'open GT' if i==0 else 'rear divider' if i in (4,10) else 'bracing' if i!=17 else 'cab'
  print(i,len(v),len(tri),profile)
  report.append(f'{i},{len(v)},{len(tri)},{len(c)},0,{profile}')
  m=bpy.data.meshes.new('%02d %s'%(i,profile))
  m.from_pydata((v[:,[0,2,1]]*.001).tolist(),[],tri[:,::-1].tolist())
  assert not m.validate()
  for mat in mats:m.materials.append(mat)
  m.polygons.foreach_set('material_index',mt[tri[:,0]].astype(np.int32))
  m.polygons.foreach_set('use_smooth',np.ones(len(tri),dtype=bool))
  m.normals_split_custom_set_from_vertices(n[:,[0,2,1]].tolist())
  a=m.attributes.new(name='R14_AO',type='FLOAT',domain='POINT')
  a.data.foreach_set('value',ao.astype('f4')/255)
  m.update()
  obj=bpy.data.objects.new(m.name,m)
  scene.collection.objects.link(obj)
  k=len(report)-2;obj.location=(2.25*(k%4),2.4*(k//4),0.)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path('NEW_R14_Rear.blend').resolve()),compress=True)
Path('Back.csv').write_bytes(('\n'.join(report)+'\n').encode())
