import json, math, numpy as np
D = json.load(open('centerline_open.json', encoding='utf-8'))
d, SEG = D["design"], D["segment"]
A1,P1,A2,P2,A3,P3 = d["height_harmonics"]
SCALE, ZAMP = d["plan_scale_m"], d["z_amplitude_m"]
def resample(pts, n, closed=False):
    if closed: pts = np.vstack([pts, pts[:1]])
    seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    s = np.concatenate([[0.0], np.cumsum(seg)])
    st = np.linspace(0.0, s[-1], n)
    return np.column_stack([np.interp(st, s, pts[:,k]) for k in range(3)])
t = np.linspace(0, 2*np.pi, 60000, endpoint=False)
x = np.sin(t) + 2*np.sin(2*t); y = np.cos(t) - 2*np.cos(2*t)
w = 1 + 0.16*np.sin(t+0.6)
z = A1*np.sin(t+P1) + A2*np.sin(2*t+P2) + A3*np.sin(3*t+P3)
closed = np.column_stack([x*w*SCALE, y*w*SCALE, z*ZAMP])
total = float(np.linalg.norm(np.diff(np.vstack([closed,closed[:1]]),axis=0),axis=1).sum())
closed = resample(closed, 4000, True)[:-1]
ds0 = total/len(closed)
i0 = int(round(SEG["start_s_m"]/ds0)) % len(closed)
m = int(round(SEG["removed_arc_m"]/ds0))
keep = np.arange(i0, i0+len(closed)-m+1) % len(closed)
pts = resample(closed[keep], 1600)
ds = np.linalg.norm(np.diff(pts,axis=0),axis=1).mean()
print("AN ds=%.3f n=%d len=%.1f" % (ds, len(pts), ds*len(pts)))
print("AN bbox x:[%.1f,%.1f] y:[%.1f,%.1f] z:[%.1f,%.1f]" % (pts[:,0].min(),pts[:,0].max(),pts[:,1].min(),pts[:,1].max(),pts[:,2].min(),pts[:,2].max()))
t1 = np.gradient(pts,axis=0); t1 /= np.linalg.norm(t1,axis=1)[:,None]
dt = np.gradient(t1,axis=0)/ds
th, th2 = t1[:,:2], dt[:,:2]
k = (th[:,0]*th2[:,1]-th[:,1]*th2[:,0])/(np.linalg.norm(th,axis=1)**3+1e-9)
rad = 1/np.maximum(np.abs(k),1e-9)
print("AN  s(m)   R(m)   head   grade%     z       x       y")
for s in range(0, 2500, 100):
    i = min(int(s/ds), len(pts)-1)
    hd = math.degrees(math.atan2(t1[i,1], t1[i,0]))
    print("AN %5d %7.0f %7.1f %7.2f %7.1f %7.1f %7.1f" % (s, rad[i], hd, t1[i,2]*100, pts[i,2], pts[i,0], pts[i,1]))
