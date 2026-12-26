"""Measure fixed image regions in the staged R14.20 inspection renders. Run in QA."""
import csv
from pathlib import Path
from PIL import Image
import numpy as np
d=Path(__file__).resolve().parent.parent
if not (d/'Road').is_dir():d=Path('../../VR_Art/R14_20_NEW')
boxes={'wall':(876,458,1112,539),'rail':(533,259,806,331),'traffic':(840,460,988,505),
       'tunnel':(510,489,729,591),'volume':(713,402,837,430)}
with (d/'Reports'/'LightResponse.csv').open('w',newline='') as f:
 w=csv.writer(f,lineterminator='\n')
 w.writerow(['site','x0','y0','x1','y1','off','low','high'])
 for mode,b in boxes.items():
  values=[]
  for level in ('off','low','high'):
   im=Image.open(d/'Road'/f'{mode}_{level}.jpg').convert('RGB')
   assert im.size==(1440,810)
   y=np.asarray(im.crop(b))@np.array([.2126,.7152,.0722])
   values.append(round(float(y.mean()),2))
  print(mode,values)
  assert values[0]<values[1] and values[0]<values[2],mode
  w.writerow([mode,*b,*values])
