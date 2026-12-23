from forms import *
from motion import *
from softtrim import roll,folded
panels=json.loads(Path('panels.json').read_text())
mounts=json.loads(Path('Mounts.json').read_text())
racing={2,4,7,10,12,13,15}
heritage={1,9,11,14}
def metal(i):return Gold if i in (1,11,14,17) else Metal
def insert(i):return Wood if i in heritage else Carbon if i in racing else Edge if i in (3,5,8) else Trim
def sport(i):return i in racing
def top(t,p=O):return t.at(p,rx(pi/2))
def rivets(g,w,h,z=-2):
 for s in [-1,1]:
  for t in [-1,1]:bolt(g,(w*s,h*t,z),3.2)
def bank(t,p,n,dy=0,guard=False):
 g=t.at(p);w=n*24+10
 g.slab(O,w,38 if guard else 29,44,Black,5,1.5)
 for j in range(n):
  x=(j-(n-1)*.5)*24
  if guard:
   g.button((x,0,-3),7.2,5,Edge,6)
   g.bar((x,0,-2),(x,8 if j%2 else -7,-22),2.6,Metal)
   g.button((x,8 if j%2 else -7,-24),3.7,6,[Red,Accent,Gold,Rim][j%4],10)
   g.slab((x+11,0,-15),2.5,29,18,Edge,1,.6,1)
   g.button((x,12,-1),1.7,3,Lamp,8)
  else:key(g,x,dy,-4,22,19,Red if j==n//2 else Lamp,Rim,j)
def shift(t,i,height=111):
 # Separate cast surround, flexible gaiter and capped short-throw selector.
 g=top(t)
 trim=metal(i)
 roll(g,i,O,145,171,140,Hide,28,4)
 g.rim(-Z*3,139,164,27,7,4,trim,4)
 g.slab(-Z*4,122,144,8,Carbon if sport(i) else Black,21,3)
 if i in (3,4,8,10,11):
  if i in [4,10]:
   for j in range(3):
    start=g.b.n
    key(g,(j-1)*33,39,-11,29,24,White,[Rim,Red,Rim][j],j)
    mark(g,start,11+j,((j-1)*33,39,-11))
   bank(g,(0,-19,-8),4,guard=True)
  else:
   start=g.b.n
   knob(g,(0,12,-13),32,trim,Lamp)
   mark(g,start,5,(0,12,-13))
   for j in range(3):key(g,(j-1)*30,-44,-10,27,19,Lamp,Rim,j+1)
   for a in np.linspace(.22,pi-.22,13):g.at((41*cos(a),12+41*sin(a),-5),rz(a)).slab(O,4,1.55,2,Lamp if a>2 else trim,.6,.25,1)
  return
 start=g.b.n
 long=i in (2,7,12,15,17,19)
 if i in (1,9):
  for k in [-1,0,1]:g.slab((k*23,0,-5.5),7,98,3,Edge,3,.8)
  g.slab((0,0,-6),63,7,3,Edge,3,.7)
  start=g.b.n
  g.washer(-Z*7,18,4,3,trim)
 else:
  steps=[(54,4),(55,11),(46,16),(43,22),(44,26),(32,31),(32,36),(19,43),(14,50)]
  g.loft([np.c_[ring2(2*r,2*r*1.17,r*.69,3)+[0,-.18*z],np.full(16,-z)] for r,z in steps[::-1]],Boot)
  g.button((0,-10,-52),14,10,trim)
 a=g.at((0,0,-3),rx(-.182))
 a.button(-Z*height,8 if long else 6,height,Edge if long else trim,16)
 a.washer(-Z*(height-12),11,11,3,Accent if sport(i) else trim,16)
 if long:
  a.turn(-Z*height,[(13,-45),(16,-42),(16,1),(14,6)],Dot)
  a.button(-Z*(height+47),12,4,Accent if sport(i) else Metal)
  if i in (2,17,19):a.slab((0,0,-height-49),81,32,24,Hide,12,5)
 else:
  a.turn(-Z*height,[(12,-24),(20,-19),(25,-9),(26,0),(23,11),(13,21)],Wood if i in (1,9) else Dot,24)
  a.button(-Z*(height+25),13,2,trim)
  for dx in [-5,0,5]:a.slab((dx,0,-height-25.5),1.2,13,1,Black,.46,.1,1)
  a.slab((0,0,-height-25.6),11,1,1,Black,.41,.1,1)
 mark(g,start,3,(0,0,1))
def coupes(t,i,m):
 g=t.mounted(m['Console_'])
 dial=t.mounted(m.get('Dials',m['Console_']))
 offset=np.linalg.solve(dial.R,np.array(m['Steering_Wheel'])[:,3]-dial.t)[0]
 offset=np.clip(offset,-20,20)
 trim=metal(i);style=insert(i)
 for kind,v in panels[i-1]:
  if kind=='Fascia':
   x,y,z,w,h,d=v
   if w>355 and h<160 and y<-103:
    # Recessed continuous trim with a bowed lower return and a rolled edge.
    p=g.at((x,y,z))
    rr=min(h*.26,17);p.slab((0,0,0),w,h,d,style,rr,3.7,4)
    p.rim((0,0,-2),w-2,h-3,rr,7,2.7,Edge if sport(i) else trim,3)
    u=h/2+3
    p.slab((0,-u,4),w-9,12,d,Black,5,2)
    p.slab((0,-u-2,-1.3),w-24,2.5,10,Accent if sport(i) or i==3 else Edge,1,.4,1)
   else:
    g.rim((x,y,z-1.2),w-3,h-3,10,5,2.6,Edge,4)
  if kind=='Vent':
   x,y,z,w,h=v;slats(g,(x,y,z-1.6),w-1,h-1,w==h,trim)
  if kind=='Dial':
   x,y,d=v;a=dial.at((x+offset,y,-42.6))
   a.washer(-Z*2,d*.503,7,3.7,trim,32)
   a.washer(-Z*3.2,d*.471,3,1.7,Black,32)
   # Raised eyebrow, kept off the lower readout.
   a.sweep([(cos(u)*d*.524,sin(u)*d*.524,1-5*sin(u)) for u in np.linspace(.06,pi-.06,20)],3.6,Velvet,7,Z)
  if kind in ('Panel','Pod'):
   x,y,w,h=v
   a=g if kind=='Panel' else dial
   a.rim((x+(offset if a==dial else 0),y,-34.2 if a==g else -43.3),w*.99,h*.99,min(10,h*.23),4,2.05,Edge if sport(i) else trim,3)
  if kind=='Knob':
   x,y,d=v;knob(g,(x,y,-51),.48*d,trim)
 # A curved dash return, rolled seam and padded glove compartment below the trim.
 baseY=[0,-132,-151,-199,-157,-165,-140,-185,-146,-141,-169,-185,-175][i]
 depth=[0,-36,-65,-69,-67,-69,-61,-81,-55,-48,-93,-65,-75][i]
 width=[0,433,366,454,355,350,350,360,385,412,359,421,354][i]
 pad=g.at((153+width*.5,baseY-84,depth+24))
 roll(pad,i,O,width,121,117,Hide,24,7,4,8)
 roll(pad,i,(0,-26,-3),width-18,60,42,Velvet if sport(i) else Rim,17,4,4,6)
 pad.seam(curve([(-width*.44,-52,3),(0,-54,-9),(width*.44,-52,3)]))
 if sport(i):
  for x in [-96,96]:bolt(pad,(x,-24,-7),4)
 else:
  pad.slab((0,-22,-6),88,23,8,Black,8,2)
  pad.slab((0,-19,-9),74,8,9,trim,3,.6)
 # Recessed rotary bank. The driver's reach and the existing shifter vary with the console.
 cx,cy,cz=g.t
 y={1:-212,2:-233,3:-256,4:-275,5:-292,6:-203,7:-273,8:-221,9:-213,10:-301,11:-265,12:-259}[i]
 roll(g,i,(0,y-34,-116),246,175,152,Hide,21,6,3)
 g.slab((0,y,-122),228,73,33,Carbon if sport(i) else Edge,13,3)
 g.rim((0,y,-125),224,69,11,5,2.8,trim)
 guard=i in (2,7,10,12)
 if guard:
  bank(g,(0,y,-129),6,guard=True)
  knob(g,(-91,y,-134),13,Accent);knob(g,(91,y,-134),13,trim,Red)
  rivets(g.at((0,y,0)),101,26,-127)
 else:
  knob(g,(-81,y,-137),22,trim,Blue);knob(g,(81,y,-137),22,trim,Red)
  bank(g,(0,y-7,-128),4)
  for j in range(13):g.slab(((j-6)*6,y+15,-124),3.8,3.8,4,Blue if j<4 else Red if j>8 else White,1,.3,1)
 # Sculpted tunnel with two contrast stitch lines and leather side pads.
 deck=[0,571,568,470,390,390,511,530,530,443,390,497,443][i]
 ctr=cz-[0,335,334,327,382,376,360,356,351,377,389,341,381][i]
 topY=deck+24
 q=t.at((0,topY,ctr))
 for side in [-1,1]:
  u=top(t,(353*side,deck-134,ctr+62))
  u.slab(O,449,641,90,Velvet,51,8,4)
  u.rim(-Z*2,416,601,42,6,4,Hide)
  for q0 in range(6):
   u.slab((0,100+q0*17,-4),269,7,9,Rim,3,2,1)
 g.slab((0,y-72,-107),232,178,198,Black,27,4)
 roll(q,i,(0,-55,174),208,170,202,Hide,16,6)

 # Keep the original boot inside the new centre console.
 roll(q.at((0,-87,58)),i,(0,0,-282),238,172,535,Hide,24,6,3)
 for s in (-1,1):
  edge=curve([(s*104,-12,-205),(s*115,-2,99),(s*115,8,193),(s*100,cy+y-deck-54,cz-ctr-123)])
  q.sweep(edge,13,Hide,9 if i in (2,5,8,11) else 20,X)
  q.seam(edge+Y*12.7-X*s*2,.92)
  q.sweep(edge-X*s*13,3.2,trim,6,X)
 shift(q,i,134 if i in (2,7,12) else 93)
 if i in (7,12):
  start=q.b.n
  q.bar((-89,-32,58),(-98,174,14),7,Edge)
  q.bar((-98,130,26),(-102,211,5),12,Dot,14)
  q.button((-101,207,-5),5,3,Accent)
  mark(q,start,4,(-89,0,58))
def coupeDoor(t,i,m,s):
 x,y,z,w=m['door'];a=metal(i);b=insert(i)
 # Local X goes towards the hinges, local -Z points at the occupants.
 g=t.at((s*x,y,z),ax(Z,Y,s*X))
 roll(g,i,(-140,6,20),596,123,45,Velvet if sport(i) else Dot,34,5,4)
 g.rim((-140,6,17),590,116,31,9,3.7,Edge)
 path=curve([(-461,60,14),(-261,83,14),(112,44,16),(205,77,3)])
 g.sweep(path,5,Black,8,Y)
 g.sweep(path+Y*3-Z*4,2.15,Accent if sport(i) or i==3 else a,7,Y)
 g.seam(path-Y*5-Z*3)
 g.rim((0,0,-9),w+1,76,17,10,3,a,4)
 g.slab((-w*.07,0,-13),w*.63,18,8,Edge,8,1.8)
 # A recessed arm rest and window rocker pack.
 roll(g,i,(-136,-115,-65),529,62,85,Hide,18,4,3)
 g.slab((-148,-107,-68),486,37,12,b,13,3,3)
 if i in (2,5,8,11):g.seam([(-363,-129,-66.3),(-215,-129,-66.7),(58,-129,-66.2)])
 else:folded(g,i,-136,-132,-65.85,456)
 u=top(g,(-170,-84,-35))
 u.slab(O,116,45,14,Black,7,1)
 for j in range(3):key(u,(j-1)*31,0,-6,26,24,White,Edge,j)
 if i in (2,7,10,12):
  v=curve([(-244,45,10),(-214,-75,-43),(-148,-43,-44),(-159,31,17)],18)
  g.sweep(v,5,Accent,8,Y,2.5)
  for j in [-244,-159]:bolt(g,(j,40,11),6)
 else:
  g.slab((-275,5,12),185,58,18,Black,22,4)
  g.slab((-275,5,8),171,45,10,b,19,3)
  g.slab((-275,4,6),134,3,4,Accent if i==3 else a,1,.4,1)
 for dx in [-36,-19,0,19,36]:
  g.slab((143+dx,-124,-71),4,21,9,Rim,1.5,1,1)
def spoke(g,i):
 # Local frame of the animated rim. Do not move the hub or the column.
 mat=metal(i)
 if i in (1,9,11):
  g.button((0,0,-23),52,24,Edge,32);g.washer((0,0,-26),49,8,4,mat,32)
  g.button((0,0,-28),41,6,Hide,32)
  for j in range(3):
   g.at((0,0,-29),rz(-.36)).slab(((j-1)*10,0,0),6,28-abs(j-1)*6,3,mat,2,.7)
  for j in range(6):bolt(g,(44*cos(j*pi/3),44*sin(j*pi/3),-27),2.4)
 else:
  g.slab((0,-3,-25),113,68,26,Dot,21,5,4)
  g.rim((0,-3,-26),105,61,17,7,2.4,Edge,3)
  for j in range(3):
   g.at((0,1,-26.6),rz(-.4)).slab(((j-1)*8,0,0),4,21-abs(j-1)*5,3,Metal,1.5,.5)
 for s in [-1,1]:
  u=g.at((s*99,-10,-31))
  if sport(i):
   u.slab(O,51,57,30,Carbon,10,2.5)
   knob(u,(0,-9,-9),11,Accent if s==1 else Red)
   for j in [-1,1]:u.button((11*j,15,-3),6,6,Red if j==s else Lamp,12)
  elif i not in (1,11,9):
   u.slab(O,54,47,29,Black,11,2.5)
   for j in range(2):
    for k in range(2):key(u,11*(2*k-1),9*(2*j-1),-3,20,16,White,Edge,k+j*2)
  else:
   u.slab((-s*5,8,8),85,31,23,Edge,11,3,3)
   for j in range(3):
    u.washer((s*(j*22-13),11-j*3,4),8-j,12,2,Metal,14)
    u.button((s*(j*22-13),11-j*3,5),6-j,9,Black,12)
