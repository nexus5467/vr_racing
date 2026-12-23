"""Rear cabin tailoring, millimetres, +Y up, +Z forward."""
from forms import *
# width, cushion top, cushion front edge, back at seat level, shoulder height,
# side sill height, shelf height, original shelf rear edge, seats, recline
bench={
 1:(1194,535,-651,-918,904,937,998,-1542,2,.305),
 3:(1314,600,-686,-1030,998,940,1012,-1564,3,.361),
 6:(1030,623,-670,-1047,1006,901,1009,-1414,2,.331),
 7:(1262,578,-568,-938,972,944,1000,-1455,3,.328),
 9:(1056,496,-664,-895,829,851,882,-1424,2,.313),
 12:(1056,496,-664,-895,829,851,882,-1424,2,.313)}
front={1:(370,445,-542,980,-716),3:(370,511,-391,1051,-550),6:(310,534,-444,1025,-616),7:(360,492,-439,1034,-608),9:(340,410,-564,926,-755),12:(340,410,-564,926,-755)}
flip=ax(X,Y,-Z)
def top(t,origin):return t.at(origin,rx(pi/2))
def facing(t,origin,tilt=0):return t.at(origin,rx(-tilt)@flip)
def seam(t,points,r=.92,material=Stitch):
 t.sweep(points,r,material,6,hint=Z)
def strip(t,a,b,width,thick,mat):
 a=np.array(a); b=np.array(b)
 z=norm(b-a);u=norm(np.cross(Y,z)) if abs(z[1])<.95 else X
 if abs(np.dot(z,u))>.001:u=norm(u-z*(z@u))
 basis=ax(u,np.cross(z,u),z)
 t.at(a,basis).slab(O,width,thick,np.linalg.norm(b-a),mat,min(thick*.46,width*.21),.52,2)
def strap(t,path,width=41):
 # Follow the over-shoulder drop and buckle anchor with a rounded woven belt.
 p=np.array(path,dtype=float);ds=norm(np.gradient(p,axis=0))
 u=norm(np.cross(ds,Z));p2=norm(np.cross(ds,u))
 ring=ring2(width,3.5,1.68,2)
 t.loft(p[:,None]+ring[None,:,0:1]*u[:,None]+ring[None,:,1:]*p2[:,None],Rim)
 for sign in (-1,1):
  t.sweep(p+u*sign*(width*.5-2),1.83,Edge,5,hint=Z)
def grille(t,where,r=65):
 u=t.at(where)
 u.button(O,r,12,Black,32)
 u.washer(-Z*3,r+1,7,3,Edge,36)
 u.button(-Z*2,r-5,6,Mesh,32)
 for y in np.linspace(-.74,.74,10):
  u.slab((0,y*r,-3.4),2*(r-8)*np.sqrt(1-y*y),1.94,2.1,Rim,.6,.25,1)
def seamring(g,w,h,r,z,m=Stitch):
 g.rim((0,0,z),w,h,r,1.7,1.45,m,4)
def tuft(g,a,b,material):
 # A shallow cushion between the two families of diagonally sewn seams.
 # The visible grid closes onto a single hidden cap below its perimeter.
 x,y=np.meshgrid(np.linspace(-a,a,1+int(2*a/7)),np.linspace(-b,b,1+int(2*b/7)))
 height=np.ones_like(x)
 for sign in [-1,1]:
  height*=np.abs(np.sin(pi*(y+sign*x+a+b-22)/57))
 fade=np.clip(np.minimum(a-abs(x),b-abs(y))*.14,0,1)
 v=np.stack((x,y,-5.3-5.7*height*fade),axis=2).reshape(-1,3)
 n=x.shape[1];k=np.arange(x.size).reshape(x.shape);j=k[:-1,:-1].ravel()
 edges=np.r_[k[0,:-1],k[:-1,-1],k[-1,:0:-1],k[:0:-1,0]]
 cap=np.tile([0.,0.,4.],(1,1))
 fs=np.vstack((np.c_[j,j+n,j+1],np.c_[j+1,j+n,j+n+1],np.c_[edges,np.roll(edges,-1),np.full_like(edges,x.size)]))
 g.b.save(np.vstack([v,cap])@g.R.T+g.t,fs if np.linalg.det(g.R)>0 else fs[:,::-1],material)
