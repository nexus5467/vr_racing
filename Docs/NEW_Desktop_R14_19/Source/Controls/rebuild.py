"""Regenerate the R159 contact controls in the R158 CAB3; Python 3.10+, NumPy, SciPy."""
from forms import *
from pathlib import Path
import hashlib,sys,io
Thread,Alloy,Tread,Grain,Gun,Pipe,Index=range(20,27)
DT=np.dtype([('p','<f4',(3,)),('n','i1',(3,)),('m','u1'),('a','u1'),('k','u1')])
slots=[0,1,3,4,6,7,9,10,12,13,15,17]
starts=[0,1678,1312,1416,1312,1416,1678,1416,1416,0,0,0]
sizes=[42,33.4,37,38,37,38.8,34,38,39,37.4,38,37.6]
def skin(v,keep,i,g):
 # Retain every measured grip station and assign the exact section normals.
 s=slots.index(i);a=starts[s];r=sizes[s]/2
 section=v[a:a+8192].reshape(256,32)
 assert np.all(section['m']==Rim)
 grid=section['p'].astype(float)*1000
 c=grid.mean(1);u=norm(grid[:,0]-c)
 n=norm(grid-c[:,None])
 err=np.max(abs(np.linalg.norm(grid-c[:,None],axis=-1)-r))
 assert err<.001
 section['n']=np.rint(n*127)
 # Feather the old AO over the thumbs to remove the imprint of the previous cord.
 shade=section['a'].astype(float)
 for axis in (0,1):shade=(2*shade+np.roll(shade,1,axis)+np.roll(shade,-1,axis))*.25
 section['a']=np.rint(shade)
 x,y,_=c.T
 j=a+8192
 for sign in (1,-1):
  runs=np.flatnonzero((x*sign>109)&(y<109)&(y>-103))
  # Two old wrapped cords and the V-shaped stitches, before the four binding rings.
  m=2*(5*len(runs)+2)+34*len(runs[1:-1:2])
  assert set(v['m'][j:j+m])<={Stitch,Gold,Accent} and set(v['m'][j+m:j+m+512])<={Black,Edge,Metal}
  keep[j:j+m]=False;j+=m+512
  def path(q,o):
   return c[runs]+(r+o)*(u[runs]*cos(q)+Z*sin(q))
  # Two raised, rolled edges bury the darker bed. Alternating diagonals
  # span a 5.2 mm opening and have separate heights at the crossing.
  ix=np.unique(np.r_[np.arange(0,len(runs),2),len(runs)-1])
  for d in (-1,1):
   g.sweep(path(3.99+d*3.24/r,-.22)[ix],.97,Pipe,5,Z)
   g.sweep(path(3.99+d*2.69/r,.42)[ix],.50,Thread,4,Z)
  for sgn in (1,-1):
   a1=path(3.99+sgn*2.72/r,.40)
   a2=path(3.99-sgn*2.72/r,.40)
   for k in range(0,len(runs)-2,2):
    mid=path(3.99,.88 if sgn==1 else .27)[k+1]
    g.sweep([a1[k],mid,a2[k+2]],.54 if sgn==1 else .47,Thread,4,Z)
 # Debossed joins on the inner rim, behind the front shoulder.
 for side in [1,-1]:
  ids=np.where(y*side>(110 if side>0 else 104))[0]
  if len(ids)<6:continue
  if side==1:ids=ids[np.argsort(x[ids])]
  for a0,depth,mt,rad in [(3.57,-.28,Pipe,1.15),(3.60,.42,Stitch,.54)]:
   g.sweep((c+(r+depth)*(u*cos(a0)+Z*sin(a0)))[ids[::2]],rad,mt,4,Z)
 return err
def screw(t,p,r=2.6):
 q=t.at(p);q.button(O,r,2,Gun,10);q.button(-Z*.25,r*.57,1,Black,6)
