"""Bake R11 streetscape and terrain dressing in the existing R10 mesh format."""
import csv
import math
import struct
import sys
from collections import Counter
from pathlib import Path

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree
from scipy.spatial import cKDTree

HERE = Path(__file__).resolve().parent
source_mesh = np.load(HERE / 'Contact.npz')

X, Y, Z = np.eye(3)
DOWN = (0, -1, 0)
rng = np.random.default_rng(113611)
stats = Counter()
groups = {}


def unit(v):
    return v / max(1e-8, np.linalg.norm(v))


class Mesh:
    def __init__(self):
        self.vertices = []
        self.triangles = []

    def patch(self, positions, faces, material):
        positions = np.array(positions)
        faces = np.array(faces)
        p = positions[faces]
        normal = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        smooth = np.zeros_like(positions)
        for corner in range(3):
            np.add.at(smooth, faces[:, corner], normal)
        smooth /= np.maximum(np.linalg.norm(smooth, axis=1, keepdims=True), 1e-8)
        values = np.broadcast_to(np.asarray(material), (len(positions), 1)) if np.isscalar(material) else np.asarray(material).reshape(-1, 1)
        self.triangles.extend(faces + len(self.vertices))
        self.vertices.extend(np.column_stack((positions, smooth, values)))

    def face(self, positions, material):
        self.patch(positions, [(0, j, j + 1) for j in range(1, len(positions) - 1)], material)

    def box(self, p, w, h, d, c, axes=(X, Y, Z)):
        p = np.asarray(p)
        a, b, l = np.asarray(axes) * np.array([w, h, d])[:, None] * .5
        for u, v, k in [(a, b, l), (b, l, a), (l, a, b)]:
            for s in [-1, 1]:
                q = p + k * s
                self.face([q-u-v*s, q+u-v*s, q+u+v*s, q-u+v*s], c)

    def rings(self, rings, material, cap=False):
        sides = len(rings[0])
        faces = []
        for ring in range(len(rings)-1):
            for i in range(sides):
                a = ring * sides + i
                b = ring * sides + (i+1) % sides
                faces.extend(((a, a+sides, b), (b, a+sides, b+sides)))
        if cap:
            first = (len(rings)-1)*sides
            faces.extend((first, first+i+1, first+i) for i in range(1,sides-1))
        self.patch(np.concatenate(rings), faces, material)

    def branch(self, points, widths, c=10.35, sides=6):
        axis = unit(points[-1] - points[0])
        a = unit(np.cross(axis, X if abs(axis[0]) < .8 else Z))
        b = np.cross(a, axis)
        angle = np.arange(sides) * (math.tau / sides)
        rim = np.cos(angle[:, None]) * a + np.sin(angle[:, None]) * b
        self.rings([p + r * rim for p, r in zip(points, widths)], c, cap=True)

    def lobe(self, center, radii, c, sides=12, levels=6):
        theta = np.arange(sides) * math.tau / sides
        phase, turn = rng.uniform(0, math.tau, 2)
        rings, tones = [], []
        for latitude in np.linspace(-1.55, 1.55, levels):
            a = theta + turn
            ripple = 1 + .14 * np.sin(a*3+latitude*4+phase) + .08 * np.sin(a*5-latitude*3)
            r = math.cos(latitude) * ripple
            height = math.sin(latitude) + .098*r*np.sin(a*2+phase)
            rings.append(center + np.column_stack((r*np.cos(a), height, r*np.sin(a)))*radii)
            tones.extend(c + .16 + .44*(height+1)*.5 + .13*np.cos(a+phase))
        self.rings(rings, tones, cap=True)

    def save(self, stream, kind):
        vertices = np.asarray(self.vertices, '<f4')
        indices = np.asarray(self.triangles, '<i4')
        assert 3 <= len(vertices) < 65536 and indices.size <= 400000
        stream.write(struct.pack('<iii', kind, len(vertices), indices.size))
        stream.write(vertices.tobytes())
        stream.write(indices.tobytes())


