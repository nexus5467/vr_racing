from pathlib import Path
import sys,shutil,hashlib,subprocess,tempfile
here=Path(__file__).resolve().parent
base=here.parent if here.name=='QA' else here.parents[1]/'VR_Art/R14_39_NEW'
qa=base/'QA'
def sha(p):return hashlib.sha256(p.read_bytes()).digest()
with tempfile.TemporaryDirectory(dir=here) as td:
 wd=Path(td)
 for path in qa.glob('Screen179*.txt'):shutil.copyfile(path,(wd/path.name).with_suffix('.log'))
 for path in qa.glob('Screen179*_clock.csv'):shutil.copyfile(path,wd/path.name)
 for t in ('New','Old'):
  for n in (425,840):
   name=f'Screen179{t}QHDNightNative_View{n}.png'
   shutil.copyfile(qa/name if n==425 else base/'Frames'/(t+'Grid.png'),wd/name)
 def run(program,*args):subprocess.run([sys.executable,'-B','-X','utf8',str(base/'Source'/program),*args],check=True,cwd=wd,stdout=subprocess.DEVNULL)
 run('Studio/perf179.py')
 run('Stream/frames179.py','--inputs',str(qa/'Raw179'))
 for n in ['GPU179.csv','Bridge179.csv','Changes179.csv','Marks179.csv','Events179.csv','Submit179.csv','Slow179.csv','Mirrors179.csv','Streaming179.csv']:
  assert sha(wd/n)==sha(base/'Reports'/n),n
 run('Stream/frames179.py','--inputs',str(qa/'Repeats'),'--retry')
 for n in ['Streaming179.csv','Bridge179.csv','Changes179.csv','Marks179.csv','Events179.csv','Submit179.csv','Slow179.csv','Mirrors179.csv']:
  assert sha(wd/n)==sha(base/'Reports'/'Retry'/n),n
subprocess.run([sys.executable,'-X','utf8','-B',str(qa/'repeat179.py'),'--check'],check=True,stdout=subprocess.DEVNULL)
subprocess.run([sys.executable,'-X','utf8','-B',str(qa/'survey179.py')],check=True,stdout=subprocess.DEVNULL)
print('Verified GPU and route replay summaries against the packaged sources.')
