from cockpit import *
from softtrim import eyebrow
def gt(t):
 # The four original air outlets have different axes.
 for x,y,z in [(-666,825,42),(-82,824,34),(176,826,34),(694,821,52)]:
  s=t.at((x,y,z),ry(-np.sign(x)*(.20 if abs(x)>600 else .064))@rx(-.10))
  s.washer(-Z*8,39.4,12,3,Edge,48)
  s.washer(-Z*7.2,36.9,6,1.1,Metal,44)
  s.washer(-Z*6,40.6,5,1.28,Accent,44)
  s.washer(-Z*5,12,7,1.6,Metal,24)
  s.slab((0,0,-7),16,4,11,Edge,1.65,.65,2)
  for a in np.linspace(.35,pi-.35,14):
   s.at((38*cos(a),38*sin(a),-8.22),rz(a)).slab(O,1.55,.67,1,White,.31,.09,1)
 # The needle and display stay untouched.
 t.washer((-382,875,135),46,14,2.1,Metal,52)
 t.washer((-382,875,137),48,10,1.4,Accent,52)
 t.at((-126,895,114.3),rx(.415)).rim(O,109,48,5,9,1.9,Edge)
 # Recessed passenger trim with a machined rib and a low red welt.
 u=t.at((426,805,29),rx(.22)@ry(-.093))
 u.slab(O,315,47,37,Black,15,4,4)
 u.slab(-Z*1.4,303,38,7,Carbon,12,2.5)
 u.rim(-Z*3,308,42,13,6,2,Edge,4)
 for j in range(9):
  u.at(((j-4)*11-43,0,-3),rz(-.51)).slab(O,3,16,4,Metal if j<6 else Accent,1.4,.4,1)
 for j in range(4):u.slab((67,6-j*4,-2.2),82-j*7,1.25,2,Edge,.55,.35,1)
 u.sweep(curve([[-147,-35,7],[0,-43,-2],[140,-37,9]]),2,Accent,7)
 # Illuminated chevron switches between four fingertips and the console bridge.
 u=t.at((4,731,-19),rx(.31))
 u.slab(O,86,30,39,Carbon,11,2.3)
 for j in range(3):key(u,(j-1)*25,0,-3,22,17,Red if j==1 else White,Rim,j+1)
 # Saddle around the existing three selector switches.
 for s in [-1,1]:
  p=curve([[16+s*34,476,-162],[16+s*45,505,-89],[16+s*56,542,11],[16+s*78,600,73]])
  t.sweep(p,8,Carbon,18,X)
  sdl=curve([[16+s*48,470,-180],[16+s*62,500,-89],[16+s*68,535,11],[16+s*80,590,75]],23)
  t.sweep(sdl,[6+7*sin(k*pi/22) for k in range(23)],Hide,16,X,1.14)
  t.sweep(sdl+Y*8+X*4*s,.92,Stitch,6,X)
  t.sweep(p+Y*7,2,Metal,7,X)
  t.seam(p+X*9*s+Y*4,.93)
  g=t.at((s*(740 if s<0 else 747),747,-403),ax(Z,Y,s*X))
  roll(g,0,(0,4,5),493,76,44,Hide,24,6)
  folded(g,0,0,25,4.3,442)
  g.slab((0,-2,1),459,31,28,Carbon,13,3,3)
  g.sweep(curve([[-222,9,0],[-75,14,-4],[103,13,-5],[226,6,0]]),1.6,Metal,6)
  g.seam([(-215,-8,0),(-53,-8,0),(207,-8,0)])
  g.at((-20,-100,9)).rim((0,0,0),241,78,22,14,2.2,Edge,4)
  g.at((-20,-100,9)).rim((0,0,1.2),244,81,23,13,1.1,Accent,4)
  t.seam(curve([(s*100,498,-431),(s*104,488,-316),(s*90,483,-183)]),1)
 for j in range(3):
  t.at((16,535+20*j,-72+52*j),rx(1.2)).washer(O,18,7,1.9,Metal,24)