def quilting(g,w,h,material,count=4,diamonds=False):
 # g faces out of the upholstery. Its local -Z is towards the viewer.
 g.slab(O,w,h,38,material,28,7,5)
 if not diamonds:
  depth=(h-24)/count
  for j in range(count):
   y=(j-(count-1)*.5)*depth
   g.slab((0,y,-7.5),w-27,depth-2.7,25,material,13,4.7,4,1.3)
   if j<count-1:g.slab((0,y+depth*.5,-4.2),w-59,1.4,4,Stitch,.54,.13,1)
 else:
  g.slab(-Z*5,w-16,h-16,15,material,21,4,5)
  seamring(g,w-48,h-48,11,-5.4,Hide)
  # Sloped French seams, clipped to the insert.
  x0=w*.5-26;y0=h*.5-26
  tuft(g,x0,y0,material)
  for sign in [-1,1]:
   for b in np.arange(-x0-y0+22,x0+y0-15,57):
    l=max(-x0,-y0-b);r=min(x0,y0-b)
    if r-l<13:continue
    g.bar((sign*l,b+l,-5.8),(sign*r,b+r,-5.8),1.16,Rim,5)
    g.bar((sign*l,b+l+1.3,-6.2),(sign*r,b+r+1.3,-6.2),.58,Stitch,5)
 seamring(g,w-10,h-10,25,-2)
def speakerdeck(t,y,frontZ,backZ,width,side,trim,concert=True):
 # Fabric parcel shelf on the inner face of the rear window.
 depth=frontZ-backZ
 g=top(t,(0,y,.5*(frontZ+backZ)))
 g.slab(O,width,depth,38,Velvet,39,9,4)
 g.slab((0,depth*.5-12,-5),width-37,31,24,Hide,13,5)
 g.slab((0,depth*.5-26,-6),width-67,3,6,trim,1,.3)
 if concert:
  for u in (-1,1):grille(g,(u*width*.308,5,-3),min(76,depth*.282))
 for k in range(4):
  g.slab((0,-depth*.33+k*8,-2),width*.344,4,3,Black,1.5,.41)
 if depth>227:
  for sign in [-1,1]:
   a=g.at((sign*width*.162,depth*.23,0))
   a.slab(-Z*5,62,39,8,Edge,7,2);a.slab(-Z*6,49,24,6,Black,6,2)
   a.bar((-17,0,-8),(17,0,-8),3.4,Metal)
def quarter(t,sign,w,y,frontZ,backZ,sill,mat):
 # Tuck a padded inner side panel beneath each quarter window.
 c=sign*(w*.5+26);depth=frontZ-backZ
 g=t.at((c,(sill+y-165)*.5,(frontZ+backZ)*.5),ax(Z*sign,Y,X*sign))
 ht=sill-y+165
 g.slab(O,depth,ht,105,Velvet,41,9,4)
 g.slab(-Z*15,depth-36,ht-38,38,Hide,35,9,4)
 g.slab((0,ht*.5-51,-25),depth-44,89,43,mat,25,6,4)
 g.slab((0,ht*.5-84,-27),depth-93,2.6,5,Stitch,1,.5)
 g.slab((0,-20,-31),depth*.72,110,45,Rim,29,8,4)
 g.slab((0,-19,-36),depth*.68,73,23,Trim,24,5,4)
 g.slab((0,-57,-51),depth*.63,38,51,Hide,16,5,4)
 g.slab((0,ht*.5-7,-18),depth-60,21,51,Black,7,2)
 if depth>408:
  grille(g,(sign*depth*.294,-ht*.302,-26),39)
def seatback(t,i,sign):
 x,y,z,y1,z1=front[i]
 center=(x*sign,y*.58+y1*.42,z*.58+z1*.42-31)
 q=t.at(center,rx(-np.arctan2(z-z1,y1-y)))
 w=298 if i==6 else 346
 q.slab(O,w,362,59,Rim if i in [7,12] else Hide,51,10,5,12)
 q.rim((-0,0,-1),w-30,326,46,12,2.5,Edge,4)
 q.slab((0,-49,-17),w-52,174,39,Velvet,21,5,4)
 q.slab((0,39,-19),w-72,21,31,Black,9,3)
 q.slab((0,28,-25),w-65,19,29,Hide,9,3)
 q.slab((0,26,-25.7),w-77,1.5,4,Stitch,.63,.3,1)
