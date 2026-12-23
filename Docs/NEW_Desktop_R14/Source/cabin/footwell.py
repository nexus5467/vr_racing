"""Driver-visible footwells, carpet and threshold. Coordinates in millimetres.
The front mat datum is shared with the existing R14 tunnel and floor pads.
The table records the top of the mat, aft and forward extent, inner sill line,
step above the mat, front of scuff plate and its rear limit beside the seat.
No changes to the rear compartment, controls, track or seats.
"""
from forms import *
# Measured from the original Body/Near/door assemblies and driver eye point.
fits={
 0:(208,-178,478,648,111,104,-501),
 1:(437,-371,269,675,34,175,-412),
 3:(336,-90,550,682,60,439,-208),
 4:(256,-72,568,651,72,371,-190),
 6:(377,-218,422,587,39,302,-345),
 7:(396,-215,425,667,71,364,-372),
 9:(309,-368,272,625,62,169,-462),
 10:(256,-79,561,651,72,371,-190),
 12:(309,-372,268,625,62,169,-462),
 13:(249,178,766,604,58,614,28),
 15:(249,216,778,670,64,677,101),
 17:(463,221,823,625,67,692,84)
}
def top(g,at):
 return g.at(at,rx(pi/2))
def threshold(g,i,s,y,edge,step,nose,back):
 # Inboard blade and carpet return share one moulding. The edge just meets
 # the bottom of the door card without crossing its speaker or map pocket.
 premium=i in (1,9)
 race=i in (4,7,10,12,13,15)
 width={0:75,1:92,3:101,4:92,6:68,7:84,9:82,10:92,12:82,13:67,15:64,17:58}[i]
 length=nose-back
 deck=top(g,(s*(edge+width*.5),y+step,.5*(nose+back)))
 deck.slab(O,width,length,step+54,Rim,21,9,4)
 deck.slab((0,0,-2),width-14,length-39,18,Hide,16,4,4)
 # Satin scuff insert, rolled end caps and longitudinal wear strips.
 plate=deck.at((-s*3,0,-4))
 w=min(48,width-25);h=length*.69
 plate.slab(O,w,h,11,Edge if premium or i==3 else Boot,12,3,4)
 plate.slab(-Z*1.47,w-6,h-7,8,Metal if premium else Carbon if race else Rim,10,2,4)
 for j in (-1,1):plate.slab((j*w*.278,0,-2.44),2,h-42,4,Edge if premium else Black,.84,.43,1)
 for j in (-1,0,1):
  plate.at((0,j*13,-2.7),rz(-s*.36)).slab(O,w*.38,3.6,3,Accent if race else Edge,1.4,.46,2)
 deck.slab((s*(width*.5-8),0,-6),11,length-54,15,Black,5,4,3)
 g.bar((s*(edge-1),y+step-12,back+25),(s*(edge-1),y+step-12,nose-25),1.4,Stitch,7)
 # The upper threshold flares into the trim ahead of the door hinge.
 width2=width*.58
 zmax=fits[i][2]+32
 side=g.at((edge*s,y-12,nose-51),ax(X*s,Y,Z))
 rings=[]
 for u in np.linspace(0,1,11):
  r=ring2(width2,step+32+u*127,13,3)
  r[:,0]+=width2*.5-12-(u*u)*21
  r[:,1]+=(step+32+u*127)*.5-22
  rings.append(np.c_[r,np.full(len(r),(zmax-nose+51)*u)])
 side.loft(rings,Velvet)
def heelmat(g,i,s,y,back,end):
 # For the GT and original vehicles which have no added R14 floor mat.
 center,width={0:(392,439),13:(386,377),15:(447,355),17:(436,319)}[i]
 a=top(g,(s*center,y,.5*(back+end)))
 h=end-back
 a.slab(O,width,h,27,Velvet if i!=17 else Boot,36,5,4)
 a.rim(-Z*1.65,width-17,h-17,33,5,4.2,Rim,5)
 a.rim(-Z*1.85,width-27,h-27,29,4,1.78,Stitch,5)
 p=a.at((0,57,-2.2))
 p.slab(O,width*.71,186,14,Rim,22,4,4)
 for j in range(-4,5):
  p.slab((0,j*17,-2.43),width*.6-3*abs(j),5.8,7,Boot if i==17 else Black,2.4,1.34,2)
