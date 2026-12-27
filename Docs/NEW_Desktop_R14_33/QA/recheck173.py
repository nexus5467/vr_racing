from pathlib import Path
import sys,shutil,hashlib,subprocess,tempfile
here=Path(__file__).resolve().parent
base=here.parent if here.name=='QA' else here.parents[1]/'VR_Art/R14_33_NEW'
qa=base/'QA'
def sha(p):return hashlib.sha256(p.read_bytes()).digest()
with tempfile.TemporaryDirectory(dir=here) as td:
 wd=Path(td)
 for path in qa.glob('Screen173*.txt'):shutil.copyfile(path,(wd/path.name).with_suffix('.log'))
 for path in qa.glob('Screen173*_clock.csv'):shutil.copyfile(path,wd/path.name)
 for path in (base/'Frames').glob('Screen173*png'):shutil.copyfile(path,wd/path.name)
 def run(program,*args):subprocess.run([sys.executable,'-B','-X','utf8',str(base/'Source'/program),*args],check=True,cwd=wd,stdout=subprocess.DEVNULL)
 run('Rain/metrics173.py')
 run('Stream/frames173.py','--inputs',str(qa/'Raw173'))
 for n in ['GPU173.csv','Bridge173.csv','Changes173.csv','Events173.csv','Slow173.csv']:
  assert sha(wd/n)==sha(base/'Reports'/n),n
print('Verified GPU and route replay summaries against the packaged sources.')
