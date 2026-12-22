from forms import *
def make(i,m,g):
 points=[];indices=[];meta=[]
 def front(rings,shade,border=.02):
  for x,y,z,w,h,angle,side,r in rings:
   n=len(points);uv=ring2(w,h,r,5)
   pos=np.r_[uv,[[0,0]]]
   R=ry(angle)
   if side==2 or side==-2:R=R@rx(-.16)
   verts=np.c_[pos,np.full(len(pos),-border)]@R.T+np.array([x,y,z])
   # The horizontal strip is sampled from a single panoramic rear view.
   sx,sy=(.61,.58) if not side else (.32,.67) if abs(side)!=2 else (.32,.43)
   u=.5-pos[:,0]*sx/w-np.sign(side)*.304
   v=(.51 if abs(side)<2 else .274)+pos[:,1]*sy/h
   points.extend(np.c_[verts*.001,u,v])
   for j in range(len(uv)):indices.extend([n+len(uv),n+(j+1)%len(uv),n+j])
 if i==18:m[:,5]*=-1
 if i:front(m,1,1.5)
 a=np.array(points,dtype='<f4');b=np.array(indices,dtype='<u2')
 if i==18:
  glass=[]
  def p(u,v):
   return [u*(.215-.061*v),.991+.166*v,.713-.059*u*u-.078*v]
  for k in range(16):
   l=k/8-1;r=l+.125
   glass.extend([p(l,0),p(l,1),p(r,0),p(r,0),p(l,1),p(r,1)])
  g=np.array(glass)
 if len(g):
  h=g[:,1:]-np.mean(g[:,1:],axis=0)
  e=np.linalg.svd(h,full_matrices=False)[2][0]
  if e[0]<0:e=-e
  t=h@e;t-=t.min()
  height=t.max();width=max(abs(g[:,0]))*2
  if i==19:height*=1.03
  vert=np.c_[g,g[:,0],t]
 else:
  width=height=0;vert=np.empty((0,5))
 return a,b,vert.astype('<f4'),width,height
if __name__=='__main__':
 d=np.load('Fit.npz')
 with open('R13Windows.bytes','wb') as f:
  for i in range(20):
   p,t,g,w,h=make(i,d['m%d'%i] if i else [],d['g%d'%i] if i else [])
   f.write(struct.pack('<iiiff',len(p),len(t),len(g),w,h))
   f.write(p.tobytes()+t.tobytes()+g.tobytes())
   if i:print(i,round(w,2),round(h,2),np.round(d['m%d'%i][:,5],2))
