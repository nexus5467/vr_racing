"""Validate the HLSL bodies in memory with D3DCompiler 47, then exercise
their CPU equations. This does not import a Unity project or render frames."""
from ctypes import (POINTER, WINFUNCTYPE, WinDLL, byref, c_uint, c_void_p,
                    c_char_p, c_int32, c_size_t, cast, string_at)
from pathlib import Path
import math, json, sys
a = Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).parent / 'Assets'
def read(name): return (a / name).read_text('utf-8-sig')
def between(src, lo, hi): return src[src.index(lo):src.index(hi, src.index(lo))]
result = {}
compile_d3d = WinDLL('d3dcompiler_47.dll').D3DCompile
compile_d3d.argtypes = [c_char_p,c_size_t,c_char_p,c_void_p,c_void_p,c_char_p,
                        c_char_p,c_uint,c_uint,POINTER(c_void_p),POINTER(c_void_p)]
compile_d3d.restype = c_int32
def blob(p,idx,ret):
    fn = cast(p,POINTER(POINTER(c_void_p)))[0][idx]
    return WINFUNCTYPE(ret,c_void_p)(fn)(p)
def check(name, src, entry, kind):
    raw = src.encode()
    code,error = c_void_p(), c_void_p()
    hr = compile_d3d(raw,len(raw),b'R173',None,None,entry.encode(),kind.encode(),0,0,byref(code),byref(error))
    try:
        if hr<0 or error:
            msg = string_at(blob(error,3,c_void_p)).decode('utf8','replace') if error else str(hr)
            if hr<0: raise RuntimeError(msg)
            result[name+' warnings']=msg
        result[name+' bytes'] = blob(code,4,c_size_t)
    finally:
        for b in (code,error):
            if b: blob(b,2,c_uint)
wet = read('_Game/Environment/NewTrack/Shaders/TrackSurface.shader')
wake = read('NEW_R10/Resources/R173Wake.shader')
rival = read('NEW_R10/Resources/R162Rival.shader')
common = """
#define UNITY_UV_STARTS_AT_TOP 1
#define UNITY_BRANCH [branch]
#define TEXTURE2D(n) Texture2D n
#define SAMPLER(n) SamplerState n
#define SAMPLE_TEXTURE2D_LOD(n,s,p,l) n.SampleLevel(s,p,l)
#define SafeNormalize normalize
#define CBUFFER_START(n) cbuffer n{
#define CBUFFER_END };
float4x4 UNITY_MATRIX_V, obj;
float4 _Time,_R171Night,_R146Journey,_R159Frame[4];
float _CurbWidth,_Markings;
float3 camera;
float3 TransformObjectToWorld(float3 p){return mul(obj,float4(p,1)).xyz;}
float3 TransformObjectToWorldNormal(float3 p){return mul(obj,float4(p,0)).xyz;}
float3 GetCameraPositionWS(){return camera;}
float3 R10Env(float3 p,float level){return p*level;}
float R146Hash(float2 p){return frac(dot(p,float2(.123,.432)));}
float R146Noise(float2 p){return R146Hash(p);}
"""
for n,shader,mark,vs,ps in [('wake',wake,'float4 _R173Wake;','vert','frag'),('rivals',rival[rival.index('Name "R172Road"'):],'CBUFFER_START','roadVert','roadFrag')]:
    src = common+between(shader,mark,'ENDHLSL')
    check(n+'-vs',src,vs,'vs_5_0')
    check(n+'-ps',src,ps,'ps_5_0')
src=common+between(wet,'float4 _R11Wet','struct Attributes')+"""
struct Pose{float3 positionWS:TEXCOORD0; float3 normalWS:TEXCOORD1;float2 uv1:TEXCOORD2;};
struct Eye{float3 viewDirectionWS;};
half4 frag(Pose i):SV_Target{
float3 normalWS=i.normalWS;
float facingUp=normalWS.y;
half4 albedo=float4(.1,.1,.1,1);
half4 color=albedo;
Eye inputData;inputData.viewDirectionWS=normalize(camera-i.positionWS);
"""+between(wet,'float3 glow171=0;','float rangeWS=distance')+"""
return half4(color.rgb*(1-body172.a)+body172.rgb+glow171,1);
}"""
check('track-wet-ps',src,'frag','ps_5_0')
def sat(x): return min(1,max(0,x))
def ss(a,b,x):
    t=sat((x-a)/(b-a))
    return t*t*(3-2*t)
def wake_at(x,age,w):
    half=min(.158,max(.095,w*.52))
    fade=1-ss(.035,.72,age)
    drain=1-ss(max(.01,half-.058),half+.061,x)
    centre=half+.029+.416*age
    crest=1-ss(.004,.083+age*.056,abs(x-centre))
    rebound=.37*(1-ss(.012,.089,abs(x-centre+.136)))*ss(.09,.33,age)
    rise=fade*(crest+rebound)*(1-ss(.47,.55,x))
    disp=drain*fade*.78
    return 1-.52*disp,sat(1-.84*disp+.22*rise),rise
for width in (.194,.229,.239,.266):
    samples=[]
    for k in range(73):
        age=k/100
        values=[wake_at(j/1000,age,width) for j in range(561)]
        assert min(map(min,values))>=0 and max(map(max,values))<=1+1e-8
        assert values[-1]==(1,1,0)
        if k==72: assert all(v==(1,1,0) for v in values)
        if k in (0,10,25,45,60):
            samples.append(max(range(561),key=lambda i: values[i][2]))
    assert samples==sorted(samples)
    result[f'{round(width*1000)}mm crest at 0,100,250,450,600ms [mm]']=samples
# A 192/384/512 square must stay aligned in world space across snapped tiles.
for res,size in [(192,20),(384,32),(512,32)]:
    scale=res/size
    origin=lambda v:round(v*scale)/scale
    for j in range(2000):
        x=-4550+j*3.68
        p=x+2.604
        u0=(p-origin(x))*scale
        u1=(p-origin(x+.388))*scale
        assert abs((u1-u0)-round(u1-u0))<1e-7
result['tiling continuity samples']=6000
result['wake samples']=73*561*4
result['full puddle remaining at t0 / t360 / t720']=[round(wake_at(0,age,.266)[1],4) for age in (0,.36,.72)]
print(json.dumps(result,indent=2))
