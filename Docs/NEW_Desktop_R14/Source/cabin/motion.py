from forms import *
# Channels are explicit vertex attributes so moving pieces never animate the neighbouring console.
channels={}
def mark(g,start,id,point):
 b=g.b
 if not hasattr(b,'marks'):b.marks=[]
 b.marks.append((start,b.n,id))
 ref=g.t+g.R@np.asarray(point)
 channels[id]=ref
def fixtures(t,w,i,m):
 if i==18:
  # Reverse-engineered mount points on the original fork.
  for side in [-1,1]:
   p=topPlate=t.at((side*288,1071,435))
   p.sweep(curve([(0,-28,14),(30*side,0,0),(88*side,107,35),(108*side,125,51)]),6,Edge)
   g=p.at((114*side,125,42),ry(-side*.29))
   g.slab((0,0,0),166,87,26,Black,32,5,5)
   g.rim((0,0,-4),163,84,29,8,3,Edge,5)
  return
 if i==0:
  # Rebuild both movable blades on the existing column.
  for s in (-1,1):
   p=t.at((-381+s*107,819,-30),rx(.26))
   start=t.b.n
   p.slab((0,0,-12),42,181,11,Carbon,20,3,5)
   p.rim((0,0,-14),41,179,18,7,2.3,Metal,4)
   p.slab((0,59,-15),21,3,3,White,1,.4,1)
   if s==1:p.slab((0,59,-15),3,21,3,White,1,.4,1)
   p.bar((-s*55,0,13),(0,0,2),10,Edge)
   mark(p,start,6 if s<0 else 7,(-s*55,0,14))
 if i in (4,5,10):
  for side in [-1,1]:
   a=w.at((side*110,22,49))
   start=w.b.n
   a.slab(O,36,140,10,Carbon,14,3,3);a.rim(-Z,35,139,13,3,2,Metal)
   for j in range(2 if side>0 else 1):
    a.at((0,44,-1.1),rz(pi/2*j)).slab(O,17,2,2,Lamp,.9,.31)
   mark(a,start,6 if side<0 else 7,(0,-15,17))
 # Two hanging pedals and a footwell panel in driver coordinates.
 eye=np.array(m['eye'])[:,3];x,y,z=eye
 if i==0:x,y,z=-384,286,397
 elif i==19:x,y,z=-345,1558,1790
 elif i==17:x,y,z=-406,556,669
 elif i>=13:x,y,z=x,335,632
 else:
  mx=np.array(m['Console_'])[:,3]
  y=mx[1]-[0,548,548,641,492,492,586,573,573,545,492,546,545][i]
  z=mx[2]-104
  # Existing R14 mats stand above the original floor. Preserve the shaft
  # and both pedal pivots as a unit with 17 mm clearance over the ribs.
  if i in (1,3,4,6,7,9,10,12):
   from footwell import fits
   y=fits[i][0]+74
 side=1 if x<0 else -1
 if i!=0:
  # At full throttle the outer edge travels 70.8 mm forward of the datum.
  depth=83 if i in (1,3,4,6,7,9,10,12,13,15,17) else 70
  t.slab((x,y+76,z+depth),372,341,61,Black,31,7)
 for s in [-1,1]:
  pos=(x+(111 if s>0 else -38) if i!=0 else (-266 if s>0 else -394),y+(0 if s>0 else 22),z)
  # Clear the bulge in the 4x4 tunnel at full throttle. Moving the whole
  # local frame keeps the suspension arm and hinge together.
  if i==17 and s>0:pos=(pos[0]-22,pos[1],pos[2])
  a=t.at(pos,rx(-.21));start=t.b.n
  width,h=(54,107) if s>0 else (90,67)
  a.slab(O,width,h,15,Edge,10,3)
  a.slab(-Z*3,width-4,h-5,6,Metal,9,2)
  for ry0 in np.linspace(-h*.33,h*.33,6 if s>0 else 4):a.slab((0,ry0,-5),width-16,6,5,Rim,2.6,.75,1)
  a.bar((0,8,10),(0,142,58),11,Edge)
  mark(a,start,1 if s>0 else 2,(0,142,58))
 if i in (13,15):
  a=t.at((149,604 if i==13 else 526,235))
  a.slab((0,-44,0),45,66,65,Edge)
  start=t.b.n
  a.bar(O,(0,154,-16),8,Metal)
  a.bar((0,123,-13),(0,225,-24),14,Dot)
  a.button((0,214,-38),6,5,Accent)
  mark(a,start,4,O)
 if i==19:
  a=t.at((-142,1940,1669))
  a.slab(O,48,102,81,Black,8,2)
  start=t.b.n
  a.slab((0,0,-15),39,59,19,Metal,9,3)
  a.slab((0,0,-19),36,50,11,Rim,7,2)
  for k in (-1,1):a.slab((0,k*13,-20),14,2,2,White,1,.3,1)
  mark(a,start,10,O)
def record(t):
 a=t.b.finish()
 if a is None:return None
 v,f,n,k=a
 ids=np.zeros(len(v),np.uint8)
 for start,end,id in getattr(t.b,'marks',[]):ids[start:end]=id
 return v,f,n,k,ids
