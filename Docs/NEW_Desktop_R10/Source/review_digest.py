"""Offline shot triage. Reads original JPEG frames without altering any source file."""
from pathlib import Path
import numpy as np, av,json,argparse
def measure(path):
 with av.open(str(path)) as f:
  image=next(f.decode(video=0)).to_ndarray(format='rgb24')[::6,::6]
 pixels=image.astype(np.float32)
 r,g,b=pixels.transpose(2,0,1);grey=.21*r+.72*g+.07*b
 red=(r>63)&(r>1.98*g)&(r>1.52*b)
 black=grey<7
 return dict(clipped=float(np.mean(grey>246)),dark=float(black.mean()),pink=float(((r>220)&(g<26)&(b>217)).mean()),red=float(np.mean(red))),grey
def summary(base,scenes):
 result=[];issues=[]
 for key,folder,length,stride in scenes:
  chosen=[];files=sorted((base/folder).glob('[0-9][0-9][0-9][0-9].jpg'))
  assert len(files)==length,folder
  for start in range(0,length,stride):
   best=0;idx=start;prev=None
   for j in range(start,start+stride):
    rec,x=measure(files[j])
    if rec['pink']>.004 or rec['dark']>.978 or rec['clipped']>.972:issues.append(files[j].name+'@'+key)
    score=np.mean(abs(x-prev)) if prev is not None else 0
    prev=x
    if score>best:best=score;idx=j
   chosen.append(idx)
  result.append(dict(view=key,frames=length,highest_motion_indices=chosen))
 return dict(shots=result,technical_flags=issues,limitations='Sparse pixel checks and frame differences only. No automatic judgement of surface quality.')
if __name__=='__main__':
 parser=argparse.ArgumentParser();parser.add_argument('--base',default='.')
 args=parser.parse_args()
 report=summary(Path(args.base),[('cockpit','leftFilm',1200,120),('chase','afterFilm',1200,120),('details','studioOrbit',360,120)])
 print(json.dumps(report,ensure_ascii=False,indent=1))
