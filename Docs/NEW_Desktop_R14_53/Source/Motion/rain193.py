"""Normal-incidence, critical-angle and bounded-ray tests of the R14.53 812 lens code."""
from pathlib import Path
import sys, json, csv
import numpy as np

def optics(a,x,seed=.78,aa=.09,H=2160):
    # 2-D meridional slice in eye space. Camera points along the input ray.
    a=np.deg2rad(a)
    x=x/np.sqrt(np.maximum(1,x*x*1.19))
    s=np.sin(a);c=np.cos(a)
    eta=.75188
    w=s*eta;z=np.sqrt(.43467647+.56532353*c*c)
    slope=x*(.22+.17*seed)*np.clip(1.18-2.45*aa,0,1)
    N=1/np.sqrt(1+slope*slope)
    cos1=np.clip((slope*w+z)*N,0,1)
    k=1-1.768901*(1-cos1*cos1)
    t=np.clip((k-.002)/.108,0,1);T=t*t*(3-2*t)
    d=(np.sqrt(np.maximum(k,0))-1.33*cos1)*N
    dx=1.33*w+slope*d-s;dz=1.33*z+d-c
    damp=T/np.sqrt(1+22*(dx*dx+dz*dz))
    sx=dx*damp;sz=dz*damp
    current=(sx*c-sz*s)*min(35,H*.024)
    old=(eta*np.sqrt(np.maximum(.04,1-x*x))-np.sqrt(1-eta*eta*x*x))*x*min(14,H*.014)
    vr=np.degrees(np.arctan2(.52*(sx*c-sz*s),1+.52*(sx*s+sz*c)))
    return np.broadcast_arrays(current,old,vr,k,T)

if __name__=='__main__':
    root=Path(sys.argv[1]);out=Path(sys.argv[2])
    shader=(root/'NEW_R10/Shaders/R170Glass.hlsl').read_text('utf8')
    source=(root/'NEW_R08_Race/Materials/R08Windscreen.shader').read_text('utf8')
    assert '#define R193_812_PANE 1' in source
    for marker in ['.75188','.43467647+.56532353','1.768901','1.33*waterRay','1.+22.','min(35.','toward+.52*deltaWS']:
        assert marker in shader
    assert '.00525*.658*secT' in source
    assert 'UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX' in source
    a=np.arange(0,86,.5)[:,None]; u=np.linspace(-1,1,1001)[None,:]
    total=0;peak=0;vrpeak=0;dark=0
    for seed in (0,.5,.78,1):
        for aa in (.023,.09,.204):
            now,before,vr,disc,T=optics(a,u,seed,aa)
            assert np.isfinite(now).all() and np.isfinite(vr).all()
            assert np.all(T[disc<=0]==0) and np.all(now[disc<=0]==0)
            assert np.max(abs(now[0]+np.flip(now[0])))<1e-10
            assert np.max(abs(now[:,500]))<.001
            assert np.max(abs(now))<=35/np.sqrt(22)
            assert np.max(abs(vr))<6.37
            peak=max(peak,np.max(abs(now)))
            vrpeak=max(vrpeak,np.max(abs(vr)))
            dark+=int((disc<0).sum());total+=now.size
    print('PASS 2-D ray positions',total,'negative discriminants',dark)
    print('4K desktop maximum offset (px)',round(peak,5),'max XR capture-vector offset in this slice (deg)',round(vrpeak,5))
    print('2-D analytic slice, central pitch plane. No real HMD or screen capture.')
    with out.open('w',newline='',encoding='utf8') as f:
        wr=csv.writer(f,lineterminator='\n')
        wr.writerow(['angle_deg','radial_position','offset_px','old_px','capture_degrees','discriminant','transmission'])
        for angle in (0,15,30,45,55,61,65,70,75,80,85):
            for x in np.linspace(-1,1,101):
                wr.writerow([angle,round(x,3),*[round(float(v),7) for v in optics(angle,x)]])
