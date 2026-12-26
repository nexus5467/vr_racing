from pathlib import Path
import numpy as np
import hashlib,sys,struct
source=Path(sys.argv[1])
C=529.53394
def clip(P,axis,minimum,sign=1):
 Q=[]
 for A,B in zip(P,P[1:]+P[:1]):
  if (A[axis]-minimum)*sign>=0:Q.append(A)
  if (A[axis]-minimum)*(B[axis]-minimum)<0:Q.append(A+(B-A)*(minimum-A[axis])/(B[axis]-A[axis]))
 return Q
def curb(pts,side,flat):
 x=C+23*side;w=11 if side==0 else 6
 mx=-999
 for tri in pts[(pts[:,:,0].min(1)<x+w)&(pts[:,:,0].max(1)>x-w)]:
  p=clip(clip(list(tri),0,x-w),0,x+w,-1)
  for _,y,z in p:
   road=126.
   if side<0:
    f=np.clip((z-2977.3757)/(3050-2977.3757),0,1)
    f2=np.clip((z-3130)/(3201.3757-3130),0,1)
    road+=6*(f*f*(3-2*f)-f2*f2*(3-2*f2))
   if side>0 and not flat:
    if z<3082:road+=.086*(z-3026)**2/112
    elif z<3126:road+=1.958-.055*(z-3096)
    elif z<3137.2:road+=.055*(3137.2-z)**2/22.4
   mx=max(mx,y-road)
 return mx
print('sha256',hashlib.sha256(source.read_bytes()).hexdigest(),'bytes',source.stat().st_size)
total=0
water=[];rock_count=0;limit=(30000,59000,75000)
groups={k:[] for k in range(6)}
with source.open('rb') as f:
 for i in range(3):
  n,c=struct.unpack('<ii',f.read(8))
  assert n<65536 and 0<c<400000 and c%3==0
  v=np.fromfile(f,'<f4',7*n).reshape(n,7).astype(float)
  t=np.fromfile(f,'<i4',c).reshape(-1,3)
  assert 0<=t.min() and t.max()<n and np.isfinite(v).all()
  assert np.max(abs(np.linalg.norm(v[:,3:6],axis=-1)-1))<.0001
  tag=np.floor(v[:,6]/32)
  assert tag.min()>=0 and tag.max()<=5
  slot=np.floor(v[:,6]%32+.001)
  assert np.all(slot<=31)
  assert np.all(slot[tag>0]<26)
  if i==0:water=v[slot==28,:3]
  rock_count+=int(np.isin(slot[t[:,0]],[0,26,27]).sum())
  for ch in range(6):groups[ch].append(v[tag==ch,:3])
  assert not np.any(np.ptp(np.floor(v[:,6][t]+.001),axis=1))
  total+=len(t)
  assert total<limit[i]
  print('tier',i,'vertices',n,'faces',len(t),'cumulative_faces',total)
  for flat in (False,True):
   p=v[:,:3].copy()
   if flat:
    x,y,z=p.T
    m=(x>541)&(x<560.2)&(z>3047)&(z<3131)&(y<129)
    weight=((y-108)/14).clip(0,1)
    rise=np.where(z<3089,2.408*(z-3026)**2/3136,1.958-.055*(np.minimum(z,3126)-3096))
    p[m,1]-=(rise*weight**2*(3-2*weight))[m]
   tri=p[t]
   a,b,d=tri.transpose(1,0,2)
   area=np.linalg.norm(np.cross(b-a,d-a),axis=1)
   assert area.min()>1e-6
   x=tri[:,:,0];z=tri[:,:,2]
   forbidden=(x.min(1)<561)&(x.max(1)>544)&(z.min(1)<3097)&(z.max(1)>3081)
   assert not forbidden.any()
   fixed=tri[tag[t[:,0]]==0]
   low=fixed[fixed[:,:,1].min(1)<147]
   gap=[float(-curb(low,side,flat)) for side in (-1,0,1)]
   print('flat' if flat else 'jump','gap_intrusions',sum(forbidden),'clearance_m',*[round(g,4) if g<999 else 'outside' for g in gap])
   assert min(gap)>.64
 assert not f.read()
print('rock faces all tiers',rock_count)
# Check six groups of five continuous ribbons, each carried below the fog bank.
sites=[(489.2,127.54,3049.1,-1),(490.7,127.25,3130.76,1),(568.1,121.55,3049.32,-1),
       (573.38,122.84,3096.88,-1),(448.62,125.49,3099.47,-1),(609.37,125.92,3160.45,-1)]
