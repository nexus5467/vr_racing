"""Windows 离线 HLSL 语法检查。请传入主工程 Assets 路径。只在内存中编译。
使用引擎接口桩和原始车灯函数，不代表团结引擎的真实变体或 XR 验证。"""
import ctypes as c, re, sys
from pathlib import Path
src=Path(sys.argv[1])
dest=Path(__file__).resolve().parent.parent/'Assets'
if not dest.is_dir():dest=src
compiler=c.WinDLL('d3dcompiler_47.dll').D3DCompile
compiler.argtypes=[c.c_char_p,c.c_size_t,c.c_char_p,c.c_void_p,c.c_void_p,c.c_char_p,c.c_char_p,c.c_uint,c.c_uint,c.POINTER(c.c_void_p),c.POINTER(c.c_void_p)]
compiler.restype=c.c_long
def call(blob,n,ty):
    tab=c.cast(blob,c.POINTER(c.POINTER(c.c_void_p))).contents
    return c.WINFUNCTYPE(ty,c.c_void_p)(tab[n])(blob)
disasm=c.WinDLL('d3dcompiler_47.dll').D3DDisassemble
disasm.argtypes=[c.c_void_p,c.c_size_t,c.c_uint,c.c_char_p,c.POINTER(c.c_void_p)]
disasm.restype=c.c_long
def checked(s,entry,profile,title,expected=None):
    code=c.c_void_p()
    messages=c.c_void_p()
    b=s.encode('utf8')
    hr=compiler(b,len(b),None,None,None,entry.encode(),profile.encode(),0,0,c.byref(code),c.byref(messages))
    if messages:
        print(c.string_at(call(messages,3,c.c_void_p)).decode(errors='replace'))
        call(messages,2,c.c_uint)
    if hr!=0:raise ValueError((title,profile,hr))
    listing=c.c_void_p()
    try:
        err=disasm(call(code,3,c.c_void_p),call(code,4,c.c_size_t),0,None,c.byref(listing))
        if err:raise ValueError((title,'disassembly',err))
        asm=c.string_at(call(listing,3,c.c_void_p)).decode(errors='replace')
        taps=len(re.findall(r"^\s*sample(?:_[a-z]+)*[ (]",asm,re.M))
        if expected is not None and taps!=expected:
            raise AssertionError((title,taps,expected))
        print('PASS',title,entry,profile,'sample instructions',taps)
    finally:
        if listing:call(listing,2,c.c_uint)
        call(code,2,c.c_uint)
    if messages:raise ValueError((title,'compiler warnings'))
stubs="""
#define half float
#define half2 float2
#define half3 float3
#define half4 float4
#define CBUFFER_START(n) cbuffer n {
#define CBUFFER_END };
#define TRANSFORM_TEX(uv,n) ((uv)*n##_ST.xy+n##_ST.zw)
#define UNITY_VERTEX_INPUT_INSTANCE_ID
#define UNITY_VERTEX_OUTPUT_STEREO
#define UNITY_SETUP_INSTANCE_ID(i)
#define UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o)
#define UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i)
#define UNITY_BRANCH [branch]
#define TEXTURE2D(s) Texture2D s
#define SAMPLER(s) SamplerState s
#define SAMPLE_TEXTURE2D(t,s,uv) t.Sample(s,uv)
#define SAMPLE_TEXTURE2D_GRAD(t,s,uv,du,dv) t.SampleGrad(s,uv,du,dv)
float4 _Time;
float3 _WorldSpaceCameraPos;
float3 GetCameraPositionWS(){return _WorldSpaceCameraPos;}
float3 SafeNormalize(float3 v){return v*rsqrt(max(dot(v,v),1e-8));}
float3 UnpackNormalScale(float4 val,float scale){return val.xyz*scale;}
float3 TransformObjectToWorld(float3 p){return p;}
float4 TransformWorldToHClip(float3 p){return float4(p,1);}
float3 TransformObjectToWorldNormal(float3 p){return p;}
float3 TransformObjectToWorldDir(float3 p,bool b){return p;}
float GetOddNegativeScale(){return 1;}
struct VertexPositionInputs{float4 positionCS;float3 positionWS;};
VertexPositionInputs GetVertexPositionInputs(float3 p){VertexPositionInputs v;v.positionCS=float4(p,1);v.positionWS=p;return v;}
float ComputeFogFactor(float z){return z;}
float4 TransformWorldToShadowCoord(float3 p){return float4(p,1);}
struct Light{float3 direction;float shadowAttenuation;float3 color;};
Light GetMainLight(float4 s){Light q;q.direction=s.xyz;q.shadowAttenuation=s.w;q.color=1;return q;}
float3 SampleSH(float3 n){return n;}
float3 MixFog(float3 a,float b){return a*b;}
"""
lit="""
struct Varyings{float3 positionWS:TEXCOORD0;float3 normalWS:TEXCOORD1;float2 uv:TEXCOORD2;};
float4 _BaseColor;
float _Smoothness;
TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
void LitPassFragment(Varyings i,out half4 c){c=_BaseColor;}
"""
def parse(file):
    source=file.read_text(encoding='utf8').split('HLSLPROGRAM')[1].split('ENDHLSL')[0]
    vert=re.search(r'#pragma vertex (\w+)',source).group(1)
    frag=re.search(r'#pragma fragment (\w+)',source).group(1)
    source=re.sub(r'^\s*#(?:include|pragma).+$','',source,flags=re.M)
    return vert,frag,source
