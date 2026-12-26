"""NEW R14.15. Indexed wheel/rotor and fixed caliper pairs. Python 3 + NumPy.
python rim155.py R155RimData.bytes
All profiles in mm. Right wheel faces +X, +Y up, +Z forward. Left mirrors X only.
"""
from pathlib import Path
from math import pi,cos,sin,hypot
import sys,struct
import numpy as np
TAU=2*pi
X=(1.,0.,0.)
# sRGB, smoothness, surface class. Finish and caliper choices use separate masks.
void=(23,27,34,35,0); graphite=(49,53,62,118,0); steel=(113,121,132,170,0)
bright=(196,202,211,225,0); aluminium=(165,175,185,212,2); shadow=(62,67,76,137,8)
rubber=(45,48,52,33,3); tread=(42,45,48,21,4); recess=(23,26,29,17,4)
carbon=(31,35,39,34,3); disc=(144,145,147,172,5); red=(215,48,33,158,6)
marker=(234,109,39,154,0); gold=(193,147,84,180,0); white=(217,218,210,110,0)
coats=[(146,151,160),(115,121,132),(72,83,101),(66,72,80),(192,199,201),(224,225,219),
       (174,179,183),(82,89,100),(161,139,107),(74,76,83),(158,126,90),(83,90,94)]
# Outer flange radius, rotor radius. Thin sidewall road tyres and deeper off-road carcass.
sizes=[(253,193),(227,156),(247,179),(259,196),(217,148),(235,172),
       (251,187),(246,190),(239,168),(207,137),(243,181),(196,132)]
names=['split-five','heritage','turbine','wishbone','petal','gravel',
       'swept-pairs','centrelock','basket','clover','forged-six','beadlock']
def xyz(x,r,a,t=0):return (x,r*cos(a)-t*sin(a),r*sin(a)+t*cos(a))
def add(a,b):return tuple(i+j for i,j in zip(a,b))
def radial(a):return (0,cos(a),sin(a))
def vertex(p,n,c,ao=1):return (*p,*n,*c,ao)
class Part:
 def __init__(self):
  self.vertices=[];self.tris=[];self.cache={}
 def point(self,v):
  i=self.cache.get(v)
  if i is None:
   i=len(self.vertices);self.vertices.append(v);self.cache[v]=i
  return i
 def face(self,*vs):
  ids=[self.point(v) for v in vs]
  for i in range(2,len(ids)):self.tris.append((ids[0],ids[i-1],ids[i]))
 def connect(self,prev,row,closed=True):
  for i in range(len(row) if closed else len(row)-1):
   j=(i+1)%len(row)
   self.face(prev[i],row[i],row[j],prev[j])
 def encode(self):
  v=np.array(self.vertices);t=np.array(self.tris)
  p=np.rint(v[:,:3]*100).astype('i4')
  n=np.rint(v[:,3:6]/np.linalg.norm(v[:,3:6],axis=1)[:,None]*127).astype('i4')
  a,b,c=p[t].astype(float).transpose(1,0,2)
  cross=np.cross(b-a,c-a)
  flip=(cross*n[t].sum(1)).sum(1)<0
  t[flip]=t[flip,::-1]
  t=t[np.any(cross!=0,axis=1)]
  assert len(v)<20000 and t.max()<len(v) and abs(p[:,0]).max()<=12500
  assert np.hypot(p[:,1],p[:,2]).max()<32501
  assert (np.ptp(v[t,10],axis=1)==0).all()
  packed=np.empty(len(v),dtype=[('pos','<i2',3),('n','i1',3),('c','u1',5),('ao','u1')])
  packed['pos']=p;packed['n']=n;packed['c']=v[:,6:11]
  packed['ao']=np.rint(v[:,11]*255)
  assert packed.itemsize==15
  self.p=p*.01;self.n=n/127;self.t=t;self.c=v[:,6:];self.count=len(t)
  return struct.pack('<ii',len(v),t.size)+packed.tobytes()+t.astype('<u2').tobytes()