assert len(water)==6*(24+5*22*2*4)
for j,(x,y,z,dz) in enumerate(sites):
 chunk=water.reshape(6,-1,3)[j]
 band=chunk[24:].reshape(5,22,2,4,3)
 height=band[:, :, 0, 0, 1]-band[:, :, 0, 3, 1]
 assert np.all(height>0)
 assert np.allclose(band[:,:-1,:,3,:],band[:,1:,:,0,:],rtol=0,atol=.0002)
 assert np.allclose(band[:,:,0,1,:],band[:,:,1,0,:],rtol=0,atol=.0002)
 assert np.max(abs(chunk[:,0]-x))<5.3
 assert band[:,-1,:,:,1].max()<55 and np.allclose(band[:,0,:,0,1],y+.316,atol=.002)
 assert np.all((band[:,-1,:,3,2]-z)*dz>5)
 print('spillway',j+1,'outlet',x,y,z,'ribbon_drop_m',round(float(height[0].sum()),4))
veil=source.with_name('R163HarborVeil.bytes')
with veil.open('rb') as f:
 n,c=struct.unpack('<ii',f.read(8))
 assert n<=65535 and c%3==0
 g=np.fromfile(f,'<f4',7*n).reshape(-1,7)
 faces=np.fromfile(f,'<i4',c).reshape(-1,3)
 assert not f.read() and faces.min()>=0 and faces.max()<n
 assert np.isfinite(g).all() and g[:,1].max()<116
 assert np.max(np.ptp(np.floor(g[faces,6]),axis=1))==0
 a,b,d=g[faces,:3].transpose(1,0,2)
 assert np.min(np.linalg.norm(np.cross(b-a,d-a),axis=1))>1e-6
 print('veil',hashlib.sha256(veil.read_bytes()).hexdigest(),'bytes',veil.stat().st_size,'vertices',n,'triangles',len(faces))
 print('max veil height',round(float(g[:,1].max()),4),'total faces high',total+len(faces))
def ease(t):
 t=t.clip(0,1);return t*t*(3-2*t)
def ping(t):return 1-abs(t%2-1)
sec=np.linspace(0,390,39001)
phase=ease((ping((sec+0.86)/15)-.07)/.86)
t=((phase-.09)/.82).clip(0,1)
sag=-11.2*t*(1-t)
q=ping((sec+1.9)/13)
lift=10.9*ease((q-.065)/.24)*(1-ease((q-.695)/.24))
stroke=16*ease((q-.31)/.38)-8
assert np.all(lift[np.abs(stroke)<7.99]>10.899)
for ch in range(1,6):
 p=np.vstack(groups[ch])
 a=p.min(0);b=p.max(0)
 if ch in (1,2):
  a[0]+=0 if ch==1 else -85;b[0]+=85 if ch==1 else 0;a[1]-=2.8
  assert a[1]>149.8 and b[1]<160.18
  # Only the inboard station bay is open. Check the cabin and its hanger
  # against the platform lips, central post and lateral portal columns.
  assert a[0]>483.46 and b[0]<575.57
  assert a[2]>3065.65 and b[2]<3075.75
  path=487+85*phase
  over=(path<491.85+2.25)|(path>567.15-2.25)
  assert np.min(sag[over]+p[:,1].min())>152.62
  if ch==1:left=b[2]
  else:
   gap=a[2]-left
   assert gap>1.55
   print('cabin_side_gap_m',round(gap,4),'headroom_above_max_road_m',round(a[1]-132,4))
 else:
  a[2]-=8;b[2]+=8
  assert a[0]>569 and a[2]>3100 and b[2]<3124
  if ch==5:
   b[1]+=10.9;assert b[1]<145 and a[1]>127.99
 print('moving channel',ch,'vertices',len(p),'swept bounds',a.round(3),b.round(3))
print('cycle_s',sec[-1],'samples',len(sec),'max cable speed',round(np.max(abs(np.diff(phase)))*8500,3),'max lift speed',round(np.max(abs(np.diff(lift)))*100,3))


if len(sys.argv)>2:
 root=Path(sys.argv[2])/'NEW_R10'
 cs=(root/'Runtime/R161Harbor.cs').read_text(encoding='utf-8-sig')
 shader=(root/'Resources/R161Harbor.shader').read_text(encoding='utf-8-sig')
 for item in ['(seconds+0.86f)/15f','(seconds+1.9f)/13f','(u-.09f)/.82f','-11.2f*t*(1-t)','new Vector4(85*u,sag,16*stroke-8,10.9f*hoist)','clock+dt,390f','R161Cliffs']:
  assert item in cs,item
 for item in ['channel==5','channel==4 && rest.y<140','i.p.y<129','_R162Travel.y','_R162Travel.w','UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX']:
  assert item in shader,item
 active=root/'Resources/R161Cliffs.bytes'
 assert active.read_bytes()==source.read_bytes()
 assert (root/'Resources/R163HarborVeil.bytes').read_bytes()==veil.read_bytes()
 for item in ('MistVisible','VisibleBatches','R163HarborVeil','R163HarborMist','TotalVisibleTriangles'):
  assert item in cs
 veil_shader=(root/'Resources/R163HarborMist.shader').read_text(encoding='utf-8-sig')
 assert 'UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX' in veil_shader and 'ZWrite Off' in veil_shader
 print('Runtime integration predicates and active asset agree.')