def oldDoor(t,i,s):
 w,y,z,len0=[(676,775,240,790),(676,775,240,790),(716,802,243,826),(716,802,243,826),(648,954,255,722),(0,0,0,0),(700,1918,1370,690)][i-13]
 g=t.at((s*w,y,z),ax(Z,Y,s*X));mt=metal(i)
 roll(g,i,O,len0,169,62,Hide,39,8,4)
 g.slab((-34,6,-7),len0-132,127,24,Carbon if sport(i) else Dot,41,4,4)
 g.rim((-34,6,-9),len0-133,129,40,9,2.5,Edge,4)
 g.seam(curve([(-len0*.45,75,0),(-53,83,-2),(len0*.39,73,0)]))
 roll(g,i,(-40,-78,-60),len0-194,65,101,Hide,21,4,4)
 folded(g,i,-40,-97,-60.83,len0-241)
 g.slab((-65,-66,-62),len0-294,23,12,insert(i),9,2)
 a=top(g,(-70,-44,-31));a.slab(O,151,45,17,Black,10,3)
 for j in range(4):key(a,(j-1.5)*31,0,-6,27,22,White,Edge,j)
 if sport(i):
  g.sweep(curve([(79,40,-8),(2,4,-133),(-123,-114,-51),(-108,40,-8)]),8,Accent,10,Y,1.64)
  for x in (79,-108):
   g.slab((x,41,-21),34,26,25,Edge,3,1)
   bolt(g,(x,41,-23),6)
  for x in (-230,210):
   bolt(g,(x,49,-12),5);bolt(g,(x,-27,-12),5)
 else:
  g.slab((75,5,-14),185,72,21,Black,23,4,4)
  g.rim((75,5,-17),183,73,23,11,3,mt)
  g.sweep(curve([(0,15,-15),(11,-7,-41),(103,-8,-53),(147,21,-14)]),8.5,mt,10,Y,1.16)
  g.slab((-159,13,-10),176,8,10,mt,3,1)
 if i in (17,19):
  u=g.at((207,0,-8))
  u.sweep(curve([(-63,-97,10),(6,-59,-92),(0,42,-79),(34,94,6)]),16,Rim)
  for x,y in [(-63,-88),(34,83)]:
   u.slab((x,y,-12),55,47,26,Edge,9,2);bolt(u,(x,y,-13),6)
def legacySelector(t,i):
 # Original one-piece factory dash meshes keep their lever. Fit the new gaiter around it.
 x,y,z=(63,666,305) if i<=14 else (63,596,246) if i<=16 else (-101,816,363)
 p=t.at((x,y,z))
 a=top(p)
 start=p.b.n
 a.turn(O,[(24,-53),(34,-45),(39,-20),(40,25),(34,45),(29,50)],Dot,24)
 a.button(-Z*54,25,5,Metal,24);a.button(-Z*56,21,4,Rim,24)
 for dx in [-9,0,9]:a.slab((dx,0,-57),1.5,21,2,White,.64,.28,1)
 a.slab((0,0,-57.15),20,1.5,2,White,.68,.21,1)
 a.washer(Z*22,41,7,3.1,metal(i),24)
 a.washer(Z*27,40,5,3,Accent,24)
 a.turn(Z*38,[(30,0),(35,14),(42,23),(40,29),(49,37),(55,52),(52,60),(63,76),(66,90)],Boot,18)
 mark(p,start,3,(0,-88,0))
 roll(a,i,(0,0,88),147,164,102,Hide,23,4)
 a.rim((0,0,86),141,155,16,9,4,Edge)
