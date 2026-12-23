"""R14.6 street canopy edge clusters. The manifest gives matched twig anchors
for the 74 existing street trees. Run this module with the original stock
places file in the R14 workspace to resample, or use build(group) at export.
"""
from pathlib import Path
import json,math
import numpy as np
from outdoor import X,Y,Z,unit,stats,Mesh

manifest=Path(__file__).with_name('crown146.json')

def lobes(path):
    with path.open('rb') as f:
        while f.tell()<path.stat().st_size:
            kind,n,m=np.fromfile(f,'<i4',3)
            v=np.fromfile(f,'<f4',n*7).reshape(-1,7)
            f.seek(m*4,1)
            if kind:continue
            k=np.floor(v[:,6]+.01).astype(int)
            mask=np.isin(k,[7,9])&(v[:,1]>4)
            bounds=np.flatnonzero(np.diff(np.r_[False,mask,False]))
            for a,b in bounds.reshape(-1,2):
                yield v[a:b,:3].astype(float)

def sample(path):
    import sys,bpy
    from mathutils.bvhtree import BVHTree
    from scipy.spatial import cKDTree
    sys.path.insert(0,str(Path('../R6').resolve()))
    from metrics import read
    # Original facade triangles and location of the live driving corridor.
    pathpoints=np.loadtxt('right.csv',delimiter=',')
    road=pathpoints[pathpoints[:,0]==0,1:4]
    tree=cKDTree(road[:,[0,2]])
    verts=[];tris=[];offset=0
    for _,name,v,f in read('city'):
        if not name.startswith('MainCity_Building_'):continue
        v=v[:,[0,2,1]]
        if tree.query(v.mean(0)[[0,2]])[0]>44:continue
        verts.append(v);tris.append(f+offset);offset+=len(v)
    walls=BVHTree.FromPolygons(np.vstack(verts).tolist(),np.vstack(tris).tolist(),all_triangles=True)
    rng=np.random.default_rng(114643)
    raw=list(lobes(path))
    assert len(raw)==444
    info=[]
    for j in range(0,len(raw),6):
        main=raw[j]
        assert len(main)==72 and all(len(r)==50 for r in raw[j+1:j+6])
        centre=main.mean(0)
        size=np.ptp(main[:,1])/3.16
        leaves=np.concatenate(raw[j:j+6])
        origins=np.repeat(np.array([q.mean(0) for q in raw[j:j+6]]),[72]+[50]*5,axis=0)
        # Sample upper and side surfaces more densely than the underside.
        chosen=[];twigs=[]
        azimuth=rng.uniform(0,2*np.pi)
        for k in range(23):
            y=(-.54+.065*k if k<13 else .31+.069*(k-13))+rng.uniform(-.074,.074)
            y=np.clip(y,-.59,.994)
            angle=azimuth+k*2.39996
            toward=math.sqrt(1-y*y)*(math.cos(angle)*X+math.sin(angle)*Z)+y*Y
            # Measure support along this direction. Spread placements among neighbouring vertices.
            radial=(leaves-centre)@toward
            offset=leaves-centre-radial[:,None]*toward
            rating=radial-.52*np.linalg.norm(offset,axis=1)
            if chosen:
                d=np.linalg.norm(leaves[:,None]-np.array(chosen)[None,:],axis=2).min(1)
                rating-=np.maximum(.65*size-d,0)*1.35
            index=rating.argmax()
            surface=leaves[index]
            chosen.append(surface)
            root=origins[index]*.37+surface*.63
            tangent=unit(np.cross(toward,Y))
            end=surface+size*(rng.uniform(.24,.57)*toward+tangent*rng.uniform(-.14,.14)+Y*rng.uniform(.04,.13))
            delta=end-root
            if walls.ray_cast(root,unit(delta),np.linalg.norm(delta)+.38*size)[0] is not None:continue
            if walls.find_nearest(end,.34*size)[0] is not None:continue
            if end[1]<5.65 and tree.query(end[[0,2]])[0]<11.8:continue
            twigs.append(np.round(np.r_[root,end],4).tolist())
        info.append([np.round(centre,4).tolist(),round(size,4),twigs])
    manifest.write_bytes((json.dumps(info,separators=(',',':'))+'\n').encode())

def spray(g,root,tip,size,rng):
    axis=unit(tip-root)
    upright=unit(np.cross(axis,X if abs(axis[0])<.91 else Z))
    across=np.cross(axis,upright)
    g.branch([root,tip],[.033*size,.008*size],10.43,3)
    stats['R146 twig tips']+=1
    start=rng.uniform(0,math.tau)
    for k in range(8):
        t=.49+.51*k/7
        point=root*(1-t)+tip*t
        theta=start+2.4*k
        spoke=upright*math.sin(theta)+across*math.cos(theta)
        guide=unit(spoke*(1.22-.40*t)+axis*(.28+.5*t)+Y*.15)
        tangent=unit(np.cross(guide,Y if abs(guide[1])<.88 else X))
        reach=rng.uniform(.205,.41)*size
        a=tangent*reach*rng.uniform(.251,.418)
        rise=reach*rng.uniform(-.24,.078)
        # Broad pointed sprays, slightly folded. Face their normals into the upper hemisphere.
        corners=np.array([point,point+.52*reach*guide-a+Y*.026,point+reach*guide+Y*rise,
                          point+.33*reach*guide+a+Y*.018])
        if np.cross(corners[1]-corners[0],corners[2]-corners[0])[1]<0:
            corners=corners[::-1]
        material=(7 if k%4 else 9) if guide[1]>-.12 else (11 if k%3 else 21)
        tone=np.clip(.35+.25*t+.14*guide[1]+rng.uniform(-.18,.14),.09,.89)
        g.face(corners,material+tone)
        stats['R146 leaf sprays']+=1

def build(group):
    trees=json.loads(manifest.read_text())
    for k,(center,size,twigs) in enumerate(trees):
        if not twigs:continue
        g=group(5,np.array(center))
        rng=np.random.default_rng(46025+k)
        for coords in twigs:
            v=np.array(coords)
            spray(g,v[:3],v[3:],size,rng)
        stats['R146 crowns']+=1

if __name__=='__main__':
    import sys
    if 'sample' in sys.argv:sample(Path('stock/R145Places.bytes'))
    test=Mesh()
    build(lambda k,p:test)
    x=np.array(test.vertices)
    t=np.array(test.triangles)
    a,b,c=x[t,:3].transpose(1,0,2)
    assert np.isfinite(x).all() and np.linalg.norm(np.cross(b-a,c-a),axis=1).min()>1e-9
    assert len(t)<40000
    print(dict(stats),len(x),len(t),round(x[:,1].min(),2))