def sweep(path,n=68,origin=(0,0,0),angle=0):
 # axial x, radius, normal inclination from +x, occlusion, material
 def row(station,col):
  x,r,phi,ao,_=station
  phi*=pi/180
  return [vertex(add(origin,xyz(x,r,a)),xyz(cos(phi),sin(phi),a),col,ao) for a in theta]
 theta=[angle+TAU*j/n for j in range(n)]
 for a,b in zip(path,path[1:]):g.connect(row(a,a[-1]),row(b,a[-1]))
def plate(x,r,a,w,h,col,skew=0):
 g.face(*[vertex(xyz(x,r+y,a,z+y*skew),X,col) for y,z in [(-h,-w),(-h,w),(h,w),(h,-w)]])
def bolt(x,r,a,w,nut=bright,well=void):
 o=xyz(0,r,a)
 sweep([(x,w*1.25,10,.63,well),(x+.65,w,26,.84,well),(x+.75,0,0,.45,well)],8,o,a)
 sweep([(x+.45,.89*w,80,.55,nut),(x+3,.89*w,60,.89,nut),
        (x+4,w*.68,12,1,nut),(x+4,0,0,.86,nut)],6,o,a)
def casing():
 # Three deep continuous channels cut across the crown, shoulder, rim protector.
 n=68 if style not in (8,9,11) else 60 if style!=11 else 52
 t=R+(303-R)*.54
 path=[(-105,R-12,180,.54,graphite),(-117,R+6,154,.67,carbon),(-123,t,171,.71,rubber),
       (-117,310,138,.81,tread),(-96,323,111,.92,tread),(-76,325,90,.96,tread)]
 for x in (-51,0,51):
  path.extend([(x-4,325,90,.95,recess),(x-2,320,137,.59,recess),(x+2,320,43,.59,recess),(x+4,325,90,.95,tread)])
 path.extend([(76,325,90,.97,tread),(99,323,72,1,tread),(116,314,42,1,tread),(122,302,14,.98,rubber),
              (125,t,0,1,rubber),(121,R+10,-16,.9,carbon),(119,R+6,-10,.78,rubber),
              (120,R+3,7,.88,rubber),(114,R-4,-42,.47,graphite)])
 sweep(path,n)
 if style==11:
  # alternating raised shoulder blocks on the high-profile all-terrain tyre
  for j in range(32):
   a=TAU*j/32
   prev=None
   for x,r,w,phi in [(92,322,20,78),(100,324,22,61),(116,318,19,40),(123,304,16,12),(121,297,12,-20)]:
    sh=(x-100)*(.24 if j%2 else -.24)
    row=[vertex(xyz(x+dx,r+dr,a,sh+z),xyz(cos(phi*pi/180),sin(phi*pi/180),a,k),tread,ao)
         for z,dx,dr,k,ao in [(-w,-6,-6,-1.3,.62),(-w+3,0,0,-.3,1),(w-3,0,0,.3,1),(w,-6,-6,1.3,.62)]]
    if prev:g.connect(prev,row,False)
    prev=row
def barrel():
 # Four distinctive lip profiles: diamond cut, recessed polished dish, rally, clamped rim.
 face=aluminium if style in (0,1,2,4,8,9,11) else coat
 x=lip
 path=[(-107,B,180,.32,graphite),(x-21,B,-90,.47,graphite),(x-2,B,-87,.81,coat),
       (x+2,B+4,-37,.99,coat),(x+3,B+9,0,1,face)]
 if deep:
  path += [(x+5,B+11,-54,.9,bright),(110,R-11,-84,.8,bright),(116,R-9,-42,.94,bright)]
 else:path+=[(112,R-11,-19,.91,coat)]
 path += [(116,R-8,0,.85,graphite),(115,R-5,0,.84,face),(118,R-3,-12,1,face),(118,R,45,1,steel),
          (109,R+1,95,.8,graphite),(-107,R+1,165,.35,graphite),(-107,B,180,.3,graphite)]
 sweep(path,64 if deep else 68)
 if style in (8,9,11):
  for i in range(20 if style==11 else 18):
   ang=TAU*i/(20 if style==11 else 18)
   bolt(x+3,B+6,ang,4.3 if style==11 else 3.2,bright if style==11 else gold)
 # valve stem and faceted cap
 o=xyz(0,B-3,-.37)
 sweep([(x-14,4.2,90,.42,void),(x+3,4.2,75,.9,void),(x+4,4.7,24,.92,steel),
       (x+10,4.7,82,.84,steel),(x+11,3.9,12,.96,graphite),(x+11,0,0,.84,graphite)],8,o)
