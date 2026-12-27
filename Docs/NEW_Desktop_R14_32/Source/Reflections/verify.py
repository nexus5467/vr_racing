"""Read the shipped mesh channels and check local tyre-plane reflections.
Usage: python verify.py path/to/Assets/NEW_R10
"""
import sys,struct,math
from pathlib import Path
import numpy as np
root=Path(sys.argv[1])
total=0
for key in ('R162Pack','R163Fastback','R163Rally','R166PG86','R166S34'):
    buf=(root/'Resources'/(key+'.bytes')).read_bytes()
    offset=0
    for lod in (0,1):
        size,count=struct.unpack_from('<ii',buf,offset)
        offset+=8
        v=np.frombuffer(buf,dtype='<f4',count=size*7,offset=offset).reshape(size,7)
        offset+=28*size
        tri=np.frombuffer(buf,dtype='<i4',count=count,offset=offset)
        offset+=4*count
        assert count%3==0 and tri.min()>=0 and tri.max()<size and np.isfinite(v).all()
        points=v[:,:3].astype(float)
        points[:,1]+=.036 if key=='R162Pack' else 0
        assert -.008<=points[:,1].min()<=.006 and points[:,1].max()>1
        assert (v[:,6]==0).any()
        reflected=points.copy()
        reflected[:,1]*=-1
        for yaw in np.deg2rad([-180,-95,-35,0,48,90,170]):
            for bank in np.deg2rad([-16,-3,0,8,19]):
                cy,sy=math.cos(yaw),math.sin(yaw)
                cb,sb=math.cos(bank),math.sin(bank)
                mat=np.array([[cy*cb,-cy*sb,sy],[sb,cb,0],[-sy*cb,sy*sb,cy]])
                up=mat[:,1]
                src=points[::41]@mat.T
                target=reflected[::41]@mat.T
                expected=src-2*(src@up)[:,None]*up
                assert np.max(np.abs(target-expected))<1e-6
                total+=len(src)
        print(key,lod,'tris',count//3,'tyre plane mm',round(points[:,1].min()*1000,2))
    assert offset==len(buf)
print('reflected vertex checks',total)
buf=(root/'Resources/R13Windows.bytes').read_bytes()
offset=0
mirrors=0
for model in range(20):
    n,c,w=struct.unpack_from('<iii',buf,offset)
    offset+=20
    pts=np.frombuffer(buf,dtype='<f4',count=n*5,offset=offset).reshape(n,5)
    offset+=(n+w)*20+c*2
    if not n:continue
    for group in np.split(pts,n//25):
        x,y,z,u,v=group[24]
        assert np.corrcoef(group[:,0],group[:,3])[0,1]<-.98
        if abs(x)>.3:assert (x<0 and u>.5) or (x>0 and u<.5)
        else:assert abs(u-.5)<.01
        mirrors+=1
print('R13 glass UV fans',mirrors)
assert mirrors==56
for width,limit in ((256,2),(384,4),(512,4),(768,7)):
    height=round(width/16*9/4)*4
    print(width,height,'max uncompressed KB',round(width*height*6/1024,2),'budget',limit)
print('PASS')
