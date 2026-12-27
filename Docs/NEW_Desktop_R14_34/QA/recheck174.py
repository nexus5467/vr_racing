from pathlib import Path
import sys,shutil,hashlib,subprocess,tempfile
here=Path(__file__).resolve().parent
base=here.parent if here.name=='QA' else here.parents[1]/'VR_Art/R14_34_NEW'
qa=base/'QA'
def sha(p):return hashlib.sha256(p.read_bytes()).digest()
with tempfile.TemporaryDirectory(dir=here) as td:
 wd=Path(td)
 for path in qa.glob('Screen174*.txt'):shutil.copyfile(path,(wd/path.name).with_suffix('.log'))
 for path in qa.glob('Screen174*_clock.csv'):shutil.copyfile(path,wd/path.name)
 for t in ('New','Old'):
  for n in (425,840):
   name=f'Screen174{t}QHDNightNative_View{n}.png'
   shutil.copyfile(qa/name if n==425 else base/'Frames'/(t+'Grid.png'),wd/name)
 def run(program,*args):subprocess.run([sys.executable,'-B','-X','utf8',str(base/'Source'/program),*args],check=True,cwd=wd,stdout=subprocess.DEVNULL)
 run('LOD/perf174.py')
 run('Stream/frames174.py','--inputs',str(qa/'Raw174'))
 for n in ['GPU174.csv','Bridge174.csv','Changes174.csv','Marks174.csv','Events174.csv','Slow174.csv']:
  assert sha(wd/n)==sha(base/'Reports'/n),n
print('Verified GPU and route replay summaries against the packaged sources.')