def rotor():
 # rotor hat, raised bell and bevelled friction track
 sweep([(15,0,180,.26,void),(15,D-3,165,.42,graphite),(18,D,98,.55,steel),
        (37,D,84,.72,steel),(40,D-3,15,.82,disc),(40,D*.59,0,.65,graphite),
        (43,D*.54,35,.61,steel),(58,76,41,.57,graphite),(58,0,0,.53,void)],56)
def center():
 # Broad cast hub, annular inset around the nose and recessed lug seats.
 h=88 if not deep else 84
 sweep([(55,0,180,.45,graphite),(55,74,168,.57,graphite),(h-8,84,80,.7,coat),
        (h,71,27,.9,coat),(h,42,0,.87,coat),(h+2,39,23,.9,aluminium),
        (h+4,36,7,1,graphite),(h+4,32,-6,.87,void),(h+6,29,14,.93,marker if style in (0,5,7,11) else aluminium),
        (h+7,26,8,.98,void),(h+8,0,0,.94,void)],36)
 if style in (3,7):
  sweep([(h,62,30,.9,graphite),(h+4,56,0,.77,void),(h+4,43,0,.64,void)],32)
  sweep([(h+4,44,80,.6,gold),(h+15,44,57,.84,gold),(h+18,39,10,1,bright),
         (h+18,31,0,.88,graphite),(h+19,25,0,.98,graphite),(h+19,0,0,1,void)],10 if style==3 else 6)
  h+=11
 else:
  holes=4 if style in (4,9) else 6 if style in (10,11) else 5
  for i in range(holes):bolt(h,55,TAU*(i+.5)/holes,10,bright if style!=5 else steel)
 for j in (-1,0,1):g.face(*[
  vertex((h+8.6,y,z+.33*y+8*j),X,marker if j==1 else white) for y,z in [(-10,-2.3),(-10,2.3),(10,2.3),(10,-2.3)]])
def vane(theta,path,face=None,edge=None,side=None,thick=19,fluted=False):
 # Loft shaped sections along a radial spine. A moving tangent frame gives
 # swept blades a real return, undercut and rounded chamfer on both edges.
 face=face or coat; edge=edge or face; side=side or shadow
 rows=[]
 for j,(r,offset,w,x) in enumerate(path):
  a=theta+offset
  q=path[max(0,j-1)];s=path[min(j+1,len(path)-1)]
  dr=s[0]-q[0];tilt=(q[3]-s[3])/dr;twist=(s[1]-q[1])*r/dr
  w0=min(3.8,w*.35)
  pts=[(0,-w+w0,-.085,1),(-3,-w,-1,.92),(-thick+3,-w+1,-1.72,.56),(-thick,-w+3,-2.76,.42),
       (-thick,w-3,2.76,.42),(-thick+3,w-1,1.72,.56),(-3,w,1,.92),(0,w-w0,.085,1)]
  if fluted:pts+=[(-2.7,.25*w,-.42,.78),(-2.7,-.25*w,.42,.78)]
  rows.append([(xyz(x+dx,r,a,y),xyz(cos(t),tilt*cos(t)-twist*sin(t),a,sin(t)),ao*(.81 if j==0 else 1)) for dx,y,t,ao in pts])
 for q,s in zip(rows,rows[1:]):
  for j in range(len(q)):
   c=edge if j in (0,6) else side if j<6 else shadow if fluted and j==8 else face
   k=(j+1)%len(q)
   g.face(*[vertex(p,n,c,ao) for p,n,ao in (q[j],q[k],s[k],s[j])])
 # Closed ends, including on truncated fork branches.
 for row,d,a in [(rows[0],-1,theta+path[0][1]),(rows[-1],1,theta+path[-1][1])]:
  g.face(*[vertex(p,xyz(0,d,a),side,.6) for p,_,_ in row])
