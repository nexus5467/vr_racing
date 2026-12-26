"""Windows-only Direct3D shader stage checks against installed project packages."""
import ctypes as c,pathlib as pl,re,sys,os
os.chdir(pl.Path(sys.argv[1])/'NEW_R10')
assert sys.argv[2] in ('Facade','Street')
facade=sys.argv[2]=='Facade'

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
shader=pl.Path('Resources/R146Facade.shader' if facade else 'Resources/R10Street.shader')
@fun(i,ptr,i,s,ptr,P(ptr),P(u))
def inc(this,typ,name,parent,out,size):
 name=name.decode()
 if name.startswith("Packages/"):
  _,k,rest=name.split('/',2);p=pkgs[k]/rest
 elif parent in buffers:p=buffers[parent][0].parent/name
 else:p=shader.parent/name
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
for st in [0,1]:
 for normal in ([0,1] if facade else [0]):
  for entry,profile in [(b'LitPassVertex' if facade else b'StreetVertex',b'vs_5_0'),(b'Facade' if facade else b'frag',b'ps_5_0')]:
   src='#define SHADER_API_D3D11 1\n#define SHADER_TARGET 50\n#define UNITY_VERSION 2022362\n#define UNITY_COMPILER_HLSL 1\n'
   src+='#define SHADER_STAGE_'+('VERTEX' if profile==b'vs_5_0' else 'FRAGMENT')+' 1\n'
   if st:src+='#define STEREO_INSTANCING_ON 1\n'
   if normal:src+='#define _NORMALMAP 1\n'
   src+=shader.read_text('utf-8-sig').split('HLSLPROGRAM')[1].split('ENDHLSL')[0]
   src=re.sub(r'#pragma .*','',src).encode()
   obj=P(Blob)();err=P(Blob)()
   r=d(src,len(src),shader.name.encode(),None,c.byref(includes),entry,profile,4096,0,c.byref(obj),c.byref(err))
   print(st,normal,entry,len(bytesOf(obj)),bytesOf(err).decode(errors='replace')[:1200])
   if r:sys.exit(1)
