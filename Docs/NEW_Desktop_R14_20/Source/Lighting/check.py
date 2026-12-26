"""Python 3 reference checks for R160Light.hlsl. No external packages."""
from pathlib import Path
import csv, math

def sat(x):
    return max(0,min(1,x))
def smooth(a,b,x):
    t=sat((x-a)/(b-a))
    return t*t*(3-2*t)
def pair(x,c,r):
    a,b=(sat(1-((x+s*c)/r)**2)**2 for s in (-1,1))
    return max(a,b)+.24*min(a,b)
def receiver(x,y,d,front,high,quality):
    # Centre of the 812 GTS lens pair, metres relative to their front plane.
    a=.67288
    if d<=.025 or d>94 or x>min(22,1.8+.58*d) or y>1.95+.118*d:return 0
    sx=max(x-a,0)
    incidence=(d if front else sx)/math.sqrt(max(.03,d*d+sx*sx+y*y))
    face=.22+.78*incidence
    lower=smooth(-2.3-.065*d,-.7-.065*d,y)
    cut=1-smooth(-.16,.58,y+(.008-.012*sat(x/(1+.18*d)))*d)
    halo=1-smooth(.07+.009*d,1.45+.047*d,y)
    wide=pair(x,a+.085*d,.93+.47*d)
    narrow=pair(x,a+.036*d,.89+.235*d)
    dip=(.72*cut+.28*halo)*wide*(1-smooth(23,47,d))/(1+.00147*d*d)
    beam=(1-smooth(.28+.021*d,1.89+.09*d,y))*(1-smooth(50,94,d))/(1+.00046*d*d)
    main=beam*(.78*narrow+.4*wide)
    pool=(.69*dip+main) if high else dip
    energy=pool*lower*face*smooth(.025,.73,d)*1.11
    base=.18
    strength=.09+base*.76
    if quality>=1:strength+=incidence**4*(.047+base*.13)
    if quality>=2:strength+=.024*halo*wide*(1-face)
    return .981*energy*strength
def rear(brake):
    d=1.5
    return 1.11/(1+.32*d*d)*(.096+.69*.18)*(.24+1.47*brake)

cases=[('car',.54,.16,6,True),('rail',4.1,-.05,13,False),('wall',6.3,.17,22,False),
       ('tunnel',7.8,.6,31,False),('far',.35,.19,59,True),('above',.75,4.2,6,True),
       ('behind',.3,.2,-2,True),('outside',17,0,8,False)]
rows=[]
for tier,shells in [(0,0),(1,4),(2,7)]:
    for name,x,y,d,front in cases:
        lo,hi=(receiver(x,y,d,front,q,tier) for q in (False,True))
        if name in ('above','behind','outside'):assert lo==hi==0
        elif name=='far':assert lo==0<hi
        else:assert hi>lo>0
        rows.append((tier,shells,shells*48,name,x,y,d,int(front),round(lo,6),round(hi,6)))
assert rear(True)>rear(False)>0
with Path(__file__).with_name('Reference.csv').open('w',encoding='utf8',newline='') as out:
    w=csv.writer(out,lineterminator='\n')
    w.writerow('tier shells triangles sample x_m y_m d_m frontal lowGreen highGreen'.split())
    w.writerows(rows)
print('PASS',len(rows),'receiver samples. Rear red channel at 1.5m, tail / braking:',round(rear(False),5),round(rear(True),5))
