"""Orthographic zebra and change-field diagnostic. No engine lighting.
Usage: python zebra.py PATH_TO_KIT OUT.png [WindowsFontsFolder]
"""
from contours import *
from PIL import Image, ImageDraw, ImageFont
data=Path(sys.argv[1]).read_bytes()
new,t=parse(data)[0]
old,_=parse(recover(data))[0]
assert sha256(data).hexdigest()=="7414298f383d9cbf2a7eadbccb01487eb33f6f47ca7d2be480557bae6bc93e83"
delta=length(new[:,:3]-old[:,:3])*1e3
degrees=angles(normals(old[:,3:6]),normals(new[:,3:6]))
v=normals(np.array([-.80,.44,.66]))
right=normals(np.cross(v,[0,1,0]));up=np.cross(right,v)
W,H=784,410
def raster(vertices):
    # Supersample twice per axis, group screen-space tiles by bounding area.
    p=vertices[:,:3]-[-.545,.699,1.397]
    mat=np.stack([right,-up,v],axis=1)
    x,y,d=(p@mat*(2*W/1.72)+[W,H,0]).T
    T=t[dot(cross(p,t),v)>.000000001]
    lo=np.maximum(np.ceil(np.stack([x[T].min(1),y[T].min(1)],1)).astype(int),[0,0])
    hi=np.minimum(np.floor(np.stack([x[T].max(1),y[T].max(1)],1)).astype(int),[2*W-1,2*H-1])
    w,h=(hi-lo+1).T
    use=np.flatnonzero((w>0)&(h>0))
    pix=2*W*2*H
    buf=np.full(pix,-np.inf)
    attrs=np.zeros((pix,5))
    field=np.c_[vertices[:,3:6],delta,degrees]
    for start in range(0,len(use),128):
        ids=use[start:start+128]
        sizes=w[ids]*h[ids]
        entry=np.repeat(ids,sizes)
        loc=np.arange(len(entry))-np.repeat(np.cumsum(sizes)-sizes,sizes)
        X=lo[entry,0]+loc%w[entry];Y=lo[entry,1]+loc//w[entry]
        i,j,k=T[entry].T
        a=x[j]-x[i];b=x[k]-x[i];c=y[j]-y[i];dd=y[k]-y[i]
        det=a*dd-b*c
        beta=((X-x[i])*dd-(Y-y[i])*b)/det
        gamma=(a*(Y-y[i])-c*(X-x[i]))/det
        alpha=1-beta-gamma
        keep=(alpha>=-1e-9)&(beta>=-1e-9)&(gamma>=-1e-9)
        depth=alpha*d[i]+beta*d[j]+gamma*d[k]
        index=Y*2*W+X
        np.maximum.at(buf,index[keep],depth[keep])
        q=keep&(buf[index]==depth)
        attrs[index[q]]=alpha[q,None]*field[i[q]]+beta[q,None]*field[j[q]]+gamma[q,None]*field[k[q]]
    ok=np.isfinite(buf)
    return ok,attrs[ok]
def plot(data,mode):
    ok,s=data
    n=normals(s[:,:3])
    r=2*dot(n,v)[:,None]*n-v
    if mode==0:
        z=dot(r,normals(np.array([.28,.63,.723])))
        bands=.5+.5*np.tanh(3.4*np.sin(z*29.+.38))
        luma=np.clip(.58+.44*dot(n,normals(np.array([-1.,1.6,.45]))),.18,1)
        color=(np.array([38.,58.,77.])+bands[:,None]*np.array([184.,181.,170.]))*luma[:,None]
    else:
        field=s[:,mode+2]
        amount=np.sqrt(np.clip(field/([0.,1.5,2.7][mode]),0,1))
        palette=[[39,53,66],[25,93,124],[43,189,177],[223,218,126],[253,129,75]]
        levels=[0,.18,.46,.70,1]
        color=np.stack([np.interp(amount,levels,c) for c in np.array(palette).T],axis=1)
    rgb=np.full((len(ok),3),[13,23,32],dtype=np.uint8)
    rgb[ok]=color.astype(np.uint8)
    return Image.fromarray(rgb.reshape(H*2,W*2,3)).resize((W,H),Image.Resampling.LANCZOS)
sheet=Image.new('RGB',(2*W+108,2*H+312),(7,15,24))
draw=ImageDraw.Draw(sheet)
fonts=Path(sys.argv[3] if len(sys.argv)>3 else 'C:/Windows/Fonts')
def label(x,y,text,sz,ink=(206,224,237),bold=False):
    font=ImageFont.truetype(str(fonts/("msyhbd.ttc" if bold else "msyh.ttc")),sz)
    draw.text((x,y),text,font=font,fill=ink)
label(42,20,"812   /   车身曲面检测",34,bold=True)
label(1188,33,"NEW   R14.33     ·     OFFLINE     /     812",21,(88,202,195),True)
label(42,80,"R14.32    反射条纹",23)
label(W+66,80,"R14.33    反射条纹",23)
A=raster(old);B=raster(new)
sheet.paste(plot(A,0),(42,122))
sheet.paste(plot(B,0),(W+66,122))
label(42,H+151,"顶点位置变化     /     毫米",22)
label(W+66,H+151,"法线方向变化     /     度",22)
for x,maxval in [(42,1.5),(W+66,2.7)]:
    pos=x+450
    for n in range(261):
        p=np.sqrt(n/260)
        color=tuple(int(np.interp(p,[0,.18,.46,.70,1],c)) for c in np.array([[39,53,66],[25,93,124],[43,189,177],[223,218,126],[253,129,75]]).T)
        draw.line((pos+n,H+163,pos+n,H+174),fill=color)
    label(pos-32,H+154,"0",17)
    label(pos+277,H+154,str(maxval),17)
sheet.paste(plot(B,1),(42,H+197))
sheet.paste(plot(B,2),(W+66,H+197))
label(42,H*2+223,"同机位正交投影，仅绘制车漆外壳。条纹由反射方向计算，用于检查曲面连续性。",20)
label(42,H*2+262,"两版本同为 65,479 个顶点与 118,184 个三角面。下排显示原顶点的变化量，按三角形内插。",18,(137,164,185))
sheet.save(sys.argv[2])
