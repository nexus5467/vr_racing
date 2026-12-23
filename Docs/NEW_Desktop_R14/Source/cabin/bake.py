"""Build the R14.4 front cabin meshes, steering sets, contact field and editable Blender file."""
import bpy
from special import *
from occlusion import ambient,volume
names=['812','Fastback','Drag','Electric','Hyper','Mid','Pocket','Rally','Saloon','Targa','Track','V12','Wide','86 Drift','86 Stock','34 Race','34 Stock','4x4','Bike','Truck']
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene;scene.unit_settings.system='METRIC'
materials=[]
for label,hx in zip(labels,'232631 11141c bd4730 b0b9bf 4c5761 07090b 886246 d7ae7d 2b2e33 bcdcee ea4027 4eaed5 885132 19191d e7ded6 4a3733 15191f 253644 b89564 30323a'.split()):
 m=bpy.data.materials.new(label)
 m.diffuse_color=tuple((int(hx[j:j+2],16)/255)**2.2 for j in (0,2,4))+(1,)
 m.metallic=float(label in ('Titanium','Satin','Bronze'));m.roughness=.28 if m.metallic else .57
 materials.append(m)
report=[]
from handwheel import styles
import canopy,footwell
donors=np.load('contact.npz')
detail=['id,original_vertices,canopy_vertices,canopy_triangles,footwell_vertices,footwell_triangles,contact_triangles,mean_AO,p90_AO']
def add_canopy(parts,i):
 g=Tool();footwell.draw(g,i)
 floor_count=g.b.n
 floor_triangles=sum(len(f) for f in g.b.f)
 canopy.draw(g,i)
 v,f,n,k=g.b.finish()
 old,tri,ns,mt,tag=parts[0]
 parts[0]=(np.vstack([old,v]),np.vstack([tri,f+len(old)]),np.vstack([ns,n]),np.r_[mt,k],np.r_[tag,np.zeros(len(v),np.uint8)])
 assert len(old)+len(v)<65535
 return len(old)+floor_count,len(v)-floor_count,len(f)-floor_triangles,floor_count,floor_triangles
def compilePart(f,i,index,p,collection):
 if p is None:f.write(bytes(8));return 0
 v,faces,n,k,tag=p
 if index==0 and i in styles:
  base=donors['v%d'%i].astype(float)/4;surface=donors['f%d'%i]
  ao=ambient(v,faces,n,(base,surface))
  detail.append(','.join(map(str,(i,*sizes,len(surface),round(ao.mean()/255,4),round(np.percentile(ao,90)/255,4)))))
 else:ao=ambient(v,faces,n)
 print('ao',i,index,len(v),round(np.mean(ao),2),sorted(set(map(int,tag))),flush=True)
 name=names[i]+(' moving' if index else ' cabin')
 mesh=bpy.data.meshes.new(name)
 mesh.from_pydata((v[:,[0,2,1]]*.001).tolist(),[],faces[:,[0,2,1]].tolist())
 if mesh.validate(verbose=False):raise ValueError('invalid '+name)
 for m in materials:mesh.materials.append(m)
 mesh.polygons.foreach_set('material_index',k[faces[:,0]].astype(np.int32))
 mesh.polygons.foreach_set('use_smooth',np.ones(len(faces),dtype=bool))
 mesh.normals_split_custom_set_from_vertices(n[:,[0,2,1]].tolist())
 for key,values in [('R13_Shadow',ao/255.),('R13_Response',tag)]:
  a=mesh.attributes.new(name=key,type='FLOAT',domain='POINT')
  a.data.foreach_set('value',values.astype('f4'))
 mesh.update()
 obj=bpy.data.objects.new(name,mesh);collection.objects.link(obj)
 offset=np.array([(i%4-1.5)*2.6,(i//4)*2.5,0.0])
 obj.location=offset
 if index:
  from mathutils import Matrix
  mx=np.eye(4);mx[:3]=mounts[i]['handle' if i==18 else 'Steering_Wheel']
  mx[:3,3]*=.001
  if i<=12:mx[1,3]-=[0,.040,.042,.006,.016,.028,.054,.019,.024,.044,.009,.044,.035][i]
  # Orthonormal shaft frame mirrors the rigid runtime mount.
  if i!=18:
   U,_,V=np.linalg.svd(mx[:3,:3])
   mx[:3,:3]=U@V
  mx=mx[[0,2,1,3]][:,[0,2,1,3]]
  mx[:3,3]+=offset;obj.matrix_world=Matrix(mx.tolist())
 # Float positions in metres, normals in signed bytes, one surface index, 16-bit triangle indices.
 f.write(struct.pack('<ii',len(v),faces.size))
 packed=np.empty((len(v),18),'u1')
 packed[:,:12]=(v*.001).astype('<f4').view('u1').reshape(-1,12)
 packed[:,12:15]=np.rint(n*127).astype('i1').view('u1')
 packed[:,15]=k;packed[:,16]=ao;packed[:,17]=tag
 q=(v*.001).astype(np.float32)
 assert np.min(np.linalg.norm(np.cross(q[faces[:,1]]-q[faces[:,0]],q[faces[:,2]]-q[faces[:,0]]),axis=1))>0,name
 f.write(packed.tobytes());f.write(faces.astype('<u2').tobytes())
 return len(faces)
with open('R14Cabins.bytes','wb') as f,open('R14Field.bytes','wb') as field:
 f.write(b'CAB3');f.write(struct.pack('<i',20))
 for i,name in enumerate(names):
  col=bpy.data.collections.new('%02d '%i+name);scene.collection.children.link(col)
  parts=make(i)
  if i in styles:sizes=add_canopy(parts,i)
  pivots=np.array([channels.get(k,O) for k in range(15)])
  f.write((pivots*.001).astype('<f4').tobytes())
  volume(field,i,parts,mounts[i])
  r=[compilePart(f,i,j,p,col) for j,p in enumerate(parts)]
  print(name,r);report.append('%02d,%s,%d,%d'%(i,name,*r))
Path('Driver.csv').write_bytes(('\n'.join(detail)+'\n').encode())
Path('triangles.csv').write_text('index,name,cabin_triangles,steering_triangles\n'+'\n'.join(report)+'\n')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path('NEW_R14_Seats.blend').resolve()),compress=True)

from handwheel import offsets,thickness,stations,sides
dimensions={i:{'start':start,'stations':stations,'sides':sides,'diameter_mm':thickness[i]} for i,start in offsets.items()}
Path('sections.json').write_bytes(json.dumps(dimensions,indent=2).encode())
