from forms import *
from softtrim import roll
from scipy.interpolate import PchipInterpolator
patterns=json.loads(Path("tailor.json").read_text())
def cove(g,ctrl,rad,tone,flat=1,hint=X):
 t=np.linspace(0,1,29)
 pts=PchipInterpolator(np.linspace(0,1,len(ctrl)),ctrl)(t)
 profile=PchipInterpolator(np.linspace(0,1,len(rad)),rad)(t)
 g.sweep(pts,profile,tone,20,hint=hint,flat=flat)
 return pts,profile
def cord(p,r,w,direction=1):
 # Follow a generator of the actual tessellated ellipse.
 ds=norm(np.gradient(p,axis=0))
 u=norm(np.cross(X,ds))
 v=np.cross(ds,u)*w
 return p+r[:,None]*(u*.80901699*direction-v*.58778525)
def seat(g,i):
 # Frame at the base of the backrest, Z towards the pedals.
 trail=i==17
 width=440 if i==15 else 393
 tilt=-.271 if trail else -.37
 spring=Trim if trail else Velvet
 u=g.at(O,rx(tilt))
 def pad(tool,pos,w,h,d,m,r,s=0):
  if w>=170:roll(tool.at(pos,ry(pi)),i,O,w,h,d,m,r,7,5,s)
  else:tool.at(pos,ry(pi)).slab(O,w,h,d,m,r,7,4,s)
 # Tapered moulded back and folded shoulder support.
 strips=[]
 for y,w,depth,front,r in [(-36,.83,83,27,23),(-15,.94,121,34,35),(90,.98,115,23,33),(245,.90,93,8,28),(396,1.02,94,9,28),(467,.99,96,14,36),(511,.80,93,12,37),(525,.57,74,4,28)]:
  rc=ring2(w*width,depth,r,4)
  strips.append(np.c_[rc[:,0],np.full(len(rc),y),front-depth/2-rc[:,1]])
 u.loft(strips,Hide if trail else Carbon)
 pad(u,(0,253,29),width*.79,502,56,Hide,42)
 for j in range(6):
  pad(u,(0,82+j*64,51-8*sin(j*.55)),width*(.65-.054*sin(j*.55)),62,42,spring,16,-5)
 for h in [-1,1]:
  a=u.at(O,ax(X*h,Y,Z))
  pt,r=cove(a,[(width*.35,13,39),(width*.399,86,84),(width*.396,173,64),(width*.366,293,62),(width*.422,397,71),(width*.39,455,43),(width*.289,492,24)],[18,45,38,37,45,32,14],Rim,1.47)
  a.sweep(cord(pt,r,1.47),2.7,Accent,7,hint=X)
  a.seam(cord(pt,r,1.47)-6*X-3*Z,1.2)
  pad(u,(h*76,449,36),97,47,20,Edge,16)
  pad(u,(h*76,449,38),82,34,12,Black,14)
  for yy in (440,458):pad(u,(h*76,yy,40),54,3,9,Accent,1.4)
  a.bar((68,492,-21),(68,586,-17),8,Metal)
 pad(u,(0,607,48),255 if trail else 232,160,135,Hide,48,8)
 pad(u,(0,606,62),196,117,40,spring,35,7)
 for h in [-1,0,1]:pad(u,(h*15,607,64),6,24,5,Accent,2)
 # Seat base, inset cushions and side bolsters.
 b=g.at((0,0,188),rx(pi/2-.074))
 roll(b,i,(0,0,-27),width,452,132,Hide,59,17,4)
 b.slab((0,0,74),width*.91,433,44,Black,31,9,3)
 for j in range(5):roll(b,i,(0,146-j*78,-46),width*.68,76,45,spring,19,9,3,-6)
 for h in [-1,1]:
  a=g.at(O,ax(X*h,Y,Z))
  pt,r=cove(a,[(width*.35,37,-2),(width*.394,64,111),(width*.412,79,262),(width*.39,68,365),(width*.34,18,405)],[20,42,40,37,14],Rim,1.19)
  a.sweep(cord(pt,r,1.19,-1),2.24,Accent,7)
  a.bar((width*.476,-32,14),(width*.535,-32,14),39,Edge,24)
  a.bar((width*.535,-32,14),(width*.545,-32,14),30,Black,22)
  a.bar((width*.542,-32,14),(width*.548,-32,14),19,Metal,18)
