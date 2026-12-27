"""Windows, D3D11 WARP. Compile the game's panel functions unchanged.
Test the lens with a fixed synthetic probe and controlled telemetry.
Usage: python -B inspect_faces.py path/to/Assets/NEW_R10
"""
from pathlib import Path
import sys, ctypes as c, struct, math
from PIL import Image,ImageDraw,ImageFont
here=Path(__file__).resolve().parent
source=Path(sys.argv[1])/'Resources'
lens=(source/'R178Cabin.cginc').read_text('utf8').split('#ifdef VRR_R10_LIGHT')[1].rsplit('#endif',2)[0]
ptr=c.c_void_p
u=c.c_uint32
i=c.c_int32
z=c.c_size_t
s=c.c_char_p
ref=c.byref
def call(obj,idx,ret,*args):
    table=c.cast(obj,c.POINTER(c.POINTER(ptr))).contents
    ts=[ptr] + [t for t,v in args]
    return c.WINFUNCTYPE(ret,*ts)(table[idx])(obj,*[v for t,v in args])
def release(obj):
    call(obj,2,u)
def ensure(hr):
    if hr<0:raise ValueError(hex(hr & 0xffffffff))
dev=ptr();ctx=ptr()
ensure(c.windll.d3d11.D3D11CreateDevice(None,5,None,0,None,0,7,ref(dev),None,ref(ctx)))
d=c.windll.d3dcompiler_47.D3DCompile
d.argtypes=[s,z,s,ptr,ptr,s,s,u,u,ptr,ptr]
d.restype=i
def program(src,pixel=True):
    raw=src.encode('utf8')
    blob=ptr();msg=ptr()
    r=d(raw,len(raw),b'Mask',None,None,b'main',b'ps_5_0' if pixel else b'vs_5_0',0,0,ref(blob),ref(msg))
    if msg:
        if r<0:print(c.string_at(call(msg,3,ptr),call(msg,4,z)))
        release(msg)
    ensure(r)
    sh=ptr()
    ensure(call(dev,15 if pixel else 12,i,(ptr,call(blob,3,ptr)),(z,call(blob,4,z)),(ptr,None),(ptr,ref(sh))))
    release(blob)
    return sh
def create(idx,desc):
    r=ptr()
    ensure(call(dev,idx,i,(ptr,(u*len(desc))(*desc)),(ptr,None),(ptr,ref(r))))
    return r
vs=program('''float4 main(uint k:SV_VertexID):SV_Position{
return float4(k==1?3:-1,k==2?-3:1,0,1);}''',False)
call(ctx,11,None,(ptr,vs),(ptr,None),(u,0))
call(ctx,24,None,(u,4))
cb=create(3,[112,0,4,0,0,0])
call(ctx,16,None,(u,0),(u,1),(ptr,ref(cb)))
shared='''
cbuffer Input : register(b0){
float4 _Telemetry, _InputData, _R179Signals, _R179Mechanical;
float4 layoutId, shade, size;
};
#define _CabinStyle layoutId.x
#define _R148Testing layoutId.z
#define _Data _Telemetry
#define _Motion _InputData
struct CabinData{float4 face;float2 uv;};
'''
shared+='''
float3 GetWorldSpaceNormalizeViewDir(float3 p) { return normalize(-p); }
float3 SafeNormalize(float3 n){ return normalize(n); }
float Pow4(float x){ return x*x*x*x; }
float3 R10Night(){ return lerp(1.0.xxx,float3(.21,.25,.36),size.w); }
float3 R10Env(float3 ray,float lod){return float3(.6,.71,.8)*(.65+.32*ray.y)*R10Night();}
'''+lens
start='''
float4 main(float4 pos:SV_Position):SV_Target{
 float2 uv=pos.xy*size.xy;
 uv.y=1-uv.y;
 if(size.z>.5){uv=.5+(uv-.5)*.94;if(length(uv-.5)>.47)discard;}
 float3 tint=shade.rgb;
 int face=(int)layoutId.y;
 int model=(int)_CabinStyle;
 CabinData i;i.face=float4(face,layoutId.w,0,0);i.uv=uv;
 float3 lit;
'''
end='''
 float3 ws=float3(.2*(uv.x-.5),.19*(uv.y-.5),1);
 lit=R178Lens(lit,uv,ws,float3(.03,.05,-1),size.z>.5,size.w,1);
 return float4(pow(saturate(lit),1/2.2),1);
}
'''
def take(file,lo,hi):
    s=(source/(file+'.shader')).read_text('utf8')
    return s[s.index(lo):s.index(hi,s.index(lo))]
