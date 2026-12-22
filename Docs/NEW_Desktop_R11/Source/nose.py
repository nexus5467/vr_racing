import numpy as np,math
from coach import Part,X,Y,Z
from headlight import curve,strip,unit
def nose():
 g=Part()
 # Swept shield grille, two planes of dark fins, a continuous lip and splitter undercut.
 def node(x,v,offset=0.0):
  a=abs(x/.576)
  floor=.253+.052*a**4
  ceiling=.454-.038*a**4
  return np.array([.026+x,floor+v*(ceiling-floor),2.228-.371*x*x-.013*(v-.64)**2+offset])
 for k in range(-21,22):
  x=k*.026
  t=np.linspace(0,1,7)
  w=np.array([node(x,u) for u in t])
  strip(g,w,w-.016*Z,0)
  strip(g,w-.0017*X,w+.0017*X,13)
 for j in range(9):
  v=.012+.121*j
  a=np.array([node(x,v,.001) for x in np.linspace(-.549,.549,34)])
  strip(g,a,a-.014*Z-.002*Y,0)
  strip(g,a-.00155*Y,a+.00155*Y,1 if j in [0,8] else 13)
 for v in [0.,1.]:
  a=np.array([node(x,v,+.002) for x in np.linspace(-.549,.549,55)])
  curve(g,a,.0041,13)
 # A recessed graphite radiator. Geometric fins stay in front at every viewing angle.
 a=np.array([node(x,0,-.019) for x in np.linspace(-.561,.561,34)])
 b=np.array([node(x,1,-.019) for x in np.linspace(-.561,.561,34)])
 strip(g,a,b,0)
 for side in [-1,1]:
  for i in range(4):
   t=np.linspace(0,1,10)
   x=.606+t*.159
   y=.267+.038*i-.015*t
   z=2.115-.116*t-.041*t**2-.012*side
   front=np.stack((.025+x*side,y,z),axis=1)
   strip(g,front,front-Z*.041+Y*.007,13)
   curve(g,front,.00184,0,5)
 g.make('Nose')
