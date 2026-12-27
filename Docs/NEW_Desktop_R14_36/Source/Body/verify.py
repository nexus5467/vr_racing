"""Verify both calibrated lens-free painted shells, in metres.
Usage: python -B verify.py PREVIOUS_RESOURCES NEW_RESOURCES
"""
import numpy as np,struct,sys
from pathlib import Path
from build import read,HASH,sha256,pairs,face,dot
src,dest=map(Path,sys.argv[1:3])
for key,digest in HASH.items():
 raw=(src/(key+'.bytes')).read_bytes();assert sha256(raw).hexdigest()==digest
 before,previous,_=read(raw)
 new=(dest/(key+'.bytes')).read_bytes()
 v,t,end=read(new)
 assert end==len(new) and 65536<=len(v)<=110000 and 354552<=t.size<=622800
 assert (v[:,6]>=0).all() and np.max(abs(np.linalg.norm(v[:,3:6],axis=1)-1))<.00002
 assert (dot(face(v[:,:3],t),v[t,3:6].mean(1))>0).all()
 assert len(np.unique(t))==len(v)
 assert t.min()==0 and t.max()==len(v)-1
 q,rows,open_edges,codes=pairs(t)
 def segments(points,pairs):
    return {(tuple(points[i,:3]),tuple(points[j,:3])) for i,j in pairs}
 orig=segments(before,pairs(previous)[2])
 updated=segments(v,open_edges)
 # Each fitted pocket joins the original seams by position, with distinct
 # normal indices on the two sides. Check against the shell edge outside
 # the new vertex range so a duplicate within the patch cannot pass.
 manual=key=='R174Studio'
 grip=(27+27+10+10)*16
 start=len(v)-2*709-grip*(1 if manual else 2)
 outer=segments(v,open_edges[np.max(open_edges,axis=1)<start])
 count=0
 for at in [start,start+709+(0 if manual else grip)]:
    for i in range(12):
        a=tuple(v[at+i,:3]);b=tuple(v[at+(i+1)%12,:3])
        if (b,a) in outer or (a,b) in outer:count+=1
 assert count==24,count
 print(key,len(v),len(t),'pocket joins',count,'/24',len(updated),'indexed boundaries')
 print('Mesh load length',len(new),'bytes. Pinned original boundaries outside pockets')
 def outside(segment):
    for x,y,z in segment:
        if abs(x)>.9 and .735<y<.861 and -.916<z<-.69:return False
    return True
 removed=[e for e in orig-updated if outside(e)]
 added=[e for e in updated-orig if outside(e)]
 print('removed outside',len(removed),'added outside',len(added))
 assert not removed and not added