cab=take('R11Cabins','float segment','float3 upholstery')
cab+='''half4 PanelOnly(CabinData i,int face,int model,float2 uv,float3 tint){
'''+take('R11Cabins','float3 panel=float3','half4 Frag(CabinData')
cabin=program(shared+cab+start+'lit=PanelOnly(i,face,model,uv,tint).rgb;'+end)
gauge=program(shared+take('R10Dial','float lineSeg','half4 frag(')+start+'lit=speedFace(uv).rgb;'+end)
heritage=program(shared+take('R11Heritage','float Segment','float Hash')+start+'''
 if(face==14)lit=Grade(uv,tint);
 else if(face==10)lit=Dial(uv,tint,face);
 else lit=Panel(uv,tint,face);'''+end)
class Mapped(c.Structure):
    _fields_=[("address",ptr),("pitch",u),("depth",u)]
def panel(k,face,w,h,colour,telemetry,inputs,signals,mech,roundFace=False,dark=0):
    sh=gauge if k==-1 else heritage if k>=12 else cabin
    call(ctx,9,None,(ptr,sh),(ptr,None),(u,0))
    desc=[w,h,1,1,28,1,0]
    gpu=create(5,desc+[0,32,0,0])
    cpu=create(5,desc+[3,0,0x20000,0])
    view=ptr()
    ensure(call(dev,9,i,(ptr,gpu),(ptr,None),(ptr,ref(view))))
    call(ctx,33,None,(u,1),(ptr,ref(view)),(ptr,None))
    call(ctx,50,None,(ptr,view),(ptr,(c.c_float*4)(0,0,0,0)))
    call(ctx,44,None,(u,1),(ptr,(c.c_float*6)(0,0,w,h,0,1)))
    rgb=[a/255 for a in colour]
    if k>=12:rgb=[v**2.2 for v in rgb]
    data=struct.pack('28f',*telemetry,*inputs,*signals,*mech,k,face,0,w/h,*rgb,1,1/w,1/h,int(roundFace),dark)
    call(ctx,48,None,(ptr,cb),(u,0),(ptr,None),(s,data),(u,0),(u,0))
    call(ctx,13,None,(u,3),(u,0))
    call(ctx,47,None,(ptr,cpu),(ptr,gpu))
    m=Mapped()
    ensure(call(ctx,14,i,(ptr,cpu),(u,0),(u,1),(u,0),(ptr,ref(m))))
    img=Image.frombytes('RGBA',(w,h),c.string_at(m.address,m.pitch*h),'raw','RGBA',m.pitch,1)
    call(ctx,15,None,(ptr,cpu),(u,0))
    for obj in (view,gpu,cpu):release(obj)
    assert img.getbbox() and img.getextrema()[0][1]>55, (k,face,img.getextrema())
    return img
