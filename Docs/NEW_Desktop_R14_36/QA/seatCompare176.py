from pathlib import Path
from PIL import Image
import numpy as np
for k in ['Near','Door','Inspect','Ready','Seat','Night','Rain']:
 a,b=[np.asarray(Image.open(Path(p)/f'{k}.jpg'),float) for p in ['Seat176_0','SeatC176_0']]
 diff=abs(a-b).max(axis=2)
 print(k,'mean RGB peak delta',round(diff.mean(),4),'fraction > 8/255',round((diff>8).mean(),4),'max',diff.max())