def spokes():
 count=[5,5,9,5,6,12,7,10,9,4,6,8][style]
 end=B+3
 for i in range(count):
  a=TAU*(i+(.5 if style in (5,9,11) else 0))/count
  if style==0: # broad root divides into twin diamond-cut limbs
   for sign in [-1,1]:
    vane(a,[(70,sign*.119,13,86),(100,sign*.116,12,91),(151,sign*.172,11,102),
            (end-26,sign*.251,10,113),(end,sign*.259,15,lip+1)],aluminium,coat)
  elif style==1: # deep dish with bright oval shoulders and a charcoal valley
   vane(a,[(69,0,29,83),(95,0,27,87),(146,0,22,92),(end-14,0,27,93),(end,0,36,lip+1)],
        coat,aluminium,graphite,21,True)
  elif style==2: # swept fan with a polished leading rib
   vane(a,[(69,-.24,14,87),(98,-.203,16,95),(144,-.083,26,105),(184,.046,43,112),
           (end,.158,63,lip+2)],coat,aluminium,graphite,17)
   vane(a,[(87,-.332,4,95),(144,-.216,5,107),(184,-.120,6,114),(end,-.044,7,lip+4)],
        aluminium,bright,graphite,7)
  elif style==3: # centerlock Y
   vane(a,[(65,0,26,85),(90,.025,20,92),(116,.054,15,97),(131,.049,19,100)],coat,aluminium)
   for d in [-1,1]:
    vane(a,[(114,.05+ d*.05,9,97),(139,.048+d*.115,10,102),(end-24,.04+d*.32,9,114),(end,.04+d*.33,12,lip+1)],
         coat,aluminium)
  elif style==4: # six cast petals, taper before the bead
   vane(a,[(69,0,19,85),(90,0,18,89),(120,0,31,100),(149,0,34,107),(end-12,0,17,111),(end,0,18,lip)],
        coat,aluminium,graphite,20,True)
  elif style==5: # narrow rally spokes with a strong shoulder
   vane(a,[(68,0,17,85),(94,0,14,93),(161,0,12,108),(end-15,0,15,112),(end,0,21,lip)],
       coat,coat,coat,23)
  elif style==6: # curved asymmetric split seven
   vane(a,[(72,-.065,13,87),(100,-.08,12,94),(151,-.017,10,102),(end-20,.13,13,113),(end,.142,16,lip)],
        coat,aluminium)
   vane(a,[(76,.076,8,86),(101,.109,8,92),(150,.22,7,100),(end-18,.295,7,109),(end,.292,10,lip)],
        aluminium,coat)
  elif style==7: # slim ten blade motorsport casting with middle channel
   vane(a,[(70,0,16,87),(91,0,14,95),(155,0,11,101),(end-12,0,10,109),(end,0,15,lip)],
        coat,aluminium,shadow,20,True)
  elif style==8: # interlaced, counter-rotating basket
   for d in [-1,1]:
    vane(a,[(69,0,10,82+d*4),(109,d*.24,8,82+d*6),(149,d*.36,7,85+d*6),
            (end,d*.493,9,lip+d*4)],coat,coat,shadow,10)
  elif style==9: # four black clover lobes with raised alloy perimeter
   vane(a,[(66,0,40,81),(94,0,42,90),(124,0,36,99),(end-15,0,27,94),(end,0,31,lip)],
        coat,bright,graphite,18,True)
   for d in (-1,1):
    vane(a,[(83,d*.36,5,91),(113,d*.285,6,101),(142,d*.192,5,101),(end,d*.155,6,lip+2)],
         aluminium,bright,shadow,10)
  elif style==10: # six square-section deep concave spokes
   vane(a,[(69,0,26,84),(95,0,23,88),(161,0,19,99),(end-21,0,22,113),(end,0,30,lip)],
        coat,coat,shadow,22)
  elif style==11: # webbed eight-window center
   vane(a,[(66,0,26,85),(88,0,28,89),(114,0,21,94),(end-19,0,24,95),(end,0,35,lip)],
        coat,aluminium,graphite,18)
 if style in (0,3,5,7,10):
  # Short lacquer strokes near the valve. No trade marks.
  for i in range(3):plate(119,R-3.8,.45+.044*i,3.6,2.2,marker if i==0 else white)