cases=[
 ('812 GTS','五灯换挡提示 · 双踏板',-1,'ffffff',[(0,386,168)]),
 ('V8 FASTBACK','双表 · 黄铜分度',0,'ffcf8c',[(1,183,183,1),(2,183,183,1)]),
 ('ELECTRIC GT','挡位 · 加速与制动',2,'72def2',[(3,237,153),(9,229,157)]),
 ('HYPERCAR','两端向中央汇聚',3,'d1a5f5',[(5,478,60),(3,251,109),(4,169,109)]),
 ('POCKET ROCKET','时速表内圈转速灯',5,'e5ce6f',[(1,183,183,1),(4,167,119)]),
 ('RALLY HATCH','里程 · 手刹提示',6,'ace796',[(7,373,118),(4,141,127)]),
 ('TARGA','三表 · 独立挡位窗',8,'a0ded0',[(1,140,140,1),(2,181,181,1),(4,131,131,1)]),
 ('TRACK DAY','前后制动盘温度 · 踏板',9,'bee8fa',[(5,481,50),(6,468,126)]),
 ('WIDEBODY','侧滑刻度 · 手刹',11,'dd91f9',[(2,155,155,1),(8,356,156)]),
 ('PG86','滑移方向 · 角度',13,'ffb780',[(10,183,183,1),(15,155,144)]),
 ('S34','踏板 · 车速 · 挡位',15,'9bdced',[(11,421,176)]),
 ('GMS 4×4','坡度 · 侧倾',17,'d9e09d',[(14,183,183,1),(15,136,145)]),
]
def font(size,bold=False):
    return ImageFont.truetype('C:/Windows/Fonts/msyh'+('bd' if bold else '')+'.ttc',size)
canvas=Image.new('RGB',(1848,1250),'#10131a')
night='--night' in sys.argv
draw=ImageDraw.Draw(canvas)
draw.text((40,22),'R14.40    /    驾驶位仪表光学检查    ·    '+('夜间' if night else '日间'),font=font(31,True),fill='#edeff6')
draw.text((40,73),'D3D11 WARP    ·    合成遥测与固定光源    ·    日间和夜间各 24 个表面    ·    不包含车内实景及遮挡',font=font(20),fill='#a6b3c8')
output=[]
for idx,(title,description,k,col,faces) in enumerate(cases):
    x=36+598*(idx%3);y=130+276*(idx//3)
    draw.rounded_rectangle((x,y,x+580,y+258),radius=12,fill='#070b10')
    draw.text((x+18,y+13),title,font=font(21,True),fill='#'+col)
    draw.text((x+560,y+30),description,font=font(17),fill='#c1cad7',anchor='rm')
    rgb=bytes.fromhex(col)
    rows=[faces] if k not in (3,9) else [[faces[0]],faces[1:]]
    py=y+151-(sum(max(f[2] for f in row) for row in rows)+9*(len(rows)-1))//2
    for row in rows:
        rowH=max(f[2] for f in row)
        px=x+290-(sum(f[1] for f in row)+16*(len(row)-1))//2
        for f in row:
            face,w,h=f[:3]
            ink=bytes.fromhex('eba96c') if k==17 and face==15 else bytes.fromhex('ffa475') if k==13 and face==15 else rgb
            gas,brake,hand,shift=.72,.24,.92 if k in (6,11,13) else 0,.75
            local=(gas,brake,-27,5830) if k<12 else (-18,-8,27,gas)
            values=[(128,.76,3,16430),local,(shift,gas,brake,hand),(121,515,348,.12)]
            r=len(f)>3
            day=panel(k,face,w,h,ink,*values,r)
            img=panel(k,face,w,h,ink,*values,r,.88)
            bright=sum(max(c[:3]) for c in day.get_flattened_data() if max(c[:3])>=155)
            dusk=sum(max(c[:3]) for c in img.get_flattened_data() if max(c[:3])>=155)
            assert bright>dusk,(title,face,bright,dusk)
            before=panel(k,face,w,h,ink,(0,0,0,0),(0,0,0,0),(0,0,0,0),(0,32,32,0),r,.88)
            changed=sum(p!=q for p,q in zip(before.tobytes(),img.tobytes()))
            assert changed>80,(title,face,changed)
            canvas.paste(img if night else day,(px,py+(rowH-h)//2),img)
            px+=w+16
            output.append((title,face,changed,bright,dusk))
        py+=rowH+9
canvas.save(here/('Backlight.png' if night else 'Daylight.png'))
print(*output,sep='\n')
print('PASS',len(output),'surface patterns across',len(cases),'vehicle layouts, HLSL WARP day/night and stationary/active checks')
