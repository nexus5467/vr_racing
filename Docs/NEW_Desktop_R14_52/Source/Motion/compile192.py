"""In-memory D3DCompile fragment checks using the R14.51 QA compiler helper.
Run python -B checkCoat191.py <new Resources>. Includes minimal engine interface stubs."""
import ctypes as c, re, sys
from pathlib import Path
assets=Path(sys.argv[1]);src=assets/'NEW_R10/Resources'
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

s=(src/'R10Trim.shader').read_text('utf8')
assert 'R14.52' in s and 'UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX' in s
start="""
#define half4 float4
#define UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input)
#define SAMPLE_TEXTURE2D(x,y,z) x.Sample(y,z)
struct R10Data {float4 pos:SV_Position; float3 n:TEXCOORD0;float3 ws:TEXCOORD1;float3 local:TEXCOORD2;float2 uv:TEXCOORD3;};
float4 _R13Glow,_R144Sky;float4x4 _BodyLocal;float _MaterialKind,_R148Unlit;
Texture2D _R12Grain;SamplerState sampler_R12Grain;
float3 GetCameraPositionWS(){return _R13Glow.xyz;}
float3 R10Night(){return _R13Glow.zyx;}
float3 R144Trim(){return _R13Glow.xyz;}
struct R14Detail {float3 normal;float grain;float rough;};
R14Detail R14Read(float3 p,float3 n,float t,float b){R14Detail d;d.normal=n;d.grain=p.z;d.rough=p.x;return d;}
struct L{float3 direction;};
L GetMainLight(){L d;d.direction=_R13Glow.zxy;return d;}
float3 R10Env(float3 v,float w){return v*w;}
float R14Weave(float2 p){return p.y;}
float3 R14Soft(float3 c,float3 n,float3 v,float t,float3 b){return c;}
float3 R13Cabin(float3 p,float3 n,float3 v,float a){return n;}
"""
frag=s[s.index("half4 frag"):s.index("ENDHLSL")]
checked(start+frag,"frag","ps_5_0","trim all paths")
for k in (0,1,2,3,4,5,6):
 checked(start+frag.replace("_MaterialKind",str(k)+".0"),"frag","ps_5_0","trim "+str(k),int(k!=2))


def program(path,fixture,expected):
 st=(assets/path).read_text('utf8')
 assert 'R14.52' in st and 'UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX' in st
 checked("""
#define half4 float4
#define UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input)
#define UNITY_VERTEX_OUTPUT_STEREO
#define UNITY_VERTEX_INPUT_INSTANCE_ID
#define UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(input)
#define UNITY_SETUP_INSTANCE_ID(input)
float3 TransformObjectToWorldDir(float3 d){return d;}
float3 TransformObjectToWorldNormal(float3 d){return d;}
float3 TransformWorldToObject(float3 d){return d;}
float4 TransformObjectToHClip(float3 d){return float4(d,1);}
float4 TransformWorldToHClip(float3 d){return float4(d,1);}
float3 TransformObjectToWorld(float3 d){return d;}
float3 GetCameraPositionWS(){return float3(0,0,0);}
"""+fixture+st[st.index('   struct '):st.index('ENDHLSL')],"frag","ps_5_0",path,expected)
program('NEW_R08_Race/Materials/R08Windscreen.shader',"""
float4 _R144Sky,_R144Bounce,_R170Wipe,_R170Film,_R10Capture;
float _Clarity,_Glare;
float Pow4(float x){return x*x*x*x;}
TextureCube Probe;SamplerState sampler_Probe;
float3 R10Env(float3 r,float mip){return Probe.SampleLevel(sampler_Probe,r,mip).rgb;}
void R170Sweep(float2 p,float reach,float span,float rest,float gauge,float2 dir,
 inout float water,inout float blade,inout float glint,inout float residue){water+=gauge;}
void R170WetPane(float2 p,bool side,float water,float blade,float glint,
 float3 light,float3 env,bool economy,float residue,float2 pixel,float3 eyeWS,inout float3 rgb,inout float alpha){rgb+=light*water;}
""",1)
program('NEW_R10/Resources/R175Crystal.shader',"""
float4 _R148Bays[12];
float _R176GlassCopy;
float3 SafeNormalize(float3 n){return normalize(n);}
float R176Weight(float2 p){return saturate(p.x);}
TextureCube Probe;SamplerState sampler_Probe;
float3 R176Room(float3 p,float3 r,float f){return Probe.SampleLevel(sampler_Probe,r,f).rgb;}
float2 GetNormalizedScreenSpaceUV(float4 pos){return pos.xy;}
float4 ComputeScreenPos(float4 clip){return clip;}
Texture2D Opaque;SamplerState sampler_Opaque;
float3 SampleSceneColor(float2 p){return Opaque.SampleLevel(sampler_Opaque,p,0).rgb;}
""",2)
