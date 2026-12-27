from pathlib import Path
import sys,shutil,hashlib,subprocess,tempfile
here=Path(__file__).resolve().parent
base=here.parent if here.name=='QA' else here.parents[1]/'VR_Art/R14_38_NEW'
qa=base/'QA'
def sha(p):return hashlib.sha256(p.read_bytes()).digest()
with tempfile.TemporaryDirectory(dir=here) as td:
 wd=Path(td)
 for path in qa.glob('Screen178*.txt'):shutil.copyfile(path,(wd/path.name).with_suffix('.log'))
 for path in qa.glob('Screen178*_clock.csv'):shutil.copyfile(path,wd/path.name)
 for t in ('New','Old'):
  for n in (425,840):
   name=f'Screen178{t}QHDNightNative_View{n}.png'
   shutil.copyfile(qa/name if n==425 else base/'Frames'/(t+'Grid.png'),wd/name)
 def run(program,*args):subprocess.run([sys.executable,'-B','-X','utf8',str(base/'Source'/program),*args],check=True,cwd=wd,stdout=subprocess.DEVNULL)
 run('Studio/perf178.py')
 run('Stream/frames178.py','--inputs',str(qa/'Raw178'))
 for n in ['GPU178.csv','Bridge178.csv','Changes178.csv','Marks178.csv','Events178.csv','Submit178.csv','Slow178.csv','Mirrors178.csv','Streaming178.csv']:
  assert sha(wd/n)==sha(base/'Reports'/n),n
 run('Stream/frames178.py','--inputs',str(qa/'Repeats'),'--retry')
 for n in ['Streaming178.csv','Bridge178.csv','Changes178.csv','Marks178.csv','Events178.csv','Submit178.csv','Slow178.csv','Mirrors178.csv']:
  assert sha(wd/n)==sha(base/'Reports'/'Retry'/n),n
subprocess.run([sys.executable,'-X','utf8','-B',str(qa/'repeat178.py'),'--check'],check=True,stdout=subprocess.DEVNULL)
subprocess.run([sys.executable,'-X','utf8','-B',str(qa/'survey178.py')],check=True,stdout=subprocess.DEVNULL)
print('Verified GPU and route replay summaries against the packaged sources.')
