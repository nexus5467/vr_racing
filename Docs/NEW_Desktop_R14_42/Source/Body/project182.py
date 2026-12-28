"""R14.42 · CPU orthographic mesh inspection, 1440 x 810.
python -B project182.py OLD NEW OUT [Door Quarter Rocker Apron]
OLD / NEW: Resources directories with R174Studio and R174Driver, .bytes.
Requires Python 3, NumPy, Pillow and Windows fonts in %WINDIR%/Fonts.
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont
import os,sys,struct,hashlib
from functools import lru_cache

PANELS=dict(
  Door=('01','车门外板','DOOR SKIN',(-.954,.610,-.332),(-.975,.195,.107),.813),
  Quarter=('02','后翼子板','REAR QUARTER',(-.730,.926,-1.862),(-.65,.657,-.42),.563),
  Rocker=('03','侧裙上沿','ROCKER TRANSITION',(.922,.346,-.379),(.994,.081,-.123),.490),
  Apron=('04','后保险杠','REAR BUMPER',(.712,.606,-2.134),(.633,.118,-.764),.553))
EXPECTED={
    'Studio':('531e729beb2eddc31c5b176dceb6955c341276987a4998c3b86112fc1663cc86','61011c98c40b428e26d6e60093cbe9502d4ddae882bfc07031a577829dc51037'),
    'Driver':('91d439b92cd3f500437c197a0361faddd7ab47647f28c97893a643200f1bfdef','381f3d8d73cd8e77d94069aa36305a632d1c9692ce5e340c826ae95ab74de4b8')}
COLORS=[(255,116,101),(57,251,211)]
FG=(233,241,248)
MUTED=(153,176,196)
DARK=(10,18,28)
LINE=(49,66,83)
FONT=Path(os.environ.get('WINDIR','C:/Windows'))/'Fonts'
@lru_cache(None)
def font(size,name='msyh'):
    return ImageFont.truetype(str(FONT/(name+('.ttc' if 'msyh' in name else '.ttf'))),size)
def text(d,xy,s,size,fill=FG,name='msyh',anchor='lm'):
    d.text(xy,s,fill=fill,font=font(size,name),anchor=anchor)
def unit(a):
    return a/np.maximum(np.linalg.norm(a,axis=-1,keepdims=True),1e-18)
def read(base,tier,k):
    raw=(base/('R174'+tier+'.bytes')).read_bytes()
    assert hashlib.sha256(raw).hexdigest()==EXPECTED[tier][k]
    n,m=struct.unpack_from('<ii',raw)
    v=np.frombuffer(raw,'<f4',7*n,8).reshape(-1,7).astype(float)
    f=np.frombuffer(raw,'<i4',m,8+28*n).reshape(-1,3)
    return v,f
def edges(f):
    a=np.roll(f,1,1).astype('i8');b=np.roll(f,-1,1).astype('i8')
    return np.minimum(a,b)*200000+np.maximum(a,b)
def load(a,b,tier):
    (u,f),(v,g)=read(a,tier,0),read(b,tier,1)
    assert u.shape==v.shape and f.shape==g.shape
    A=edges(f);B=edges(g)
    delta=np.linalg.norm(u[:,:3]-v[:,:3],axis=1)*1000
    return ((u,f,~np.isin(A,B),delta),(v,g,~np.isin(B,A),delta))
def project(p,centre,direction,span,width,height):
    axis=unit(np.array(direction))
    right=unit(np.cross(axis,[0.,1.,0.]))
    up=unit(np.cross(right,axis))
    basis=np.stack([right,-up,axis],axis=1)
    q=(p-centre)@basis
    q[...,:2]*=width/span
    q[...,:2]+=np.array([width*.5,height*.5])
    return q,basis
def visible(xyz,faces,w,h):
    # Z-buffer. Compute exact barycentric depths, including non-visible
    # back faces. Subsequent wire strokes are evaluated only on the winner.
    p=xyz[faces]
    low=np.maximum(0,np.ceil(p[:,:,:2].min(1))).astype(int)
    high=np.minimum([w-1,h-1],np.floor(p[:,:,:2].max(1))).astype(int)
    dim=np.maximum(high-low+1,0);counts=dim.prod(1)
    ids=np.flatnonzero(counts>0)
    # Keep the peak memory bounded when the projection contains long faces.
    ids=ids[np.argsort(counts[ids],kind='stable')]
    accumulated=np.cumsum(counts[ids])
    depth=np.full(w*h,-np.inf)
    owner=np.full(w*h,-1,dtype='i4')
    bary=np.zeros((w*h,3),dtype='f4')
    j=0
    while j<len(ids):
        end=np.searchsorted(accumulated,accumulated[j]+140000,'right')
        run=ids[j:end];j=end
        n=counts[run]
        tid=np.repeat(run,n)
        idx=np.arange(len(tid))-np.repeat(np.cumsum(n)-n,n)
        px=low[tid,0]+idx%dim[tid,0];py=low[tid,1]+idx//dim[tid,0]
        a,b,c=p[tid].transpose(1,0,2)
        dx=px-a[:,0];dy=py-a[:,1]
        ex=b[:,0]-a[:,0];ey=b[:,1]-a[:,1];fx=c[:,0]-a[:,0];fy=c[:,1]-a[:,1]
        det=ex*fy-ey*fx
        den=np.where(abs(det)>1.e-10,det,1)
        u=(dx*fy-dy*fx)/den;v=(ex*dy-ey*dx)/den;r=1-u-v
        take=(u>=-1.e-8)&(v>=-1.e-8)&(r>=-1.e-8)&(abs(det)>1.e-10)
        pix=(py*w+px)[take]
        z=(r*a[:,2]+u*b[:,2]+v*c[:,2])[take]
        np.maximum.at(depth,pix,z)
        win=depth[pix]==z
        at=pix[win]
        owner[at]=tid[take][win]
        bary[at]=np.stack([r[take][win],u[take][win],v[take][win]],1)
    return owner,bary

def panel(mesh,centre,eye,span,w,h,k,context=False):
    v,f,swap,delta=mesh
    xyz,basis=project(v[:,:3],centre,eye,span,w,h)
    owner,bary=visible(xyz,f,w,h)
    Y,X=np.ogrid[0:h,0:w]
    grid=((X%41==0)|(Y%41==0))*3.5
    bg=grid+10*np.exp(-2.5*((X/w-.51)**2+(Y/h-.46)**2))
    img=(bg[:,:,None]+np.array([12.,21.,30.])).astype('uint8').reshape(-1,3)
    good=np.flatnonzero(owner>=0)
    normals=v[:,3:6]@basis
    # Altitude of each vertex in pixels. Its barycentric weight maps to
    # the perpendicular distance from that vertex's opposite edge.
    tr=xyz[f,:2]
    e=tr[:,1]-tr[:,0];r=tr[:,2]-tr[:,0]
    area=np.abs(e[:,0]*r[:,1]-e[:,1]*r[:,0])
    extent=np.linalg.norm(np.roll(tr,1,1)-np.roll(tr,-1,1),axis=2)
    alt=area[:,None]/np.maximum(1.e-9,extent)
    for i in range(0,len(good),87000):
        where=good[i:i+87000];idx=owner[where];tri=f[idx];p=bary[where]
        N=unit(np.einsum('ij,ijk->ik',p,normals[tri]))
        light=np.clip(N@[-.44,-.63,.59],0,1)
        facing=np.clip(N[:,2],0,1)
        # Matte inspection light. No wire may draw across an occluding panel.
        field=.24+.47*light+.24*facing+.11*(1-facing)**4
        if context:
            img[where]=(field[:,None]*[155,187,215]).astype('uint8')
            continue
        shade=field[:,None]*[94,130,159]
        change=np.sum(delta[tri]*p,1)
        amount=.95*np.sqrt(np.minimum(change/.58,1))
        colour=field[:,None]*[234,158,78]
        shade+=(colour-shade)*amount[:,None]
        dist=alt[idx]*p*.5  # two samples per axis in close views
        line=np.clip(1.02-dist.min(1),0,1)*.86
        shade+=([15,29,41]-shade)*line[:,None]
        halo=np.where(swap[idx],dist,1.e5).min(1)
        mark=np.clip(1.92-halo,0,1)
        shade+=(np.asarray(COLORS[k])-shade)*mark[:,None]
        img[where]=shade.clip(0,255).astype('uint8')
    return Image.fromarray(img.reshape(h,w,3))

def plate(d,x,y,tag,label,w):
    d.rounded_rectangle((x,y,x+w,y+39),radius=5,fill=(11,21,33))
    text(d,(x+13,y+19),tag,17,(102,184,214),'consolab')
    text(d,(x+52,y+18),label,19,FG,'msyhbd')
def compose(meshes,name,k):
    index,cn,en,centre,eye,span=PANELS[name]
    sheet=Image.new('RGB',(1440,810),DARK)
    d=ImageDraw.Draw(sheet)
    accent=COLORS[k]
    text(d,(37,30),'812   /   BODY SURFACE   /   '+index+'   '+en,18,(135,177,202),'consolab')
    text(d,(35,76),cn,38,FG,'msyhbd')
    titleX=57+len(cn)*38
    text(d,(titleX,79),'局部拓扑对照',23,MUTED,'msyh')
    text(d,(1403,37),['R14.41','R14.42'][k],32,accent,'consolab','rm')
    text(d,(1403,80),['原始网格','新做网格'][k],20,FG,'msyhbd','rm')
    transforms=[((36,122,891,583),'Studio'),((947,122,457,299),'Driver')]
    for (x,y,w,h),tier in transforms:
        subsection=panel(meshes[tier][k],centre,eye,span,w*2,h*2,k)
        subsection=subsection.resize((w,h),Image.Resampling.LANCZOS)
        sheet.paste(subsection,(x,y))
        d.rectangle((x,y,x+w,y+h),outline=LINE)
        plate(d,x+15,y+15,'01' if tier=='Studio' else '02',
               '展厅近景' if tier=='Studio' else '驾驶模型',151)
        width=round(.05*w/span)
        xx=x+w-width-29;yy=y+h-23
        d.rounded_rectangle((xx-13,yy-36,xx+width+13,yy+10),radius=4,fill=(10,19,29))
        d.line((xx,yy,xx+width,yy),fill=FG,width=2)
        for x1 in (xx,xx+width):d.line((x1,yy-5,x1,yy+2),fill=FG,width=2)
        text(d,(xx+width/2,yy-20),'50 mm',15,FG,'consola','mm')
    sec=(947,439,457,266)
    x,y,w,h=sec
    # Same side of the car as the close view. The locator uses only the
    # enamel mesh so glass, tyres and other assemblies remain open.
    origin=(0,.685,.016);side=(np.sign(eye[0]),.27,.16*np.sign(eye[2]))
    thumb=panel(meshes['Studio'][k],origin,side,5.25,w*2,h*2,k,True)
    sheet.paste(thumb.resize((w,h),Image.Resampling.LANCZOS),(x,y))
    d.rectangle((x,y,x+w,y+h),outline=LINE)
    text(d,(x+17,y+24),'在车身上的位置',18,FG,'msyhbd')
    text(d,(x+w-17,y+24),'812',18,MUTED,'consolab','rm')
    marker=project(np.array(centre),origin,side,5.25,w,h)[0]
    cx,cy=int(x+marker[0]),int(y+marker[1])
    R=round(span*w/5.25*.5)
    d.ellipse((cx-R-1,cy-R-1,cx+R+1,cy+R+1),outline=DARK,width=4)
    d.ellipse((cx-R,cy-R,cx+R,cy+R),outline=accent,width=2)
    d.ellipse((cx-3,cy-3,cx+3,cy+3),fill=accent)
    text(d,(x+17,y+h-24),'仅显示漆面网格',16,MUTED)
    text(d,(x+w-17,y+h-24),'正交投影',16,MUTED,'msyh','rm')
    d.line((38,752,84,752),fill=accent,width=4)
    text(d,(99,751),['替换前的对角线','重接后的对角线'][k],20,FG,'msyhbd')
    text(d,(353,751),'顶点位移',19,MUTED)
    for i in range(170):
        t=i/169
        base=np.array([94,130,159])
        rgb=.86*(base+.95*t**.5*(np.array([234,158,78])-base))
        d.line((451+i,741,451+i,760),fill=tuple(rgb.astype(int)))
    text(d,(449,779),'0',15,MUTED,'consola')
    text(d,(623,779),'0.58+ mm',15,MUTED,'consola','rm')
    text(d,(1403,752),'新旧版视角和比例一致，色带显示位移，保持实际形状。',18,MUTED,'msyh','rm')
    return sheet

if __name__=='__main__':
    old,new,out=map(Path,sys.argv[1:4])
    out.mkdir(exist_ok=True,parents=True)
    meshes={tier:load(old,new,tier) for tier in EXPECTED}
    for name in sys.argv[4:] or PANELS:
        for k,prefix in enumerate(('Old','New')):
            im=compose(meshes,name,k)
            path=out/(prefix+name+'.png')
            im.save(path,compress_level=6)
            print(path.name,im.size,flush=True)
