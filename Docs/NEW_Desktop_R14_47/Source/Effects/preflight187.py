"""D3D11 syntax / resource preflight. Use a Windows process and the project's resolved URP headers.
Usage: python preflight187.py path/to/project/Assets [path/to/overlay/Assets]
Not an engine build, shader cache measurement, headset or timing test.
"""
from pathlib import Path
import ctypes as C,re,sys
assets=Path(sys.argv[1]).resolve()
overlay=Path(sys.argv[2]).resolve() if len(sys.argv)>2 else assets
packages={d.name.split('@')[0]:d for d in (assets.parent/'Library'/'PackageCache').iterdir() if d.is_dir()}
pc,ui=C.c_void_p,C.c_uint
cb=C.WINFUNCTYPE
outp=C.POINTER(pc)
opent=cb(C.c_long,pc,ui,C.c_char_p,pc,outp,C.POINTER(ui))
closet=cb(C.c_long,pc,pc)
class VTable(C.Structure):
    _fields_=[('Open',opent),('Close',closet)]
link={}
def load(f):
    source=overlay/f.relative_to(assets) if f.is_relative_to(assets) else f
    if not source.exists():source=f
    s=source.read_text(encoding='utf-8-sig')
    return s.replace('#include_with_pragmas','#include').encode('utf8')
@opent
def opener(this,kind,name,parent,dst,size):
    try:
        n=name.decode()
        if n.startswith('Packages/'):
            _,pkg,rel=n.split('/',2)
            f=packages[pkg]/rel
        else:
            ref=link[parent][0] if parent in link else primary
            f=(ref.parent/n).resolve()
        b=load(f)
        buf=C.create_string_buffer(b); addr=C.addressof(buf)
        dst[0]=addr;size[0]=len(b)
        link[addr]=(f,buf)
        return 0
    except Exception as e:
        print('inc',e)
        return -1
@closet
def closer(this,data):
    link.pop(data,None)
    return 0
vt=VTable(opener,closer)
inc=C.pointer(C.pointer(vt))
dll=C.WinDLL('d3dcompiler_47.dll')
d3d=dll.D3DCompile
d3d.argtypes=[C.c_char_p,C.c_size_t,C.c_char_p,pc,pc,C.c_char_p,C.c_char_p,ui,ui,outp,outp]
d3d.restype=C.c_long
def method(obj,idx,ty):
    tab=C.cast(obj,C.POINTER(C.POINTER(pc))).contents
    return cb(ty,pc)(tab[idx])(obj)
def contents(blob):
    return C.string_at(method(blob,3,pc),method(blob,4,C.c_size_t))
def free(blob):
    if blob:method(blob,2,ui)
def compile(src,entry,stage,defs):
    prefix='#define SHADER_API_D3D11 1\n#define UNITY_COMPILER_HLSL 1\n#define SHADER_TARGET 35\n#define UNITY_VERSION 2022362\n#define SHADER_STAGE_'+stage.upper()+' 1\n'
    for k in defs:prefix+='#define '+k+' 1\n'
    if primary.name=='Shader_Rock.shader':prefix=prefix.replace('SHADER_TARGET 35','SHADER_TARGET 45')
    p=(prefix+src).encode()
    code,err=pc(),pc()
    profile=b'ps_5_0' if stage=='fragment' else b'vs_5_0'
    status=d3d(p,len(p),primary.name.encode(),None,inc,entry.encode(),profile,4096,0,C.byref(code),C.byref(err))
    try:
        msg=contents(err).decode('utf8','replace') if err else ''
        if status:
            print('ERROR',primary.name,entry,defs,msg[:1200])
            return False
        else:
            print('OK',primary.name,entry,','.join(defs) or 'base','bytes',method(code,4,C.c_size_t),'warnings',msg.count('warning '))
            if 'verbose' in sys.argv and msg:print(msg[:1800])
            return True
    finally:
        free(code);free(err)
names=['NEW_R10/Resources/R145Abyss','_Game/Environment/OceanTunnel/Shaders/OceanTunnelGlass','_Game/Environment/OceanTunnel/Shaders/OceanSeabedCaustics','Davis3D/OceanEnvironmentPack/Shaders/Shader_Rock']
failed=0
for key in names:
    primary=assets/(key+'.shader')
    src=load(primary).decode('utf8').split('HLSLPROGRAM')[1].split('ENDHLSL')[0]
    if key.endswith('Shader_Rock'):
        src=load(primary).decode('utf8').split('HLSLINCLUDE')[1].split('ENDHLSL')[0]+src
    variants=[[]]
    stages=re.findall(r'#pragma (fragment|vertex)\s+(\w+)',src)
    src=re.sub(r'#pragma .*','',src)
    for stereo in ([],['STEREO_INSTANCING_ON']):
        for variant in variants:
            for stage,entry in stages:
                if not compile(src,entry,stage,stereo+variant):
                    failed+=1
                    if 'first' in sys.argv:sys.exit(1)
sys.exit(failed!=0)
