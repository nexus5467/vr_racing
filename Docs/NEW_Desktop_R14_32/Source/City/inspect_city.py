import numpy as np,struct,sys,pathlib,collections
root=pathlib.Path(sys.argv[1])/'NEW_R10/Resources'
def meshes(name,kind=True):
 with (root/(name+'.bytes')).open('rb') as f:
  while b:=f.read(4):
   k=struct.unpack('<i',b)[0] if kind else -1
   v,t=struct.unpack('<ii',(b'' if kind else b)+f.read(8 if kind else 4))
   m=np.frombuffer(f.read(v*28),dtype='f4').reshape(-1,7)
   f.seek(t*4,1)
   yield k,m
a=[(k,m) for k,m in meshes("R10Places") if m[:,0].max()>1100]
# Measurements reproduce R172City.Fit on the packed source geometry.
line=np.fromfile(root/'R164Line.bytes',dtype='<f4',count=612*5,offset=4).reshape(-1,5)
v=line[:,:3]
assert len(v)==612
minimum=475-87-55
margin=minimum-np.linalg.norm(line[:,[0,2]]-[1400,372],axis=1)
assert margin.min()>100
print('Centreline samples',len(v),'minimum XZ ridge exclusion radius',minimum,'m, clearance',round(margin.min(),3),'m')
total=0
for tag,group,expected in [(0,24,486),(5,4,216)]:
 panels=[]
 maxSize=0
 for k,m in a:
  if k!=tag:continue
  ii=np.flatnonzero(m[:,6].astype(int)==26)
  if not len(ii):continue
  assert len(ii)%group==0
  pieces=ii.reshape(-1,group)
  assert np.all(np.diff(pieces,axis=-1)==1)
  maxSize=max(maxSize,len(m)+16*len(pieces))
  panels.extend(m[pieces[:,:4]])
 g=np.asarray(panels)
 n=g[:,0,3:6]
 assert np.max(np.abs(n[:,1]))<.05
 right=np.stack((-n[:,2],n[:,1]*0,n[:,0]),axis=1)
 centre=(g[:,0,:3]+g[:,2,:3])/2
 delta=g[:,:,:3]-centre[:,None,:]
 x=np.einsum('ijk,ik->ij',delta,right)
 width=np.abs(x[:,0]*2)
 height=np.abs(delta[:,0,1])*2
 assert np.all((width>.3)&(width<2)&(height>.6))
 f=(x>0).astype(int)+2*(delta[:,:,1]>0)
 assert np.all(np.sort(f,axis=1)==np.arange(4))
 assert len(g)==expected and maxSize<65536
 error=np.max(np.abs(np.einsum('ijk,ik->ij',delta,n)))
 assert error<.001
 # Test the local eye offset for two eye positions. Test the perspective
 # denominator independently from room shading and the renderer.
 for eye in (-.032,.032):
  viewer=centre+n*8+right*eye
  direction=viewer-centre
  direction/=np.linalg.norm(direction,axis=1,keepdims=True)
  ray=(direction*right).sum(-1)/(.52+.56*np.abs((direction*n).sum(-1)))
  assert np.isfinite(ray).all() and (eye*ray>0).all()
 print('Tag',tag,'panes',len(g),'width',round(float(width.min()),3),round(float(width.max()),3),
       'height',round(float(height.min()),3),round(float(height.max()),3),
       'largest updated tile',maxSize,'coplanarity error mm',round(float(error)*1000,4))
 total+=len(g)
print('Frame triangles',total*20,'ridge triangles',2*448*6*2,'index budget OK')