def pedal(g,k,i):
 # Body, suspension, hinge and pads use the unchanged R158 rotation centre.
 t=g.at(O,rx(-.21)).at((0,-142,-58))
 w,h,rows=(54,107,6) if k==1 else (90,67,4)
 t.slab(O,w,h,15,Gun,10,3,3)
 t.slab(-Z*3,w-4,h-5,6,Alloy,8,1.9,3)
 t.rim(-Z*3.35,w-5,h-6,8,2,.95,Metal,2)
 race=i in (0,4,7,10,12,13,15)
 for y in np.linspace(-h*.305,h*.305,rows):
  if race:
   for d in (-1,1):
    t.at((d*(w-11)*.245,y,-5.1),rz(d*.083)).slab(O,(w-18)*.5,6.3,4,Tread,2.9,.98,1)
  else:t.slab((0,y,-5.1),w-17,6.3,4,Tread,2.9,.98,2)
 for d in (-1,1):
  screw(t,(d*(w/2-11),d*(h/2-9),-3.72),2.28)
 t.bar((0,8,10),(0,142,58),11,Gun,12)
 t.bar((-15,12,14),(15,12,14),8,Edge,10)
def paddle(g,k,i):
 s=-1 if k==6 else 1
 if i==0:
  a=g.at(O,rx(.26)).at((s*55,0,-26))
  a.bar((-s*55,0,25),(0,0,14),10,Gun,14)
  w,h,y=42,181,59
 else:
  a=g.at((0,15,-17));w,h,y=36,140,44
 # Machined spine and bright chamfer, with inset non-emitting legend.
 a.slab(O,w,h,11,Gun,16,3,5)
 a.rim(-Z*1.85,w-1,h-2,15,5,2.7,Alloy,4)
 a.slab(-Z*1,w-5,h-6,5,Carbon,13,2,4)
 for j in range(1+(s>0)):
  a.at((0,y,-2.1-j*.16),rz(pi/2*j)).slab(O,19,2.8,2,Index,1,.41,1)
 for j in range(3):
  a.slab((0,-y+6+j*7,-2),w-17,2.6,2,Edge,1,.36,1)
 for d in (-1,1):screw(a,(0,d*(h*.5-10),-2.1),2.6)
def lever(g,i):
 legacy=i>=13
 start,end,r=((0,119,-12),(0,225,-24),14) if legacy else ((-9,130,-32),(-13,211,-53),12)
 a,b=np.array(start),np.array(end)
 g.bar(O if legacy else (0,-32,0),a+(b-a)*.42,8 if legacy else 7,Alloy,16)
 length=np.linalg.norm(b-a)
 t=g.at(a,frame(b-a,Z))
 t.turn(O,[(r-3,-4),(r,-1),(r+1,4),(r,14),(r-.6,length*.49),(r+1,length-19),(r+.9,length-7),(r-1,length-2),(r-5,length+1)],Grain,24)
 for h in [0,length-9]:
  t.washer(Z*h,r+1.45,3.7,2.7,Alloy,18)
 t.washer(Z*5,r+1.27,2.4,2.3,Accent,18)
 for d in (-1,1):
  t.sweep([(r0*.72*d,-r0*.7,h) for r0,h in [(r+.2,8),(r,14),(r-.5,length*.49),(r+1,length-19),(r+1,length-10)]],.65,Stitch,5,Y)
 q=g.at(b+[0,-9,-r-.86]);q.button(O,6.5,6,Gun);q.button(-Z*.7,4.9,4,Accent)