def kicktrim(g,i,s,y,edge,step,nose,aft):
 # Wrapped lower door return. The visible inner skin runs behind the
 # map pocket and speaker, tying the scuff plate into the door insert.
 if i==0:return
 heritage=i>=13
 x={1:738,3:756,4:707,6:644,7:731,9:696,10:707,12:696,13:643,15:684,17:646}[i]
 height={1:141,3:214,4:176,6:181,7:158,9:162,10:176,12:162,13:426,15:447,17:374}[i]
 back=max(aft-235,-610);end=fits[i][2]+38
 length=end-back
 c=g.at((s*x,y+height*.5-13,(end+back)*.5),ax(Z*s,Y,X*s))
 c.slab(O,length,height+36,81 if not heritage else 58,Boot,37,8,4)
 c.slab(-Z*4,length-43,height+7,34,Velvet,28,7,4)
 c.slab((0,height*.5-9,-7),length-63,19,25,Hide,8,3,3)
 c.slab((0,height*.5-11,-7.7),length-93,2,7,Rim,1,.4)
 if heritage:
  # Low kick guard with two mounting screws, separate return and piping.
  d=c.at((0,7,-8))
  d.slab(O,length*.69,197,42,Hide,38,7,4)
  d.slab(-Z*6,length*.63,153,24,Carbon if i!=17 else Boot,25,5,4)
  d.slab((0,-65,-8),length*.55,3,8,Edge,1.3,.6)
  for endSign in (-1,1):
   bolt(d,(endSign*length*.33,0,-3.8),4.7)
 else:
  # Cover the original coarse sill all the way to the seatback.
  floor=top(g,(s*((x+edge)*.5),y+step-11,(end+back)*.5))
  floor.slab(O,x-edge+38,length,step+41,Velvet,28,7,4)
  if i in (4,10):
   # The original low hypercar console overhangs each mat.
   strip=top(g,(s*112,313,337))
   strip.slab(O,41,595,98,Rim,16,6,4)
   strip.slab((s*8,-6,-2),2.7,544,15,Stitch,1.3,.6)
def draw(g,i):
 if i not in fits:return
 y,back,end,edge,step,nose,aft=fits[i]
 native=i==0 or i>=13
 hand=1 if i in (13,15) else -1
 # The mat remains the highest layer. Keep bindings off the pedals and
 # tuck the underlay below the original sill rather than into the seat.
 for s in (-1,1):
  floor=y-8
  start=min(back-24,aft)
  wall=end+26
  inside={0:113,13:110,15:152,17:173}.get(i,92)
  outer=edge+56
  q=top(g,(s*(inside+outer)/2,floor,.5*(start+wall)))
  q.slab(O,outer-inside,wall-start+24,42,Velvet,27,5,5)
  if native:heelmat(g,i,s,y,back,end)
  threshold(g,i,s,y,edge,step,nose,aft)
  kicktrim(g,i,s,y,edge,step,nose,aft)
  # Stitched outer binding follows the outside of the original floating pad.
  border={0:623,13:586,15:641,17:604}.get(i,582)
  if edge-border>19:
   bead=curve([(s*(border+8),floor+2,back+66),(s*(border+10),floor+2,end-80),(s*(border+8),floor+2,end-18)],14)
   g.sweep(bead,2.24,Boot,7,X)
   g.sweep(bead+3*s*X,1,Stitch,6,X)
  # Bulkhead and bound upper edge, behind the maximum pedal sweep.
  p=g.at((s*(edge+inside)/2,floor+110,wall),rx(.068))
  p.slab(O,edge-inside+28,261,49,Velvet,22,7,4)
  p.slab((0,84,-2),edge-inside-21,43,19,Rim,16,3,3)
  p.slab((0,71,-3.1),edge-inside-58,2,6,Edge,.9,.41,1)
  if s!=hand:
   # A passenger-side raised toe rest and its anti-slip ribs.
   q=p.at((0,-34,-18),rx(.13))
   q.slab(O,(edge-inside)*.78,121,42,Boot,19,5,4)
   for j in range(5):q.slab((0,(j-2)*19,-2.8),(edge-inside)*.63,5.2,7,Rim,2.1,1,1)
  else:
   # Outboard foot rest is next to the fixed pedal backing. Keep a clear
   # lateral gap to the brake on LHD cars and accelerator on RHD cars.
   padEdge=578 if not native else {0:612,13:571,15:622,17:594}[i]
   zped={0:397,1:118,3:391,4:464,6:296,7:295,9:163,10:464,12:163,13:632,15:632,17:669}[i]
   center=min(padEdge,edge-47)
   p=g.at((s*center,y+89,zped+8),rx(.27))
   p.slab(O,72,156,43,Rim,13,5,3)
   p.slab(-Z*2.7,63,140,11,Edge,10,3,3)
   for k in range(6):p.slab((0,(k-2.5)*20,-5.4),46,8,7,Black,3.4,1.3,2)
