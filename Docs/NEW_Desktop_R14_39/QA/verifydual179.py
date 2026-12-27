from pathlib import Path
import io,subprocess,sys,csv,tempfile
root=Path(__file__).resolve().parent
d=root.parent if root.name=='QA' else root.parents[1]/'VR_Art/R14_39_NEW'
q=d/'QA'
def run(*args):
 subprocess.run([sys.executable,'-X','utf8','-B',*map(str,args)],cwd=q,check=True,stdout=subprocess.DEVNULL)
run(q/'triple179.py')
with tempfile.TemporaryDirectory(dir=q) as tmp:
 p=Path(tmp)
 for phase in ['.']:
  r=d/'Reports'/phase
  run(d/'Source/Stream/roads179.py','--qa',q/phase,'--out',p)
  for x in ('Road179.csv','Peaks179.csv','RoadBudget179.csv'):
   assert (r/'Road'/x).read_bytes()==(p/x).read_bytes(),(x,phase)
  run(d/'Source/Stream/Wave179.py',q,'--out',p)
  assert (r/'Wave179.csv').read_text(encoding='utf-8-sig')==(p/'Wave179.csv').read_text(encoding='utf-8-sig')
  print(phase,'route and entry wave reproduced')
print('all timing comparisons checked')
