from rear import *
def rear_gt(t,i):
 if i==0:
  g=facing(t,(0,898,-822),.062)
  g.slab(O,309,258,153,Rim,48,9,6)
  g.slab(-Z*10,272,224,38,Hide,39,7,5)
  g.rim(-Z*12,249,205,36,7,2.1,Stitch,5)
  g.slab((0,-19,-16),204,119,33,Velvet,26,7)
  g.slab((0,48,-23),206,24,21,Carbon,9,2)
  g.slab((0,45,-27),66,10,16,Edge,4,2)
  g.slab((0,52,-28),43,3,13,Metal,1.2,.33)
  for s in [-1,1]:
   grille(g,(s*214,46,7),52)
   g.slab((s*206,16,13),151,201,115,Rim,38,9,5)
   g.slab((s*217,-23,8),105,6,12,Edge,2.2,1)
   g.slab((s*217,-24,7),67,3,10,Accent,1,.3)
   for k in range(3):g.slab((s*217,-38-k*7,9),82-k*6,3,11,Black,1,.5)
  g.slab((0,114,12),571,24,109,Carbon,11,4)
  g.slab((0,114,10),524,3,11,Accent,1.3,.4)
  return
 # Short fixed divider beneath the glazing over the power unit.
 g=facing(t,(0,660,-443))
 g.slab(O,1086,352,59,Carbon,52,12,5)
 g.slab((0,110,-11),1020,37,39,Velvet,16,4)
 g.slab((0,121,-12),973,4,16,Accent,1.5,.6)
 g.slab((0,0,-19),343,181,26,Edge,25,7)
 g.slab((0,0,-23),321,148,13,Black,27,5)
 for k in range(9):g.slab((0,(k-4)*14,-26),278-4*abs(k),6,9,Carbon,2.2,.57)
 for s in (-1,1):
  grille(g,(s*249,4,-8),58)
  g.slab((s*398,-19,-3),161,187,43,Mesh,36,8,4)
  # Dissipator blades under the rear screen. Keep the view to the horizon open.
  q=top(t,(s*143,910,-801))
  q.slab((0,0,0),185,495,118,Carbon,27,6)
  for j in range(8):
   q.at((0,(j-3.5)*54,-4),rx(.082)).slab(O,160,30,15,Edge if i==4 else Rim,9,2)
  q.slab((s*94,0,-9),6,440,14,Accent,2,.54)
def competition(t,i):
 s34=i==15
 w=1320 if s34 else 1207
 y=575 if s34 else 556
 z=-690 if s34 else -718
 c=facing(t,(0,y,z),.613)
 h=551 if s34 else 396
 c.slab((0,h*.5,0),w,h+142,121,Velvet,42,9,5)
 for sign in [-1,1]:
  c.slab((sign*w*.321,h*.48,-7),w*.32,h*.84,78,Carbon,32,5)
  c.rim((sign*w*.321,h*.48,-9),w*.31,h*.80,28,9,2.5,Edge,4)
  for k in (-1,1):
   for u in (-1,1):bolt(c,(sign*w*.321+u*w*.13,h*.48+k*h*.32,-11),5)
  c.slab((sign*w*.31,h*.17,-12),w*.24,6,15,Accent,2,.71)
  quarter(t,sign,w,y,-366,-937,880,Carbon)
 deck=top(t,(0,y,-557))
 deck.slab(O,w,441,106,Rim,38,9,5)
 for k in [-1,1]:
  deck.slab((w*.252*k,0,-4),468,334,28,Velvet,41,6)
  deck.rim((w*.252*k,0,-5),437,305,26,10,3.2,Stitch,4)
 # Harness reinforcement and X-brace behind the seat shoulders.
 for sign in (-1,1):
  t.bar((sign*w*.404,554,-576),(-sign*w*.401,914,-744),17,Edge if s34 else Carbon,14)
  t.bar((sign*w*.425,562,-578),(sign*w*.425,914,-744),19,Edge,14)
  t.bar((sign*w*.39,895,-735),(sign*w*.438,895,-735),34,Metal,14)
  for d in [-1,1]:
   x=sign*(350+71*d)
   strap(t,[(x,833,-677),(x,864,-669),(x,881,-641),(x,892,-539),(x,902,-371),(x,890,-289)],42)
 t.bar((-w*.438,853,-649),(w*.438,853,-649),22,Carbon,18)
 for j in [-1,1]:
  t.bar((j*23,853,-649),(j*41,853,-649),23.5,Accent,12)
 # Secured equipment case on the transmission tunnel.
 bin=top(t,(0,y+131,-509))
 bin.slab(O,291,205,125,Edge,22,6,4)
 bin.slab(-Z*6,269,187,27,Black,21,4)
 for k in (-1,1):
  bin.slab((93*k,0,-9),23,204,17,Rim,7,2)
  bin.slab((93*k,55,-13),31,41,12,Metal,5,1.6)
  bin.slab((93*k,55,-15),19,31,6,Black,4,1)
def trail(t):
 g=facing(t,(0,857,-276))
 g.slab(O,1382,493,50,Rim,42,7)
 g.slab((0,113,-7),1215,244,39,Hide,31,8)
 g.slab((0,229,-16),1215,37,51,Velvet,17,6)
 g.slab((0,232,-17),1176,4,12,Stitch,1.6,.5)
 g.rim((0,445,25),1176,389,32,16,18,Black,5)
 g.slab((0,87,-22),425,236,43,Edge,21,5)
 g.slab((0,87,-26),395,212,31,Mesh,15,4)
 for j in range(7):g.slab((0,9+j*26,-30),366,7,10,Rim,2.1,.64)
 for s in (-1,1):
  grille(g,(s*352,133,-11),76)
  g.slab((s*571,253,-34),47,75,48,Edge,16,5)
  g.bar((s*564,266,-38),(s*578,266,-38),13,Metal)
 # Liner and ribs sit just over the original bed. Stay inside the wheel humps.
 q=top(t,(0,564,-1178))
 q.slab(O,787,1577,39,Boot,38,8,4)
 for k in range(-6,7):q.slab((k*58,0,-12),26,1500,25,Rim,10,3)
 for s in [-1,1]:
  q.slab((s*361,0,-10),23,1450,25,Edge,5,2)
  for h in (-1,1):q.slab((s*360,h*630,-17),51,95,24,Metal,11,3)
def make_back(i):
 g=Tool()
 if i in bench:benchseat(g,i)
 elif i in (0,4,10):rear_gt(g,i)
 elif i in (13,15):competition(g,i)
 elif i==17:trail(g)
 return g.b.finish()