def benchseat(t,i):
 w,y,z,b,topY,sill,deck,tail,count,tilt=bench[i]
 h=(topY-y)/cos(tilt)
 d=z-b
 ztop=b-sin(tilt)*h
 classic=i in (1,9)
 race=i in (7,12)
 decoration=Wood if classic else Carbon if race else Edge
 material=Trim if classic else Velvet if race else Dot
 # One continuous base, wrapped over the front roll and into the wheel arches.
 seat=top(t,(0,y-27,(b+z)*.5))
 seat.slab(O,w,d+47,151,Hide,49,16,6)
 seat.slab((0,d*.5+5,27),w-22,49,59,Rim,21,7)
 seat.slab((0,d*.5+9,24),w-48,9,21,Trim,4,1)
 back=facing(t,(0,y,b),tilt)
 back.slab((0,h*.5,17),w*.982,h+115,121,Hide,58,17,6)
 back.slab((0,h+6,-4),w*.965,68,92,Rim,30,9,5)
 back.slab((0,h+4,-7),w*.90,4,8,Stitch,1.7,.72)
 width=(w-100)/count
 for j in range(count):
  x=(j-(count-1)*.5)*width
  cushion=seat.at((x,0,-34))
  quilting(cushion,width-56,d-12,material,4,classic)
  rest=back.at((x,h*.487,-21))
  quilting(rest,width-58,h*.875,material,5,classic)
  # Rounded lumbar side supports and seat bottom edges.
  for sign in (-1,1):
   rel=x+sign*(width*.5-21)
   back.slab((rel,h*.47,-32),53,.923*h,89,Hide,24,11,6)
   back.slab((rel-sign*12,h*.463,-33),2,h*.73,7,Stitch,.9,.42)
   seat.slab((rel,0,-46),50,d-21,71,Hide,24,11,6)
   seat.slab((rel-sign*11,0,-47),1.9,d-76,6,Stitch,.79,.38)
  # Detachable head restraints and paired shafts.
  low=classic or i==12
  offset=72 if low else 28
  pod=back.at((x,h+(83 if low else 91),-offset))
  headWidth=min(222,width*.64);headHeight=93 if classic or i==12 else 129
  for a in [-56,56]:
   pod.bar((a,-86,offset+5),(a,28,offset+5),6,Metal)
   pod.bar((a,-62,offset+5),(a,-45,offset+5),13,Black)
  pod.slab((0,11,-10),headWidth,headHeight,99,Hide,37,13,6)
  # A rolled edge and padded centre keep the front free of hard facet highlights.
  rings=[]
  for inset,depth in [(20,-20.6),(13,-20.24),(7,-19.4),(4,-18),(1,-15),(0,-11),(1,5)]:
   loop=ring2(headWidth-27-2*inset,headHeight-22-2*inset,max(27-inset,2),6)
   rings.append(np.c_[loop,np.full(len(loop),depth)]+[0,10,0])
  pod.loft(rings,material)
  pod.rim((0,10,-20.6),headWidth-39,headHeight-31,22,5,1.75,Stitch,4)
  if race:
   for k in (-1,0,1):pod.at((x*0+k*12,12,-21.7),rz(-.38)).slab(O,5,21,4,Accent,1.81,.58)
  if j==0 or j==count-1:
   sign=1 if x>0 else -1
   a=x+sign*(width*.5-23)
   anchor=x-sign*width*.28
   p=np.array([[a,h+9,-11],[a,h-8,-47],[a-sign*6,h-55,-53],[a-sign*15,h*.57,-54],[a-sign*28,48,-55],[a-sign*42,7,-62]])
   strap(back,p,35)
   back.slab((a,h-42,-58),51,20,18,Edge,6,1.4)
   back.slab((a,h-44,-59),36,9,10,Rim,3,1)
   buck=top(t,(anchor,y+32,b+52))
   buck.slab(O,39,58,65,Rim,8,3)
   buck.slab((-1,14,-3),29,18,11,Red,4,1)
   buck.slab((0,-10,-1),25,6,8,Black,2)
 for sign in [-1,1]:
  quarter(t,sign,w,y,z+134,ztop-68,sill,decoration)
  seatback(t,i,sign)
  top(t,(sign*(w*.5-10),y+2,b+d*.52)).slab(O,87,d+44,135,Hide,36,12,5)
  back.slab((sign*(w*.5-29),.47*h,-14),85,h+30,123,Hide,36,10,5)
 # Upholstered heel between the head restraint stems and the rear glass.
 front_edge=ztop-(53 if classic or i==12 else 36)
 speakerdeck(t,deck,front_edge,tail,min(1168,w*.976),0,decoration,True)
 bridge=facing(t,(0,.5*(deck+topY)-16,front_edge+8))
 bridge.slab(O,w*.966,deck-topY+37,81,Velvet,18,5,4)
 bridge.slab((0,(deck-topY)*.5,-4),w*.932,12,19,Hide,5,2)
 # Carpet and center tunnel link the rear bench to the front cabin.
 top(t,(0,y-167,z+135)).slab(O,w+74,510,57,Velvet,41,9)
 top(t,(0,y-39,z+111)).slab(O,172,335,166,Rim,42,11)
 rear=facing(t,(0,y-80,z+288))
 rear.slab(O,166,116,41,Trim,18,5,3)
 rear.slab((0,15,-6),112,49,21,Black,12,4,3)
 for k in range(4):rear.slab((0,k*10,-8),96,3,7,Edge,1,.3,1)
