"""Check the indexed openings, including new split samples. Usage: python boundary.py OLD NEW"""
from pathlib import Path
from fascia import read,pairs,HASH,sha256,length,dot,np,sys
base,new=map(Path,sys.argv[1:3])
for key in HASH:
 src=(base/(key+'.bytes')).read_bytes()
 assert sha256(src).hexdigest()==HASH[key]
 v,f,_=read(src)
 w,t,_=read((new/(key+'.bytes')).read_bytes())
 e0=pairs(f)[2];e1=pairs(t)[2]
 a=np.unique(e0)
 b=np.setdiff1d(np.unique(e1),a)
 assert np.array_equal(w[a],v[a]) and np.isin(a,e1).all()
 V=v[e0[:,0],:3];d=v[e0[:,1],:3]-V
 distance=[]
 for idx in b:
  p=w[idx,:3];s=dot(p-V,d)/dot(d,d)
  distance.append(length(p-V-d*np.clip(s,0,1)[:,None]).min())
 print(key,'anchor vertices',len(a),'new samples',len(b),'max distance mm',max(distance)*1000)
 assert max(distance)<2e-6