def caliper():
 # Arc follows this style's rotor. The saddle straddles the friction track.
 a=-pi/2
 lo=D-42;hi=D+9
 assert hi<B-2,(style,hi,B)
 def saddle(x0,x1,r1,r2,angle,span,n,col,bevel=3):
  rows=[]
  for j in range(n+1):
   t=j*2/n-1;phi=angle+t*span
   c=bevel if abs(t)>.98 else 0
   k=r1+c;l=r2-c; chamfer=min(bevel,(x1-x0)*.3,(r2-r1)*.35)
   sec=[(x0,k+chamfer,-165),(x0+chamfer,k,-107),(x1-chamfer,k,-73),(x1-c,k+chamfer,-24),
        (x1-c,l-chamfer,24),(x1-chamfer,l,73),(x0+chamfer,l,107),(x0,l-chamfer,165)]
   rows.append([vertex(xyz(x,r,phi),xyz(cos(phiN*pi/180),sin(phiN*pi/180),phi,.5*t if c else 0),
                       col,.92 if x>=x1-bevel else .72) for x,r,phiN in sec])
  for prev,row in zip(rows,rows[1:]):g.connect(prev,row)
  for side,row in [(-1,rows[0]),(1,rows[-1])]:
   g.face(*[vertex(v[:3],xyz(0,0,angle+side*span,side),col,.66) for v in row])
 span=.385 if style in (0,2,3,6,7,10) else .32
 saddle(42,55,lo,hi,a,span,9,red)
 saddle(3,14,lo+1,hi,a,span,6,graphite)
 saddle(10,50,D+2,hi,a,span*.86,7,red,1.6)
 for d in (-1,1):
  saddle(54,60,lo+4,hi-4,a+d*span*.57,span*.31,4,red,2.2)
  bolt(60,D-12,a+d*span*.67,4.3,steel)
  saddle(54.8,56.8,lo+6,hi-4,a+d*span*.205,.016,2,graphite,0.45)
 # Fine inset stripe across the center of the fixed bridge.
 for j in (-1,0,1):plate(55.8,D-16,a+j*.043,1.85,8.3,white,.25)

def generate():
 global style,R,D,g,coat,deep,B,lip
 parts=[];records=[]
 for style,(R,D) in enumerate(sizes):
  coat=(*coats[style],145 if style!=5 else 97,1)
  deep=style in (1,8,9,11)
  B=R-(33 if deep else 23)
  lip=90 if deep else 108
  g=Part()
  casing();barrel();rotor();center();spokes()
  wheel=g;records.append(g.encode())
  g=Part();caliper();records.append(g.encode())
  parts.append((wheel,g))
  print('%02d %-12s %5dv %5dt + %3dt = %d'%(style,names[style],len(wheel.p),wheel.count,g.count,wheel.count+g.count))
 offsets=np.cumsum([104]+list(map(len,records)),dtype='<u4')
 return b'R155'+offsets.tobytes()+b''.join(records),parts
if __name__=='__main__':
 data,models=generate()
 if len(sys.argv)>1:
  assert all(w.count+c.count<=9754 for w,c in models)
  Path(sys.argv[1]).write_bytes(data)
