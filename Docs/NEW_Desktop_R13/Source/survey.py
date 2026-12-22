from scan import *
def chunks(v,f):
 from scipy.sparse import coo_matrix
 from scipy.sparse.csgraph import connected_components
 u,inv=np.unique(np.round(v,5),axis=0,return_inverse=True)
 a=inv.reshape(-1)[f]
 h=coo_matrix((np.ones(a.size),(a.ravel(),np.roll(a,1,1).ravel())),(len(u),len(u)))
 _,lab=connected_components(h,directed=False)
 x=lab[a[:,0]]; order=np.argsort(x);m=x[order]
 for ind in np.split(order,np.where(np.diff(m)!=0)[0]+1):
  if not len(ind):continue
  t=f[ind];q=v[np.unique(t)]
  yield (q.min(0)+q.max(0))/2,np.ptp(q,axis=0),t
def show(i):
 e,r=load(i);eye=e[:,3]
 print('car',i,eye.round(3))
 for key,(x,t,m,slots,v) in r.items():
  if x is None:continue
  if i==0:
   if key not in ('Shift_Blades','Pedals_Buckles','Transmission_Buttons','wipers_car'):continue
  elif i<=12:
   if key not in ['Body','Near'] and not key.endswith('_Cabin'):continue
  elif not ('Door' in key or 'Mirror' in key or 'Glass_F' in key or 'Window_F' in key or key.endswith('_Body') or key=='Body_Front'):continue
  for j,tri in enumerate(t):
   if not tri.size:continue
   if 'Glass_F' in key or 'Window_F' in key:print(key,j,bounds(x[tri.ravel()]))
   for c,s,f in chunks(x,tri):
    a,y,z=c;dx,dy,dz=s
    if i==0 and max(s)<.025:continue
    if i>0:
     if (y<eye[1]-.3 or z<eye[2]+.08 or z>eye[2]+1.36 or a>.25 or max(s)<.064 or max(s)>2.36):continue
     if i<=12 and not (a<-.65 and y>eye[1]-.23 or abs(a)<.28 and y>eye[1]-.055 or j<len(slots) and 'Canopy' in slots[j] or dy<.045 and dx>.24):continue
    print(key,j,len(f),' '.join(str(round(b*1000)) for b in np.r_[c,s]))
if __name__=='__main__':
 for i in [0,1,4,13,15,17,19]:show(i)
