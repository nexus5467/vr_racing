from pathlib import Path
import sys,shutil,hashlib,subprocess,tempfile
here=Path(__file__).resolve().parent
base=here.parent if here.name=='QA' else here.parents[1]/'VR_Art/R14_36_NEW'
qa=base/'QA'
def sha(p):return hashlib.sha256(p.read_bytes()).digest()
with tempfile.TemporaryDirectory(dir=here) as td:
 wd=Path(td)
 for path in qa.glob('Screen176*.txt'):shutil.copyfile(path,(wd/path.name).with_suffix('.log'))
 for path in qa.glob('Screen176*_clock.csv'):shutil.copyfile(path,wd/path.name)
 for t in ('New','Old'):
  for n in (425,840):
   name=f'Screen176{t}QHDNightNative_View{n}.png'
   shutil.copyfile(qa/name if n==425 else base/'Frames'/(t+'Grid.png'),wd/name)
 def run(program,*args):subprocess.run([sys.executable,'-B','-X','utf8',str(base/'Source'/program),*args],check=True,cwd=wd,stdout=subprocess.DEVNULL)
 run('Studio/perf176.py')
 run('Stream/frames176.py','--inputs',str(qa/'Raw176'))
 for n in ['GPU176.csv','Bridge176.csv','Changes176.csv','Marks176.csv','Events176.csv','Slow176.csv','Mirrors176.csv','Streaming176.csv']:
  assert sha(wd/n)==sha(base/'Reports'/n),n
 run('Stream/frames176.py','--inputs',str(qa/'Repeats'),'--retry')
 for n in ['Streaming176.csv','Bridge176.csv','Changes176.csv','Marks176.csv','Events176.csv','Slow176.csv','Mirrors176.csv']:
  assert sha(wd/n)==sha(base/'Reports'/'Retry'/n),n
subprocess.run([sys.executable,'-X','utf8','-B',str(qa/'repeat176.py')],check=True,stdout=subprocess.DEVNULL)
subprocess.run([sys.executable,'-X','utf8','-B',str(qa/'survey176.py')],check=True,stdout=subprocess.DEVNULL)
print('Verified GPU and route replay summaries against the packaged sources.')
