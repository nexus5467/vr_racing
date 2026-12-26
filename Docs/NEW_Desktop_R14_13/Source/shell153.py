"""Offline NEW R14.13 paint surface bake for the R14.12 R10Kit (NumPy, SciPy).

Run: python shell153.py R14Kit.bytes shell153.bytes
Verified with Python 3.13, NumPy 2.5.5, SciPy 1.18.1.
Optional strip-light comparison: python shell153_view.py (requires Pillow).
Input and output are distinct files. Only the first mesh's positions and normals
can change. Every UV/attribute, vertex index and following mesh stays in place.
"""
from pathlib import Path
from hashlib import sha256
import argparse
import struct
import numpy as np
from scipy.sparse import coo_matrix, diags
from scipy.sparse.csgraph import connected_components
from scipy.sparse.linalg import spsolve

def dot(x,y):
    return (x*y).sum(-1)

def length(x):
    return np.sqrt(dot(x,x))

def unit(x):
    return x/np.maximum(length(x)[:,None],1e-12)

def ramp(x,a,b):
    x=((x-a)/(b-a)).clip(0,1)
    return x*x*(3-2*x)

def load(data):
    nv,ni=struct.unpack_from('<ii',data)
    assert (nv,ni)==(61810,333129)
    vertex=np.frombuffer(data,'<f4',nv*7,8).reshape(-1,7).astype(float)
    tri=np.frombuffer(data,'<i4',ni,8+nv*28).reshape(-1,3)
    return vertex,tri

def areas(p,t):
    return np.cross(p[t[:,1]]-p[t[:,0]],p[t[:,2]]-p[t[:,0]])

def hinges(p,t):
    # Two opposite vertices of each manifold edge, both triangles unfolded
    # into the same plane. H evaluates the jump of the transverse derivative
    # of a linear field, zero for an affine field even with uneven triangles.
    ijk=np.stack([t,np.roll(t,-1,1),np.roll(t,1,1)],-1).reshape(-1,3)
    e,inv,c=np.unique(np.sort(ijk[:,:2],axis=1),axis=0,return_inverse=True,return_counts=True)
    r=np.argsort(inv.ravel())[np.cumsum(c)[c==2,None]-[2,1]]
    i,j=e[c==2].T
    k,m=ijk[r,2].T
    d=p[j]-p[i]
    span=length(d)
    def across(v):
        along=dot(p[v]-p[i],d)/span**2
        return along,length(p[v]-p[i]-d*along[:,None])
    x,h=across(k)
    y,g=across(m)
    cols=np.c_[i,j,k,m]
    weights=np.c_[(x-1)/h+(y-1)/g,-x/h-y/g,1/h,1/g]
    H=coo_matrix((weights.ravel(),(np.arange(len(cols)).repeat(4),cols.ravel())),
                 shape=(len(cols),len(p))).tocsr()
    return e,c,r//3,cols,span,h,g,H

