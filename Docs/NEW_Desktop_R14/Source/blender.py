"""Build an editable copy of the actual finished shell with its split normals."""
from panels import *
import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
scene=bpy.context.scene
scene.unit_settings.system='METRIC'
red=bpy.data.materials.new('Rosso · clear over pigment')
red.use_nodes=True
bsdf=red.node_tree.nodes.get('Principled BSDF')
for k,v in {'Base Color':(.517,.005,.0038,1),'Metallic':.185,'Roughness':.30,'Coat Weight':.94,'Coat Roughness':.13,'Coat IOR':1.51}.items():
 bsdf.inputs[k].default_value=v
red.diffuse_color=(.535,.006,.0039,1)
a,t,tail=mesh(Path('R14Kit.bytes').read_bytes())
p=a[:,:3];n=a[:,3:6]
m=bpy.data.meshes.new('812 · painted panels and returns')
m.from_pydata(p[:,[0,2,1]].tolist(),[],t[:,::-1].tolist())
assert not m.validate()
m.materials.append(red)
m.polygons.foreach_set('use_smooth',np.ones(len(t),dtype=bool))
m.normals_split_custom_set_from_vertices(n[:,[0,2,1]].tolist())
attr=m.attributes.new(name='R14_return',type='FLOAT',domain='POINT')
attr.data.foreach_set('value',a[:,6].astype('f4'))
m.update()
obj=bpy.data.objects.new('NEW R14 • 812',m);scene.collection.objects.link(obj)
obj.select_set(True);bpy.context.view_layer.objects.active=obj
for k,side in enumerate([-1,1]):
 g=obj.vertex_groups.new(name=('Left' if k==0 else 'Right')+' wing')
 g.add(np.flatnonzero((p[:,0]*side>.759)&(np.hypot(p[:,1]-.317,p[:,2]-1.3577)<.60)).tolist(),1.,'REPLACE')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(Path('NEW_R14_812.blend').resolve()),compress=True)
print(len(m.vertices),len(m.polygons))