path=src/'NEW_R10/Shaders'
car=(path/'R159RoadLight.hlsl').read_text(encoding='utf8')+'\n'+(path/'R160Light.hlsl').read_text(encoding='utf8').replace('#include "R159RoadLight.hlsl"','')+'\n'
for name in ['_Game/Environment/OceanTunnel/Shaders/OceanGodRay','NEW_R10/Resources/R145Abyss','_Game/Environment/OceanTunnel/Shaders/OceanTunnelGlass','_Game/Environment/OceanTunnel/Shaders/OceanSeabedCaustics','NEW_R10/Resources/R160Solid']:
    file=dest/(name+'.shader')
    if not file.exists():file=src/(name+'.shader')
    v,f,body=parse(file)
    base=stubs if file.stem=='OceanGodRay' else stubs+car
    if file.stem=='R160Solid':
        checked(base+lit+body,f,'ps_5_0',file.stem+'_base')
        base+=lit+'\n#define _NORMALMAP 1\n#define _SPECULARHIGHLIGHTS_OFF 1\n#define _ENVIRONMENTREFLECTIONS_OFF 1\n'
    else:
        checked(base+body,v,'vs_5_0',file.stem)
    checked(base+body,f,'ps_5_0',file.stem,{'OceanGodRay':0,'R145Abyss':4,'R160Solid':1,'OceanTunnelGlass':0,'OceanSeabedCaustics':8}[file.stem])


    # Specialize material uniforms for the offline tests only. The staging
    # shader stays unchanged. Remove branch hints from constant if-statements.
    # Check that D3D strips the unused samples.
    if file.stem=='R145Abyss':
        for title,lens,eco,taps in [('eyes',1,0,2),('eco',0,1,2),('skin',0,0,4)]:
            a,b=body.split('CBUFFER_END',1)
            b=b.replace('_Lens186',str(float(lens))).replace('_Water145.w',str(float(eco)))
            b=b.replace('_Forward145.w','1.0')
            checked(base+a+'CBUFFER_END'+b.replace('[branch]','').replace('UNITY_BRANCH',''),f,'ps_5_0','abyss_'+title,taps)
    if file.stem=='OceanSeabedCaustics':
        for title,frame,eco,taps in [('frame',1,0,0),('sand_eco',0,1,4),('sand',0,0,8)]:
            a,b=body.split('CBUFFER_END',1)
            b=b.replace('_R186Frame',str(float(frame))).replace('_R160Quality',str(float(1-eco)))
            checked(base+a+'CBUFFER_END'+b.replace('[branch]','').replace('UNITY_BRANCH',''),f,'ps_5_0',title,taps)