def bake(data):
    a,t=load(data)
    p=a[:,:3].copy()
    n=a[:,3:6].copy()
    e,c,f,quad,span,h,g,H=hinges(p,t)
    _,label=connected_components(coo_matrix((np.ones(len(e)),e.T),shape=(len(p),len(p))),directed=False)
    # Fixed by the source fingerprint; creased strips and lamp rings are
    # separate islands. No welding, including coincident door/wing edges.
    groups={'hood':[64], 'wing':[11,13,14,219,232,39,204],
            'doors':[8,200], 'rear quarters':[2,149]}
    target=np.isin(label,sum(groups.values(),[]))
    target&=(a[:,6]==0)
    target&=(p[:,1]>.244)
    target&=(p[:,2]<2.205)
    target&=(p[:,2]>-2.06)
    area=areas(p,t)
    fn=unit(area)
    mass=np.bincount(t.ravel(),length(area).repeat(3)/6,minlength=len(a))
    area_alignment=dot(fn,n[t].mean(1))
    target[np.unique(t[area_alignment<.44])]=False
    # Omit cross-crease and bevel terms. Smooth the derivative at the
    # scale of each panel, accounting for irregular sampling density.
    i,j,k,m=quad.T
    quality=ramp(dot(fn[f[:,0]],fn[f[:,1]]),.82,.976)
    quality*=ramp(np.min(area_alignment[f],1),.60,.925)
    quality*=ramp(np.min(dot(n[quad],n[quad].mean(1)[:,None]),1),.84,.975)
    quality*=target[quad].all(1)
    scale=np.select([np.isin(label,[8,200]),label==64,label==11],[.070,.043,.049],default=.041)
    # Penalty integral approximates area times second derivative squared.
    # The floor reduces stiffness near narrow aspect-ratio extremes.
    rigidity=quality*scale[i]**4*span/np.maximum(h+g,.012)
    incidence=H.T@diags(rigidity)@H
    selected=np.flatnonzero(incidence.diagonal()>0)
    def solve(field,fixed,weight,anchor):
        ids=selected[~fixed[selected]]
        M=incidence[ids][:,ids]*weight+diags(anchor[ids])
        delta=spsolve(M,-weight*(incidence[ids]@field))
        out=np.zeros_like(field)
        out[ids]=delta
        return out
    anchor=np.maximum(mass,.000035)
    seam=np.zeros(len(p),bool)
    seam[e[c!=2].ravel()]=True
    # Preserve the original reflection alignment at panel joins, using
    # stronger weights at the two edges of the front door.
    door_end=(abs(p[:,0])>.78)&((abs(p[:,2]-.39)<.12)|(abs(p[:,2]+.80)<.18))
    from scipy.spatial import cKDTree
    is_door=np.isin(label,[8,200])
    joins=[]
    for side in (is_door,~is_door):
        src=door_end & side & target
        dst=door_end & (~side) & target
        dist,idx=cKDTree(p[dst]).query(p[src])
        left,right=np.flatnonzero(src),np.flatnonzero(dst)[idx]
        aligned=(dist<.008)&(dot(n[left],n[right])>.996)
        joins.append(np.c_[left[aligned],right[aligned]])
        anchor[src]+=0.025*np.exp(-(dist/.015)**2)
    anchor[seam&door_end]=np.maximum(.024,anchor[seam&door_end]*3)
    anchor[seam&~door_end]*=3.5
    # Preserve existing near-tangent alignment along the door through a
    # soft shading constraint. No positional coupling across the seam.
    pairs=np.unique(np.sort(np.vstack(joins),axis=1),axis=0)
    J=coo_matrix((np.tile([-1.,1.],len(pairs)),(np.arange(len(pairs)).repeat(2),pairs.ravel())),
                 shape=(len(pairs),len(a))).tocsr()
    base=incidence
    incidence=base+J.T@J*.085
    change=solve(n,~target,1.,anchor)
    incidence=base
    change*=np.minimum(1,.14/np.maximum(length(change),1e-12))[:,None]
    smooth=n.copy()
    smooth[selected]=unit((n+change)[selected])
    # Keep every original panel boundary, split vertex, rim, and folded
    # return in place. Fair only along the original normal, with a limit
    # relative to incident face altitudes in addition to the 0.8 mm cap.
    boundary=~target
    boundary[pairs.ravel()]=True
    boundary[e[c!=2].ravel()]=True
    _,ix,count=np.unique(p,axis=0,return_inverse=True,return_counts=True)
    boundary[count[ix.ravel()]>1]=True
    boundary[t[np.any(a[t,6]>0,1)]]=True
    boundary[quad[dot(fn[f[:,0]],fn[f[:,1]])<.966,:2]]=True
    altitude=length(area)[:,None]/length(p[np.roll(t,-1,1)]-p[np.roll(t,1,1)])
    limit=np.full(len(p),.0008)
    np.minimum.at(limit,t,altitude*.038)
    offset=solve(p,boundary,.028,anchor)
    shift=dot(offset,n).clip(-limit,limit)
    pos=p+n*shift[:,None]
    a[:,:3]=pos
    a[:,3:6]=smooth
    out=data[:8]+a.astype('<f4').tobytes()+data[8+28*len(a):]
    result,tt=load(out)
    v=result[:,:3]
    normals=result[:,3:6]
    face=areas(v,tt)
    assert np.isfinite(result).all() and np.max(abs(length(normals)-1))<2e-5
    assert np.array_equal(v[boundary],p[boundary])
    assert np.array_equal(result[:,6],np.frombuffer(data,'<f4',len(a)*7,8)[6::7])
    assert (dot(face,area)>0).all() and (dot(face,normals[tt].mean(1))>0).all()
    assert len(data)==len(out) and data[8+28*len(a):]==out[8+28*len(a):]
    jump=length(H@n)
    H2=hinges(v,tt)[-1]
    after=length(H2@normals)
    turn=np.degrees(np.arccos(dot(unit(n),unit(normals)).clip(-1,1)))
    displacement=1000*length(v-p)
    print('Vertices',len(v),'triangles',len(tt),'normal edits',sum(length(normals-n)>1e-6),
          'position edits',sum(displacement>.0001),'max mm',displacement.max().round(5))
    print('Fixed vertices',sum(boundary),'foldovers 0, reversed normals 0')
    print('Normal derivative discontinuity (rad/m), manifold edges of smooth patches, p50/p90:')
    for name,parts in groups.items():
        ids=np.isin(label,parts)&target
        ok=ids[i]&(quality>.5)&(np.minimum(h,g)>.001)
        print(name,sum(ok),np.percentile(jump[ok],[50,90]).round(3),'->',
              np.percentile(after[ok],[50,90]).round(3),'normal rotation p90 degrees',
              round(np.percentile(turn[ids],90),3))
    ring=(abs(p[i,0])>.80)&(np.hypot(p[i,1]-.317,p[i,2]-1.3577)<.57)&(quality>.5)&(np.minimum(h,g)>.001)
    print("Front arch subset",sum(ring),np.percentile(jump[ring],[50,90]).round(3),"->",np.percentile(after[ring],[50,90]).round(3))
    print('Index buffer and subsequent parts SHA256',sha256(out[8+28*len(a):]).hexdigest())
    end=8+28*len(a)+tt.size*4
    print("Subsequent parts offset",end,"bytes",len(out)-end,"SHA256",sha256(out[end:]).hexdigest())
    print('Output SHA256',sha256(out).hexdigest())
    return out

if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument('input',type=Path)
    cli.add_argument('output',type=Path)
    args=cli.parse_args()
    if args.input.resolve()==args.output.resolve() or (args.output.exists() and args.input.samefile(args.output)):
        cli.error("Provide a separate output filename to keep the base mesh intact.")
    data=args.input.read_bytes()
    if sha256(data).hexdigest()!='d06af28546300e67803ba9083973319e4f4d2983941bd584ca1cfd2ebb14b5da':
        raise ValueError('Expected unmodified R14.12 R10Kit.bytes')
    args.output.write_bytes(bake(data))
