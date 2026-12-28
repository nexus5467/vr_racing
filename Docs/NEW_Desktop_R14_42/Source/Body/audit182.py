"""Numerical sanity checks for R182Lip and prior-change preservation.
python -B audit182.py R1440_RESOURCES R1441_RESOURCES OUT_FOLDER
"""
from panel182 import *
initial,parent,current=map(Path,sys.argv[1:4])
oldhash={'R174Studio':'0103af03e5dd82f9c3fb49046709636d4b877d9b5812085556060659739c7dcb',
         'R174Driver':'658df9146b58880e81225e9e8cea7db74b57afc40c2e8a64a2acb48fad9dcc5d'}
report={}
for key,digest in HASH.items():
    path=key+'.bytes'
    a,b,c=[(root/path).read_bytes() for root in [initial,parent,current]]
    assert sha256(a).hexdigest()==oldhash[key] and sha256(b).hexdigest()==digest
    u,r,_=read(a);v,t,_=read(b);w,f,_=read(c)
    prior_vertex=(u!=v).any(1);new_vertex=(w!=v).any(1)
    prior_face=(r!=t).any(1);new_face=(f!=t).any(1)
    report[key]={'prior_vertex':int(prior_vertex.sum()),'prior_face':int(prior_face.sum()),
      'vertex_both':int((prior_vertex&new_vertex).sum()),
      'face_index_both':int((prior_face&new_face).sum())}
    assert not (prior_vertex&new_vertex).any() and not (prior_face&new_face).any()
    assert np.array_equal(v[:,:3].min(0),w[:,:3].min(0))
    assert np.array_equal(v[:,:3].max(0),w[:,:3].max(0))
# Width and coordinate are in mm here. This checks profile behaviour,
# not the shader compiler, frame rate or real projected pixel width in VR.
def profile(s,width):
    r=2.15;inv=1/np.sqrt(r*r+7./12*width*width)
    front=(np.maximum(0,1-((s-2.78)*inv)**2)**2)*(r*inv)
    back=(np.maximum(0,1-((s+2.78)*inv)**2)**2)*(r*inv)
    return front,front-back
def old(s,width):
    return np.sign(s)*np.maximum(0,1-np.abs(np.abs(s)-2.35)/(2.05+.39*width))*min(1,2.9/width)
s=np.linspace(-60,60,120001)
report['lip']={}
for w in [.15,.5,1,2,4,8,16,32]:
    a,d=profile(s,w)
    assert abs(d[len(s)//2])<1.e-10
    assert np.max(abs(d+d[::-1]))<1.e-10
    assert abs(a.sum()*.001-16*2.15/15)<1.e-7
    tiny=np.array([-1.e-6,1.e-6])
    report['lip'][w]=dict(peak_slope=float(d.max()*.385),area_mm=float(.001*a.sum()),
        old_centre_step=float(.49*np.diff(old(tiny,w))[0]),
        new_centre_step=float(.385*np.diff(profile(tiny,w)[1])[0]))
print(json.dumps(report,indent=2))