def gear(g,i):
 t=g.at(O,rx(pi/2))
 bronze=i in (1,17)
 mt=Gold if bronze else Alloy
 if i>=13:
  # The legacy console mounting block stays fixed under the flexible lower skirt.
  tip=t.at(-Z*88)
  tip.turn(O,[(22,-53),(29,-50),(35,-42),(39,-28),(40,-12),(39,8),(37,20),(32,31),(29,42)],Grain,36)
  tip.washer(-Z*1,40.6,2.6,1.65,Pipe,36)
  tip.washer(Z*23,37,6,5,mt,32);tip.washer(Z*30,34,3,4,Accent,32)
  tip.turn(O,[(28,34),(31,39),(36,48),(35,53),(33,57),(43,65),(46,71),(43,76),(58,86),(65,98),(65,117)],Boot,26)
  for side in [-1,1]:
   path=np.array([(r*side*.76,-r*.65,z) for r,z in [(31,39),(36,48),(35,53),(33,57),(43,65),(46,71),(43,76),(58,86),(65,98)]])
   tip.sweep(path,1.16,Pipe,6,X)
  top=tip.at(-Z*56);radius=23
 else:
  t=t.at(-Z)
  if i in (1,9):t.washer(-Z*7,18,4,3,mt)
  else:
   steps=[(54,4),(55,11),(46,16),(43,22),(44,26),(32,31),(32,36),(19,43),(14,50)]
   t.loft([np.c_[ring2(2*r,2*r*1.17,r*.69,4)+[0,-.18*z],np.full(20,-z)] for r,z in steps[::-1]],Boot)
   t.button((0,-10,-52),14,10,mt)
   for d in (-1,1):
    t.sweep([(d*r*.59,-.18*z-r*1.095,-z) for r,z in steps],1,Pipe,6,X)
  tall=i in [7,12]
  stem=t.at(-Z*3,rx(-.182))
  length=134 if tall else 93
  stem.button(-Z*length,8 if tall else 6,length,Gun if tall else mt,20)
  a=stem.at(-Z*length)
  a.washer(Z*12,11,11,3,mt,22)
  a.washer(Z*17,11.3,2,2,Accent if tall else Gun,22)
  if tall:
   a.turn(O,[(11,-45),(14,-43),(16,-38),(16,-34),(15,-12),(16,0),(15,4),(11,8)],Grain,28)
   a.washer(-Z*38,16.5,4,2.3,mt,28)
   a.button(-Z*46,11,4,Accent)
   a.slab((0,0,-46.5),10,1.6,1.5,Index,.7,.28,1)
   return
  a.turn(O,[(11,-24),(15,-22),(21,-16),(24,-10),(26,-2),(25,5),(22,12),(15,20),(10,21)],Wood if i in (1,9) else Grain,32)
  a.washer(Z*15,20,4,5,mt,28)
  top=a.at(-Z*26);radius=13
 # Raised metal bezel and non-emissive enamel legends.
 top.button(O,radius,5,mt,32);top.button(-Z*.44,radius*.84,2,Gun,32)
 if i==15:
  # R13Cockpit sets gate.y=-stroke. R13Motion maps that to chassis Z.
  # This knob's local +Y points forward: downshift forward, upshift aft.
  top.slab((0,-9.4,-.82),2.3,11.6,1.2,Index,.6,.16,1)
  top.slab((0, 9.4,-.82),11.6,2.3,1.2,Index,.6,.16,1)
  top.slab((0,   0,-.82),3.6,1.5,1.2,Index,.6,.16,1)
  top.slab((0,-9.4,-.94),11.6,2.3,1.5,Index,.6,.19,1)
  return
 r=radius*.45
 for dx in (-r,0,r):top.slab((dx,0,-.82),radius*.083,r*2,1.2,Index,.5,.16,1)
 top.slab((0,0,-.94),r*2,1.33,1.5,Index,.55,.19,1)
def rotor(g):
 a=g.at(O,rx(pi/2))
 a.button(Z*5,40.9,10,Black,32)
 a.washer(Z*4,37.8,4,3.9,Alloy,36)
 a.turn(O,[(27,-5),(31,-3),(32,1),(32,5),(27,8)],Gun,40)
 a.button(-Z*5.5,27,4,Grain,36)
 a.washer(-Z*5.3,28.6,4,1.85,Alloy,36)
 a.slab((0,19,-6.3),2.4,12,2,Lamp,1,.23,1)
 for j in range(28):
  a.at(O,rz(2*pi*j/28)).slab((0,31,-3.32),1.9,3.4,7,Alloy,.68,.3,1)
def mode(g,k):
 a=g.at(O,rx(pi/2))
 a.slab(O,29,24,7,Red if k==12 else Grain,5,1.6,3)
 a.rim(-Z*.44,29,24,5,2,1,Gun,2)
 if k==12:a.washer(-Z*.68,4.6,2,1.6,Index,20)
 else:
  for d in [-1,1]:
   a.at((d*2.6,0,-.68),rz((1 if k==11 else -1)*d*.61)).slab(O,7.4,1.72,1.6,Index,.65,.22,1)