def mesh(key):
    if key not in groups:
        groups[key] = Mesh()
    return groups[key]


route = np.loadtxt(HERE / 'right.csv', delimiter=',')
city = route[route[:, 0] == 0]
city_route = cKDTree(city[:, [1, 3]])
mountain_route = route[route[:, 0] <= 4]
mountain_clearance = cKDTree(mountain_route[:, 1:4])
with (HERE / 'blocks.csv').open(newline='') as source:
    blocks = list(csv.DictReader(source))
buildings = [b for b in blocks if b['root'] in ('CitySite_Buildings_Random', 'NEW_R05_City', 'Sixpercentstreet')
             and b['object'] != 'Far' and 1 < float(b['sy']) and max(float(b['sx']), float(b['sz'])) < 70
             and float(b['y'])-float(b['sy'])*.5 < 7]
building_points = np.array([[float(b[k]) for k in ('x', 'z')] for b in buildings])
building_halves = np.array([[float(b[k]) for k in ('sx', 'sz')] for b in buildings])*.5
deck = next(row for row in blocks if row['root'] == 'CitySite_Deck')
deck_center = np.array([float(deck[k]) for k in ('x','z')])
deck_half = np.array([float(deck[k]) for k in ('sx','sz')])*.5
deck_height = float(deck['y'])


def building_gap(p):
    return np.linalg.norm(np.maximum(0, abs(building_points-p[[0, 2]])-building_halves), axis=1).min()


def street_clear(p, reach):
    return (city_route.query(p[[0, 2]])[0] > 11.55+reach
            and building_gap(p) > reach
            and np.all(abs(p[[0, 2]]-deck_center)+reach < deck_half))


def broadleaf(g, p, scale, narrow):
    turn = rng.uniform(0, math.tau)
    lean = .28 * np.array([math.cos(turn), 0, math.sin(turn)])
    crown = p + scale * (Y*4.03 + lean)
    g.branch([p-Y*.05, p+Y*1.18*scale, crown], np.array([.19, .142, .064])*scale, sides=8)
    spread = .72 if narrow else 1
    g.lobe(crown + Y*1.12*scale, scale*np.array([1.55*spread, 1.58, 1.52*spread]), 7)
    for b in range(5):
        angle = turn + b*2.399
        r = np.array([math.cos(angle), 0, math.sin(angle)])
        tip = crown + scale * (spread*r*rng.uniform(.93,1.48)+Y*rng.uniform(.1,1.18))
        g.branch([p+Y*scale*(2.15+b*.19), crown+r*scale*.58-Y*scale*.32, tip],
                 np.array([.078,.051,.020])*scale)
        g.lobe(tip, scale*np.array([1.07*spread,1.05,1.11*spread])*rng.uniform(.85,1.15),
               7 if b % 3 else 9, sides=10, levels=5)


