"""Compare the original model and R14.50. No Unity access, writes or external packages."""
import hashlib, struct, sys, zlib, math
from pathlib import Path
assert __debug__
def digest(b):
    return hashlib.sha256(b).hexdigest()
def inspect(p):
    b = Path(p).read_bytes()
    assert b.startswith(b'Kaydara FBX Binary') and b[23:27] == struct.pack('<I', 7400)
    assert len(b) % 16 == 0
    assert b[-144:-136] == struct.pack('<II', 0,7400)
    blocks = []
    edits = {}
    def walk(pos,end,stack):
        count = 0
        while pos < end:
            finish,n,size,chars=struct.unpack_from('<IIIB',b,pos)
            if not finish:
                assert b[pos:pos+13] == bytes(13)
                blocks.append((stack,'end'))
                return pos + 13
            name=b[pos+13:pos+13+chars].decode()
            pos+=13+chars
            key=stack+'/'+str(count)+'/'+name
            body=b[pos:pos+size]
            assert pos + size <= finish <= end
            editable=('/Geometry/' in key and name in ('Vertices','Normals'))
            if editable:
                assert n==1 and body.startswith(b'd')
                nv,compression,length = struct.unpack_from('<III',body,1)
                assert length==len(body)-13 and nv%3==0
                buf=zlib.decompress(body[13:]) if compression else body[13:]
                assert len(buf)==nv*8
                array=list(struct.iter_unpack('<ddd',buf))
                assert all(math.isfinite(v) for r in array for v in r)
                edits[key]=array
                blocks.append((key,n,nv))
            else:
                blocks.append((key,n,digest(body)))
            pos+=size
            if pos<finish:assert walk(pos,finish,key)==finish
            pos=finish
            count+=1
        return pos
    stop=walk(27,len(b),'')
    blocks.append((b[stop:stop+16],b[-144:]))
    assert not any(b[stop+16:-144])
    return digest(b),blocks,edits
sha0,blocks0,before=inspect(sys.argv[1])
sha1,blocks1,after=inspect(sys.argv[2])
assert sha0=='a572d54f3980274ecf17411cec8ba6d953a51e32f76bbf41d2532c629fb14dff'
assert sha1=='dcd575619078e0e74788e22b549408907c154acb5922dd37acf6624ec375d256'
assert blocks0==blocks1 and before.keys()==after.keys() and len(before)==10
print('PASS equal structure and unedited property blocks:',len(blocks0))
print('PASS polygon indices, rig, animation, UV, skin, material references, metadata unchanged')
moved=0
for key,base in before.items():
    new=after[key]
    change=[math.dist(a,b) for a,b in zip(base,new,strict=True)]
    if key.endswith('/Vertices'):
        moved+=sum(x>1.e-7 for x in change)
        assert max(change)<.007
    else:
        assert all(abs(math.hypot(*v)-1)<.0001 for v in new)
    print('PASS',len(base),key.split('/')[-1],sum(x>1.e-7 for x in change),'max delta',round(max(change),6))
assert moved==6534
print('PASS vertices displaced over 1e-7:',moved)
print('source SHA256',sha0)
print('output SHA256',sha1)