def historic(t,i):
 for s in [-1,1]:oldDoor(t,i,s)
 x,y,z={13:(-351,861,490),14:(-351,861,490),15:(-318,867,438),16:(-318,867,438),17:(363,1058,615),19:(380,2070,1710)}[i]
 mt=metal(i);g=t.at((x,y,z))
 roll(g,i,O,493,119,118,Hide,18,6,4)
 g.slab(-Z*6,472,86,21,insert(i),16,4)
 g.rim(-Z*9,477,91,16,9,2.8,mt,3)
 g.slab((0,50,-1),463,4,12,Accent,1.5,.46,1)
 g.seam([(-215,-51,-1),(0,-51,-1),(215,-51,-1)])
 sign=1 if i<=16 else -1
 if i in (17,19):
  for dx in [-144,151]:
   slats(g,(dx,3,-8),132,68,False,mt)
  g.sweep(curve([(-214,-59,-1),(-144,-85,-57),(144,-85,-57),(214,-59,-1)]),14,Rim,10)
  bank(g,(0,2,-13),5)
 elif i in (13,15):
  slats(g,(-151,0,-9),100,61,False,Edge)
  bank(g,(55,0,-11),6,guard=True)
  rivets(g.at(-Z*8),225,32)
 else:
  slats(g,(-131,0,-10),146,50,False,mt)
  g.slab((79,8,-8),186,8,8,mt,3,1)
  g.slab((77,-10,-8),182,3,8,Edge,1,.4)
 if i in (13,14,15,16):
  p=595 if i<=14 else 475
  u=t.at((32,p-35,250 if i<=14 else 227))
  roll(u,i,(0,-99,-176),177,190,408,Hide,24,6)
  legacySelector(t,i)
  t.at((0,675,475 if i<=14 else 441)).slab(O,221,51,106,Black,9,2)
  bank(t,(0,675,467 if i<=14 else 433),6)
 if i==17:
  u=t.at((3,922,548))
  roll(u,i,O,256,93,119,Rim,13,3)
  bank(u,(0,14,-5),5);knob(u,(92,0,-10),19,Gold);knob(u,(-92,0,-10),19,Gold)
  legacySelector(t,i)
 if i==19:
  a=t.at((90,1950,1683))
  a.slab(O,391,130,188,Hide,20,6)
  bank(a,(-74,25,-8),7);bank(a,(-74,-11,-8),7)
  for k in [0,1]:
   p=a.at((44+63*k,8,-2));p.button(O,27,23,Black)
   p.button(-Z*31,11,38,Metal);p.button(-Z*47,22,26,Red if k else Gold,8)
   p.button(-Z*48,9,3,Rim,16)
def motorcycle(t,turn,m):
 # Original bar rotates about the fork. Convert vehicle coordinates into its local space.
 frame0=np.array(m['handle']);A=np.linalg.inv(frame0[:,:3]);g=turn.at(-A@frame0[:,3],A)
 for s in [-1,1]:
  u=g.at((s*292,1049,301),frame([s*1,-.10,-.51]))
  start=u.b.n
  u.turn((0,0,-90),[(27,0),(30,3),(26,12),(23,26),(22,162),(29,166),(29,171),(23,176)],Rim)
  for h in range(-54,72,10):u.button(Z*h,23.7,4,Hide,14)
  u.button(Z*84,24,17,Edge);u.button(Z*98,23,6,Accent)
  if s==1:mark(u,start,8,(0,0,0))
  g.slab((s*189,1067,300),69,77,103,Edge,16,3,3)
  if s==1:mark(u,start,8,(0,0,0))
  g.slab((s*189,1066,296),60,65,13,Rim,13,3,3)
  for j in range(2):key(g,s*189,1050+j*29,288,38,21,White,Red if s==1 and j==1 else Black,j+1)
  g.sweep(curve([(s*158,1000,349),(s*186,957,407),(s*63,966,501),(s*27,918,491)]),5,Black)
  start=g.b.n
  g.sweep(curve([(s*194,1092,392),(s*232,1110,431),(s*309,1101,399),(s*393,1080,334)]),7,Metal)
  mark(g,start,9 if s>0 else 14,(s*194,1092,392))
  a=top(g,(s*77,1008,370))
  a.button(O,28,47,Edge);a.washer(-Z*3,25,8,5,Gold)
  a.button(-Z*5,16,10,Metal,6);a.button(-Z*6,7,4,Black,6)
  b=top(t,(0,970,205))
 b.button(O,67,33,Edge,36);b.washer(-Z*4,62,7,13,Metal,36)
 b.button(-Z*5,45,9,Rim);b.slab(-Z*7,23,11,6,Metal)
 for k in range(8):bolt(b,(55*cos(k*pi/4),55*sin(k*pi/4),-6),3)
def make(i):
 channels.clear()
 t=Tool();w=Tool();m=mounts[i]
 if i==0:gt(t)
 elif i<=12:
  coupes(t,i,m);spoke(w,i)
  for s in [-1,1]:coupeDoor(t,i,m,s)
 elif i==18:motorcycle(t,w,m)
 else:historic(t,i)
 eyebrow(t,i)
 from handwheel import wheel
 wheel(w,i)
 fixtures(t,w,i,m)
 from seat import trim
 trim(t,i)
 return [record(x) for x in (t,w)]
