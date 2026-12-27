"""Compile the test shader with the installed DXC (Windows, x64)."""
import ctypes as c, sys, uuid
from pathlib import Path
ptr=c.c_void_p; u=c.c_uint; hr=c.c_long
class Buffer(c.Structure):
    _fields_=[("ptr",ptr),("size",c.c_size_t),("encoding",u)]
def checked(r):
    if r<0: raise RuntimeError(hex(r & 0xffffffff))
def guid(s):return c.create_string_buffer(uuid.UUID(s).bytes_le)
def call(obj,i,ret,args,*values):
    fn=c.cast(obj,c.POINTER(c.POINTER(ptr)))[0][i]
    return c.WINFUNCTYPE(ret,ptr,*args)(fn)(obj,*values)
def blob(obj):
    if not obj:return b''
    size=call(obj,4,c.c_size_t,[])
    data=call(obj,3,ptr,[])
    return c.string_at(data,size)
def compile_shader(dxc):
    compiler=c.WinDLL(str(dxc))
    cls=guid("73e22d93-e6ce-47f3-b5bf-f0664f39c1b0")
    intf=guid("228b4687-5a6a-4730-900c-9702b2203f54")
    comp=ptr();checked(compiler.DxcCreateInstance(cls,intf,c.byref(comp)))
    src=Path(__file__).with_name("Stone173.hlsl").read_bytes()
    mem=c.create_string_buffer(src)
    b=Buffer(c.cast(mem,ptr),len(src),65001)
    args=["-E","main","-T","cs_6_5","-O3","-spirv","-fspv-target-env=vulkan1.2"]
    a=(c.c_wchar_p*len(args))(*args)
    iid=guid("58346cda-dde7-4497-9461-6f87af5e0659")
    result=ptr()
    checked(call(comp,3,hr,[ptr,ptr,u,ptr,ptr,ptr],c.byref(b),a,len(args),None,iid,c.byref(result)))
    status=hr(); checked(call(result,3,hr,[ptr],c.byref(status)))
    err=ptr()
    checked(call(result,5,hr,[ptr],c.byref(err)))
    message=blob(err).decode('utf8',errors='replace')
    if message: print(message)
    checked(status.value)
    code=ptr();checked(call(result,4,hr,[ptr],c.byref(code)))
    data=blob(code)
    for obj in [code,err,result,comp]:
        if obj:call(obj,2,u,[])
    assert data[:4]==bytes.fromhex('03022307')
    return data
if __name__=='__main__':
    import struct
    data=compile_shader(sys.argv[1])
    Path('shader173.h').write_text('static const unsigned shaderCode[]={'+','.join(hex(v[0]) for v in struct.iter_unpack('<I',data))+'};\n')
    print('SPIR-V',len(data))
