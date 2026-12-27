"""Windows-only Direct3D shader stage checks against installed project packages."""
import ctypes as c,pathlib as pl,re,sys,os

art=pl.Path(sys.argv[3]).resolve() if len(sys.argv)>3 else None
os.chdir(pl.Path(sys.argv[1])/'NEW_R10')


ptr=c.c_void_p
i=c.c_int32
u=c.c_uint32
z=c.c_size_t
s=c.c_char_p
fun=c.WINFUNCTYPE
P=c.POINTER
class Blob(c.Structure): _fields_=[("v",P(ptr))]
def bytesOf(blob):
 if not blob:return b""
 v=blob.contents.v
 return c.string_at(fun(ptr,ptr)(v[3])(blob),fun(z,ptr)(v[4])(blob))
d=c.windll.d3dcompiler_47.D3DCompile
d.argtypes=[s,z,s,ptr,ptr,s,s,u,u,P(P(Blob)),P(P(Blob))]
d.restype=i
class Inc(c.Structure): _fields_=[("table",P(ptr))]
pkgs={p.name.split('@')[0]:p for p in pl.Path("../../Library/PackageCache").iterdir()}
buffers={}
shader=pl.Path('Resources')/sys.argv[2]
@fun(i,ptr,i,s,ptr,P(ptr),P(u))
def inc(this,typ,name,parent,out,size):
 name=name.decode()
 if name.startswith("Packages/"):
  _,k,rest=name.split('/',2);p=pkgs[k]/rest
 elif parent in buffers:p=buffers[parent][0].parent/name
 else:p=shader.parent/name
 if art and (art/"Resources"/p.name).is_file():p=art/"Resources"/p.name
 if art and (art/"Shaders"/p.name).is_file():p=art/"Shaders"/p.name
 if not p.exists(): print("missing",p);return -1
 raw=p.read_bytes()
 b=c.create_string_buffer(raw)
 loc=c.addressof(b)
 buffers[loc]=(p,b)
 out[0]=loc;size[0]=len(raw)
 return 0
@fun(i,ptr,ptr)
def close(this,b):return 0
table=(ptr*2)(c.cast(inc,ptr),c.cast(close,ptr))
includes=Inc(table)
source=(art.parent.parent/"Source/R147Finish.candidate.txt" if art and shader.name=="R147Finish.shader" else art/shader if art else shader)
passes=source.read_text("utf-8-sig").split("HLSLPROGRAM")[1:]
assert passes
for ps in passes:
 vert=re.search(r'#pragma vertex (\w+)',ps).group(1).encode()
 frag=re.search(r'#pragma fragment (\w+)',ps).group(1).encode()
 for st in [0,1]:
  for normal in ([0,1,2] if vert==b'vert' and shader.name=='R147Finish.shader' else [0]):
   for entry,profile in [(vert,b'vs_5_0'),(frag,b'ps_5_0')]:
    src='#define SHADER_API_D3D11 1\n#define SHADER_TARGET 50\n#define UNITY_VERSION 2022362\n#define UNITY_COMPILER_HLSL 1\n'
    src+='#define SHADER_STAGE_'+('VERTEX' if profile==b'vs_5_0' else 'FRAGMENT')+' 1\n'
    if st:src+='#define STEREO_INSTANCING_ON 1\n'
    if normal==1:src+='#define _R147_NORMAL_MAP 1\n'
    if normal==2:src+='#define _R154_LIVERY 1\n'
    src+=ps.split('ENDHLSL')[0]
    src=re.sub(r'#pragma .*','',src).encode()
    obj=P(Blob)();err=P(Blob)()
    r=d(src,len(src),shader.name.encode(),None,c.byref(includes),entry,profile,4096,0,c.byref(obj),c.byref(err))
    print(st,normal,entry,len(bytesOf(obj)),bytesOf(err).decode(errors='replace')[:1200])
    if r:sys.exit(1)