# The four top vertices of each original kerb section run from outside to inside to outside.
context = [(i,str(name),source_mesh['v%d'%i],source_mesh['f%d'%i]) for i,name in enumerate(source_mesh['names'])]
kerb = next(v[:,[0,2,1]] for _,name,v,_ in context if name == 'Track_Kerb')
kerb = kerb[:len(kerb)//3].reshape(-1,4,3)
assert np.allclose(kerb[:,:,1], 2.99, atol=.002)
for side in (0,3):
    edge, inner = kerb[:,side], kerb[:,1 if side == 0 else 2]
    outward = (edge-inner)/np.linalg.norm(edge-inner,axis=1,keepdims=True)
    length = np.r_[0,np.cumsum(np.linalg.norm(np.diff(edge,axis=0),axis=1))]
    apron = []
    for j, (p, n) in enumerate(zip(edge,outward)):
        room = max(.29, min(2.95, building_gap(p)*.80,
                            building_gap(p+n)*.90+.74, length[j]*.32, (length[-1]-length[j])*.32))
        for _ in range(4):
            q = p+n*room
            if city_route.query(q[[0,2]])[0] >= 11.65 or room <= .33:
                break
            room *= .74
        start = p+Y*.006
        drain = p+n*min(.23, room*.44)-Y*.045
        walk = p+n*max(.24,room*.79)-Y*.049
        toe = p+n*room+Y*(deck_height-p[1]-.017)
        apron.append((start,drain,walk,toe))
    for j in range(len(edge)-1):
        g = mesh((0, j//40))
        for strip, material in enumerate((18.45,15.42,18.08)):
            face = np.array([apron[j][strip],apron[j][strip+1],
                             apron[j+1][strip+1],apron[j+1][strip]])
            if np.cross(face[1]-face[0],face[2]-face[0])[1] < 0:
                face = face[::-1]
            g.face(face, material)
        stats['paved'] += np.linalg.norm(edge[j+1]-edge[j])

    for count, marker in enumerate(np.arange(7+side*1.6,length[-1]-10,6.7)):
        j = np.searchsorted(length,marker)
        blend = (marker-length[j-1])/(length[j]-length[j-1])
        p = edge[j-1]*(1-blend)+edge[j]*blend
        n = unit(outward[j-1]*(1-blend)+outward[j]*blend)
        t = np.cross(n,Y)
        axes = (n,Y,t)
        p[1] = deck_height
        g = mesh((0,j//40))

        def box(x, y, z, w, h, d, material):
            g.box(p+n*x+t*z+Y*y,w,h,d,material,axes)

        if count % 3 == 0 and street_clear(p+n*.61,.26):
            box(.61,.153,0,.40,.038,.79,0)
            for z in np.linspace(-.30,.30,7):
                box(.61,.177,z,.30,.011,.026,1)
            stats['drains'] += 1
        if count % 8 == 1 and street_clear(p+n*1.66,1.10):
            box(1.66,.35,0,.24,.65,.24,2)
            box(1.66,3.40,0,.098,6.46,.098,2)
            box(1.17,6.57,0,1.08,.097,.11,2)
            box(.64,6.52,0,.60,.13,.27,1)
            box(.64,6.447,0,.53,.025,.21,6)
            if count % 16 == 1:
                box(1.66,4.56,0,.082,1.49,1.07,3 if (count//16)%2 else 5)
                for z in [-.49,.49]:
                    box(1.66,4.56,z,.094,1.52,.033,1)
            stats['lights'] += 1
        if count % 4 == 2 and street_clear(p+n*2.1,1.23):
            for z in (-.65,.65):
                box(2.15,.25,z,.42,.49,.095,2)
            for x in (1.98,2.15,2.32):
                box(x,.49,0,.146,.075,1.82,20)
            for y in (.71,.91):
                box(2.38,y,0,.065,.15,1.82,20)
            box(2.12,.01,0,.59,.012,1.95,18)
            if street_clear(p+n*2.06+t*1.47,.35):
                q = p+n*2.06+t*1.47
                g.branch([q,q+Y*.68,q+Y*.78],[.208,.244,.228],1.46,10)
                g.lobe(q+Y*.79,[.229,.037,.229],0,sides=10,levels=4)
            stats['benches'] += 1
        if count % 7 == 3 and street_clear(p+n*1.08,.28):
            box(1.08,.139,0,.49,.019,.80,19)
            for z in (-.63,.63):
                q = p+n*1.08+t*z
                g.branch([q,q+Y*.66,q+Y*.70],[.089,.089,.061],2.42,8)
            stats['tactile'] += 1
        if count % 2 == 0:
            for offset in (3.75,5.18,7.14,2.67):
                q = p+n*offset
                if not street_clear(q,1.63):
                    continue
                box(offset,.24,0,1.49,.48,2.73,1)
                box(offset,.472,0,1.4,.06,2.64,16)
                for z in (-1.30,1.30):
                    box(offset,.48,z,1.53,.10,.15,18.63)
                for x in (-.69,.69):
                    box(offset+x,.48,0,.15,.10,2.65,18.63)
                for k in range(3):
                    d = (k-1)*.83
                    g.lobe(q+t*d+Y*.60,[.53,.31,.49],21,sides=9,levels=5)
                    if count % 6 == 0:
                        for _ in range(4):
                            plant = q+t*(d+rng.uniform(-.34,.34))+n*rng.uniform(-.34,.34)+Y*rng.uniform(.73,.87)
                            g.lobe(plant,[.093,.082,.093],17,sides=6,levels=4)
                if rng.random() > .16:
                    wide = street_clear(q,3.07)
                    scale = rng.uniform(.88,1.0) if wide else rng.uniform(.64,.75)
                    broadleaf(g,q+Y*.47,scale,not wide or count%6 == 2)
                    stats['city trees'] += 1
                stats['planters'] += 1
                break


# Place awnings and exterior lights on measured storefront planes.
for _, name, vertices, faces in context:
    if not name.startswith('MainCity_Building_') or not any(k in name for k in
            ('Coffee','Grocery','Noodle','Album','Workshop','Arcade','Equipment','Live')):
        continue
    vertices = vertices[:,[0,2,1]]
    center = (vertices.min(0)+vertices.max(0))*.5
    distance, near = city_route.query(center[[0,2]])
    if not 16 < distance < 36:
        continue
    storefront = BVHTree.FromPolygons(vertices.tolist(),faces[:,[0,2,1]].tolist(),all_triangles=True)
    ray = city[near,1:4].copy()
    ray[1] = deck_height+3.12
    direction = center-ray
    direction[1] = 0
    direction = unit(direction)
    hit, normal, _, _ = storefront.ray_cast(ray,direction,40)
    if hit is None or abs(normal[1]) > .22:
        continue
    hit = np.array(hit)
    n = np.array(normal)
    n[1] = 0
    n = unit(n) * (-1 if n@direction>0 else 1)
    if n@direction > -.52 or city_route.query((hit+n*1.8)[[0,2]])[0] < 13.6:
        continue
    t = np.cross(n,Y)
    ends = [storefront.ray_cast(ray+t*a,direction,40)[0] for a in (-1.43,1.43)]
    if any(a is None or abs((np.array(a)-hit)@n) > .40 for a in ends):
        continue
    material = 5 if 'Coffee' in name or 'Noodle' in name else 22
    g = mesh((0, 'facade', int(hit[0]//102), int(hit[2]//102)))
    for i in range(8):
        u = t*(-1.42+i*.355)
        low = hit+n*1.13-Y*.35+u
        high = hit+n*.055+Y*.08+u
        c = material if i%2 == 0 else 23
        g.face([high,high+t*.355,low+t*.355,low],c)
        g.face([low,low+t*.355,low+t*.355-Y*.21,low-Y*.21],c)
    for s in (-1,1):
        q = hit+t*s*1.28
        g.branch([q+n*.12-Y*.40,q+n*1.09-Y*.35],[.024,.024],2.45)
        g.box(q+n*.18-Y*.64,.28,.25,.15,2,(t,Y,-n))
        g.box(q+n*.262-Y*.65,.163,.108,.032,6,(t,Y,-n))
    stats['awnings'] += 1


vertices, faces = source_mesh['mountain'],source_mesh['triangles']
terrain = BVHTree.FromPolygons(vertices.tolist(),faces.tolist(),all_triangles=True)
del vertices, faces, context


def mountain_clear(p, radius):
    dist, closest = mountain_clearance.query(p)
    return dist > radius + max(21, mountain_route[closest,4]*.5+3)


def pine(g, ground, height):
    narrow = rng.uniform(.15,.23)*height
    drift = rng.normal(0,.037*height,3)*[1,0,1]
    p = ground-Y*.44
    g.branch([p,p+Y*.38*height,p+Y*.92*height+drift],
             np.array([.022,.015,.005])*height, sides=5)
    angle = np.arange(9)*math.tau/9+rng.uniform(0,math.tau)
    towers = rng.uniform(.80,1.22,9)
    c = rng.choice([7,11,25],p=[.16,.65,.19])
    for tier in range(5):
        floor = p+Y*(.21+.145*tier)*height+drift*(tier/4)
        a = angle+tier*.71
        r = np.column_stack((np.cos(a),a*0,np.sin(a)))
        skirt = narrow*(1-tier*.166) * towers
        dip = np.where(np.arange(9)%2==0,.048,-.059)*height
        rings = [
            floor+r*(skirt*.60)[:,None]-Y*height*.041,
            floor+r*skirt[:,None]+dip[:,None]*Y,
            floor+r*(skirt*.48)[:,None]+Y*height*.095,
            floor+r*.019*height+Y*height*(.263-tier*.016),
        ]
        g.rings(rings,c+np.repeat([.20,.46,.67,.80],9))


def talus(g, p, n, scale):
    # Bury the outer ring in the sampled rock and expose an irregular shoulder above it.
    tangent = unit(np.cross(Y,n))
    outward = np.cross(tangent,Y)
    if np.linalg.norm(tangent) < .01:
        return False
    angle = np.arange(12)*math.tau/12
    ripple = rng.uniform(.83,1.19,12)
    rim = (np.cos(angle[:,None])*tangent*.92 + np.sin(angle[:,None])*outward*.54)*ripple[:,None]*scale
    rings = []
    for ratio, rise in ((.96,-.34),(.74,.09),(.36,.195),(.035,.155)):
        ring = []
        for q in p+rim*ratio:
            hit, _, _, _ = terrain.ray_cast(q+Y*33,DOWN,76)
            if hit is None or abs(hit.y-p[1])>28:
                return False
            ring.append(np.array(hit)+Y*(rise*scale))
        rings.append(ring)
    # From the buried outside toward the center, the winding matches upward terrain.
    g.rings(rings,24+np.repeat([.24,.43,.64,.74],12),cap=True)
    return True


planted = set()
for stage in (0,1,3):
    path = route[route[:,0] == stage,1:4]
    for j in range(5,len(path)-5,19 if stage==1 else 22):
        right = unit(np.cross(Y,path[j+4]-path[j-4]))
        for side in (-1,1):
            base = path[j]+right*side*rng.uniform(32,188)
            for k in range(7):
                origin = base+rng.normal(0,18,3)*[1,0,1]+Y*188
                hit, norm, _, _ = terrain.ray_cast(origin,DOWN,377)
                if hit is None or norm[1] < .29 or hit.y < 5:
                    continue
                p, n = np.array(hit),np.array(norm)
                height = rng.uniform(4.4,13.4)
                cell = tuple(np.floor(p/5.5).astype(int))
                if cell in planted or not mountain_clear(p+Y*.5*height,.65*height):
                    continue
                planted.add(cell)
                tile = tuple(np.floor(p/143).astype(int))
                if n[1] > .56 and k != 6:
                    pine(mesh((1,*tile)),p,height)
                    stats['ridge conifers'] += 1
                elif n[1] > .40 and k % 2 == 0:
                    g = mesh((1,*tile))
                    for b in range(3):
                        q = p+unit(np.cross(n,Y))*(b-1)*height*.19
                        r = rng.uniform(.9,1.65)
                        g.lobe(q,[r,r*.71,r*.93],21,sides=8,levels=5)
                    stats['slope scrub patches'] += 1
                else:
                    scale = rng.uniform(8.1,28.8)
                    if mountain_clear(p,scale*1.34) and talus(mesh((4,*tile)),p,n,scale):
                        stats['stone shoulders'] += 1


# Keep the original harbour car and rail byte for byte.
output = HERE / 'R10Places.bytes'
legacy = output
with legacy.open('rb') as source:
    harbour = []
    while header := source.read(12):
        kind, vertices, indices = struct.unpack('<iii',header)
        payload = source.read(vertices*28+indices*4)
        if kind in (2,3):
            harbour.append(header+payload)
assert len(harbour) == 2
with output.open('wb') as stream:
    for key, geometry in groups.items():
        if geometry.vertices:
            geometry.save(stream,key[0])
    for block in harbour:
        stream.write(block)
print(dict(stats))
print(f"{sum(len(g.triangles) for g in groups.values()):,} terrain and street triangles, {output.stat().st_size:,} bytes")
