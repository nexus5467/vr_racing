"""CPU geometry contact sheet. Approximate the two opaque liveries from R162Rival.shader."""
from pathlib import Path
import struct,sys
import numpy as np
from PIL import Image,ImageDraw,ImageFont
src=Path(sys.argv[1]);w,h=1080,570
out=Image.new('RGB',(3*w,2*h),'#0d1520')
def glyph(x,y,n):
 z=np.abs(y)
 shape=np.minimum(z,np.abs(z-.102))
 bars=np.where(z<.05,64,np.where(y>0,1,8))
 sides=np.where(x<0,np.where(y>0,32,16),np.where(y>0,2,4))
 bits={2:91,8:127,7:7,3:79}[n]
 return (((bits&bars)!=0)&(abs(x)<.048)&(shape<.014))|(((bits&sides)!=0)&(abs(abs(x)-.054)<.014)&(abs(z-.051)<.044))
def colour(xyz,normal,kind,eye,slot):
 x,y,z=xyz.T
 glass=kind==3;paint=kind==0
 flat=np.array([.72,.73,.78]) if slot==9 else np.array([.30,.052,.61])
 base=np.full((len(kind),3),[.018,.021,.035])
 base[paint]=flat
 base[glass]=[.013,.042,.073]
 if slot==9:
  red=((y+.018*z)<.423)|((z>.87)&(y>.57)&(abs(abs(x+.237)-.046)<.021))
  base[paint&red]=[.79,.05,.021]
  base[paint&((abs(y+.018*z-.447)<.019)|(y<.245))]=[.018,.022,.034]
 else:
  cut=(abs(x)>.72)&(y<.93)&((abs(y+.197*z-.341)<.098)|(abs(y+.197*z-.493)<.018))
  base[paint&cut]=[.646,.72,.865]
  base[paint&((y<.21)|((y>1.04)&(z< -1.97)))]=[.021,.009,.059]
 px=np.sign(x)*(z-.09);py=y-(.593 if slot==9 else .64)
 px-=.087*py
 badge=(abs(x)>.66)&(px**2+py**2<.225**2)&paint
 ink=glyph(px+.085,py,2 if slot==9 else 7)|glyph(px-.085,py,8 if slot==9 else 3)
 base[badge]=[.009,.015,.021]
 base[badge&~ink&(px**2+py**2<.207**2)]=[.94,.89,.79]
 rim=(kind>=10)&(kind<=17)&(kind%2==0)
 base[rim]=[.317,.305,.278]
 base[kind>=18]=[.93,.167,.02]
 norm=normal/np.maximum(1e-6,np.linalg.norm(normal,axis=1)[:,None])
 nv=norm@eye
 norm*=np.where(nv<0,-1,1)[:,None]
 light=(norm@np.array([.31,.862,.39])).clip(0,1)
 sky=(norm[:,1]*.5+.5)
 shade=.24+.59*light+.24*sky
 ray=2*abs(nv)*norm[:,1]-eye[1]
 spec=np.exp(-((ray-.35)/.16)**2)*.089+np.exp(-((ray+.03)/.048)**2)*.056
 rgb=base*shade[:,None]+np.array([.62,.82,1.])*(spec*(paint|glass|rim))[:,None]
 rgb[kind==4]=[.53,.008,.022]
 rgb[kind==6]=[1,.023,.009]
 rgb[kind==7]=[.38,.017,.012]
 rgb[kind==8]=[.81,.90,1.]
 rgb[kind==9]=[.89,.22,.014]
 return np.clip(rgb,0,1)**.48
for row,(slot,pack,caption) in enumerate([(9,'R166PG86','28   PG86'),(10,'R166S34','73   S34')]):
 data=(src/(pack+'.bytes')).read_bytes()
 n,m=struct.unpack_from('<ii',data)
 v=np.frombuffer(data,'<f4',n*7,8).reshape(-1,7)
 f=np.frombuffer(data,'<i4',m,8+n*28).reshape(-1,3)
 for col,d in enumerate([[.72,.29,.84],[1,.072,.05],[-.82,.253,-.87]]):
  eye=np.array(d);eye/=np.linalg.norm(eye)
  u=np.cross(eye,[0,1,0]);u/=np.linalg.norm(u);up=np.cross(eye,u)
  q=(v[:,:3]-[0,.708,0])@np.stack([u,up,eye],1)
  xy=(q[:,:2]*201+[w*.5,h*.538])[f]
  lo=np.maximum(np.floor(xy.min(1)).astype('i4'),0)
  hi=np.minimum(np.ceil(xy.max(1)).astype('i4'),[w-1,h-1])
  span=np.maximum(hi-lo+1,0)
  size=span.prod(1)
  idx=np.repeat(np.arange(len(f)),size)
  t=np.arange(len(idx))-(np.cumsum(size)-size)[idx]
  x=lo[idx,0]+t%span[idx,0];y=lo[idx,1]+t//span[idx,0]
  a,b,c=xy.transpose(1,0,2);b=b-a;c=c-a
  u=x-a[idx,0];v1=y-a[idx,1]
  det=(b[:,0]*c[:,1]-b[:,1]*c[:,0])[idx]+1e-10
  r=(u*c[idx,1]-v1*c[idx,0])/det
  s=(v1*b[idx,0]-u*b[idx,1])/det
  ok=(r>=0)&(s>=0)&(r+s<=1)
  ix=idx[ok];weights=np.stack((1-r[ok]-s[ok],r[ok],s[ok]),1)
  depth=(q[f[ix],2]*weights).sum(1)
  lookup=y[ok]*w+x[ok]
  nearest=np.full(w*h,-1e12)
  np.maximum.at(nearest,lookup,depth)
  take=depth>=nearest[lookup]
  pick=f[ix[take]]
  a=(v[pick]*weights[take,:,None]).sum(1)
  rgb=colour(a[:,:3],a[:,3:6],a[:,6].round().astype(int),eye,slot)
  yy,xx=np.mgrid[:h,:w]
  sky=.9+.24*(yy/h)
  bg=np.array([23,34,49])*sky[:,:,None]
  dim=np.exp(-((xx-w*.5)/(w*.33))**4-((yy-h*.8)/(h*.068))**2)
  bg*=1-.79*dim[:,:,None]
  screen=bg.astype('uint8').reshape(-1,3)
  screen[lookup[take]]=(rgb*255).astype('uint8')
  tile=Image.fromarray(screen.reshape(h,w,3))
  ink=ImageDraw.Draw(tile)
  ink.line([(30,30),(w-30,30)],fill=(81,96,117),width=2)
  ink.text((36,46),caption if not col else ['','SIDE','REAR'][col],font=ImageFont.load_default(size=32),fill=(223,230,238))
  if col==0:ink.rectangle((36,92,174,98),fill='#f1533a' if row==0 else '#aa7bff')
  out.paste(tile,(col*w,row*h))
out.resize((1944,684),Image.Resampling.LANCZOS).save(sys.argv[2],quality=95,subsampling=0)
