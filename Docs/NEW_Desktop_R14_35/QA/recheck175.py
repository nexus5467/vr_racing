from pathlib import Path
import sys,shutil,hashlib,subprocess,tempfile
here=Path(__file__).resolve().parent
base=here.parent if here.name=='QA' else here.parents[1]/'VR_Art/R14_35_NEW'
qa=base/'QA'
def sha(p):return hashlib.sha256(p.read_bytes()).digest()
with tempfile.TemporaryDirectory(dir=here) as td:
 wd=Path(td)
 for path in qa.glob('Screen175*.txt'):shutil.copyfile(path,(wd/path.name).with_suffix('.log'))
 for path in qa.glob('Screen175*_clock.csv'):shutil.copyfile(path,wd/path.name)
 for t in ('New','Old'):
  for n in (425,840):
   name=f'Screen175{t}QHDNightNative_View{n}.png'
   shutil.copyfile(qa/name if n==425 else base/'Frames'/(t+'Grid.png'),wd/name)
 def run(program,*args):subprocess.run([sys.executable,'-B','-X','utf8',str(base/'Source'/program),*args],check=True,cwd=wd,stdout=subprocess.DEVNULL)
 run('Studio/perf175.py')
 run('Stream/frames175.py','--inputs',str(qa/'Raw175'))
 for n in ['GPU175.csv','Bridge175.csv','Changes175.csv','Marks175.csv','Events175.csv','Slow175.csv','Mirrors175.csv']:
  assert sha(wd/n)==sha(base/'Reports'/n),n
subprocess.run([sys.executable,'-X','utf8','-B',str(qa/'repeat175.py')],check=True,stdout=subprocess.DEVNULL)
print('Verified GPU and route replay summaries against the packaged sources.')
