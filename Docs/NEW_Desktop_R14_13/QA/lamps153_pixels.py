from PIL import Image
from pathlib import Path
import numpy as np
root=Path(__file__).parent/'After153'
for i in range(13):
 def hot(s):
  rgb=np.asarray(Image.open(root/f'{s}{i:02}.jpg'),dtype=np.int16)
  r,g,b=rgb[230:530,300:865].transpose(2,0,1)
  return int(((r>225)&(r-g>130)&(r-b>130)).sum())
 a,b=hot('tail'),hot('brake')
 print('brake',i,a,b,b-a)