def trim(t,i):
 if str(i) not in patterns:return
 pat=patterns[str(i)]
 for sign in (-1,1):
  # Seal on the inside edge of the existing glass. Keep all profiles outside the sight line.
  pts=np.array(pat['left' if sign<0 else 'right'])
  pts=pts[abs(pts[:,0]).argmax():]
  if len(pts)<2:continue
  dist=np.r_[0,np.cumsum(np.linalg.norm(np.diff(pts,axis=0),axis=1))]
  line=PchipInterpolator(dist,pts,axis=0)(np.linspace(0,dist[-1],33))
  line+=np.array([-sign*2,-3,-5])
  t.sweep(line,8.2,Black,10,hint=X)
  t.sweep(line+np.array([sign*9,-4,-7]),8.6,Velvet,10,hint=X)
  t.sweep(line+np.array([-sign*3,-4,-5]),1.4,Edge,6,hint=X)
  if i==0:
   x=-377 if sign<0 else 430
   for side in (-1,1):
    seam=curve([(x+side*124,343,-362),(x+side*126,349,-242),(x+side*129,446,-143),(x+side*113,478,-47)],18)
    t.sweep(seam,2.18,Accent,7)
    back=curve([(x+side*127,383,-435),(x+side*137,514,-563),(x+side*127,629,-653),(x+side*119,768,-694)],17)
    t.sweep(back,1.83,Stitch,6,hint=X)
  elif i<13:
   rows=np.array(pat['seat'])
   rows=rows[abs(rows[:,0]-rows[0,0])<11]
   bases=rows[rows[:,4]<68];backs=rows[rows[:,4]>=68]
   x=sign*rows[0,0];base=bases[:,1].mean()
   for side in (-1,1):
    g=t.at((x,0,0),ax(X*side,Y,Z))
    coords=np.c_[bases[:,3]*.5+17,bases[:,1]+29,bases[:,2]]
    coords=np.vstack([coords[0]-[11,25,36],coords,coords[-1]+[-4,-22,34]])
    body,r=cove(g,coords,[9,32,35,30,8],Hide if i in [1,9,3] else Velvet,1.36)
    g.sweep(cord(body,r,1.36,-1),2.15,Accent,7)
    outline=np.c_[backs[:,3]*.5+24,backs[:,1],backs[:,2]+23]
    outline=np.vstack([outline[0]+[-2,-50,0],outline,outline[-1]+[-21,61,-41]])
    body,r=cove(g,outline,[12,39,35,35,41,14],Rim,1.33)
    g.sweep(cord(body,r,1.33),2.45,Accent,7,hint=X)
    g.sweep(cord(body,r,1.33)-5*X-3*Z,1.04,Stitch,5,hint=X)
  else:
   x=sign*pat['box'][0][0]
   seat(t.at((x,684,-7) if i==17 else (x,430,-73)),i)
  # Inboard release and stalk.
  width=236 if i==0 or i==15 else 209 if i>=13 else rows[0,3]*.72
  if i==0:y,z=395,-409
  elif i>=13:y,z=(727,89) if i==17 else (478,2)
  else:y,z=base+33,bases[0,2]+58
  buckle=t.at((x-sign*width,y,z),rx(.97))
  buckle.slab(O,38,55,74,Rim,9,4)
  buckle.slab(-Z*3,32,17,7,Red,4,1.6)
  buckle.slab((0,-15,-2),21,6,4,Black,2)