def generated(t,ch,v):
 pts,faces,n,mt=t.b.finish()
 out=np.empty(len(pts),dtype=DT)
 out['p']=pts*.001;out['n']=np.rint(n*127);out['m']=mt;out['k']=ch
 # Transfer nearby baked occlusion, with bounds for new raised and recessed trim.
 from scipy.spatial import cKDTree
 d,ids=cKDTree(v['p'].astype(float)*1000).query(pts,k=5)
 w=1/(.25+d)
 b=np.sum(w*v['a'][ids],axis=1)/np.sum(w,axis=1)
 out['a']=np.rint(np.clip(.73*b+np.where(mt==Pipe,63,16),6,198))
 return out,faces
def rebuild(data):
 assert hashlib.sha256(data).hexdigest()=='cc56abd07c0e65a807621053306e58cff38e3e273a030fc68cdbE44da615cbbd'.lower()
 src,dst=io.BytesIO(data),io.BytesIO()
 dst.write(src.read(8));lines=['slot,cab_id,part,vertices_before,vertices_after,faces_before,faces_after,delta_faces,channels,diameter_mm,section_radius_error_mm']
 for i in range(20):
  piv=src.read(180);dst.write(piv)
  pivots=np.frombuffer(piv,'<f4').reshape(15,3).astype(float)*1000
  for part in range(2):
   head=src.read(8);nv,ii=struct.unpack('<ii',head)
   block=src.read(nv*18+ii*2)
   if i not in slots:
    dst.write(head+block);continue
   v=np.frombuffer(block,DT,nv).copy();faces=np.frombuffer(block,'<u2',ii,nv*18).reshape(-1,3)
   keep=v['k']==0;add=[]
   if part:
    g=Tool()
    err=skin(v,keep,i,g);add.append(generated(g,0,v[~keep & (v['k']==0)]))
   channels=np.unique(v['k']).tolist()
   for k in channels:
    if k==0:continue
    g=Tool(t=pivots[k])
    if k in (1,2):pedal(g,k,i)
    elif k==3:gear(g,i)
    elif k==4:lever(g,i)
    elif k==5:rotor(g)
    elif k in (6,7):paddle(g,k,i)
    elif k in (11,12,13):mode(g,k)
    else:raise ValueError(k)
    add.append(generated(g,k,v[v['k']==k]))
   assert np.all(keep[faces].all(1)==keep[faces].any(1))
   old=(np.cumsum(keep)-1)[faces[keep[faces[:,0]]]]
   vertices=[v[keep]];tri=[old]
   for a,f in add:
    tri.append(f+sum(map(len,vertices)));vertices.append(a)
   p=np.concatenate(vertices);f=np.vstack(tri)
   assert len(p)<65000 and f.size<400000 and f.max()<len(p) and f.min()>=0
   assert np.unique(p['k']).tolist()==channels
   for key in ('k','m'):assert np.all(np.ptp(p[key][f],axis=1)==0)
   assert np.all(np.linalg.norm(p['n'].astype(float),axis=-1)>124)
   a,b,c=p['p'][f].transpose(1,0,2)
   assert np.min(np.linalg.norm(np.cross(b-a,c-a),axis=1))>1e-12
   dst.write(struct.pack('<ii',len(p),f.size)+p.tobytes()+f.astype('<u2').tobytes())
   lines.append(','.join(map(str,(slots.index(i),i,'wheel' if part else 'body',nv,len(p),ii//3,len(f),len(f)-ii//3,'|'.join(map(str,channels)),sizes[slots.index(i)] if part else '',round(err,6) if part else ''))))
 assert not src.read()
 return dst.getvalue(),'\n'.join(lines)+'\n'
if __name__=='__main__':
 if len(sys.argv)!=3:raise SystemExit('Usage: python rebuild.py <R158/R12Cabins.bytes> <output-directory>')
 data=Path(sys.argv[1]).read_bytes()
 result,report=rebuild(data)
 out=Path(sys.argv[2]);out.mkdir(parents=True,exist_ok=True)
 (out/'R12Cabins.bytes').write_bytes(result)
 (out/'controls.csv').write_bytes(report.encode())
 print(report,hashlib.sha256(result).hexdigest())
