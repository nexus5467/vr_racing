from pathlib import Path
import io,subprocess,sys,csv,tempfile
root=Path(__file__).resolve().parent
d=root.parent if root.name=='QA' else root.parents[1]/'VR_Art/R14_38_NEW'
q=d/'QA'
def run(*args):
 subprocess.run([sys.executable,'-X','utf8','-B',*map(str,args)],cwd=q,check=True,stdout=subprocess.DEVNULL)
run(q/'triple178.py')
with tempfile.TemporaryDirectory(dir=q) as tmp:
 p=Path(tmp)
 for phase in ['PassA','.']:
  r=d/'Reports'/phase
  run(d/'Source/Stream/roads178.py','--qa',q/phase,'--out',p)
  for x in ('Road178.csv','Peaks178.csv','RoadBudget178.csv'):
   assert (r/'Road'/x).read_bytes()==(p/x).read_bytes(),(x,phase)
  print(phase,'route independently reproduced')
print('all timing comparisons checked')
