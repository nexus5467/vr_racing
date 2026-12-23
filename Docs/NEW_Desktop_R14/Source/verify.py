"""Regenerate the R14 geometry in a temporary directory, then compare with the shipped payloads."""
from pathlib import Path
import tempfile,shutil,subprocess,sys
def run(cwd,*args):
 subprocess.run([sys.executable,'-X','utf8',*map(str,args)],cwd=cwd,check=True,stdout=subprocess.DEVNULL)
def main():
 old,new=[Path(arg).resolve() for arg in sys.argv[1:]]
 with tempfile.TemporaryDirectory(prefix='R14-') as tmp:
  work=Path(tmp)/'source'
  shutil.copytree(Path(__file__).resolve().parent,work,ignore=shutil.ignore_patterns('*.blend','__pycache__'))
  shutil.copyfile(old/'R10Kit.bytes',work/'R13Kit.bytes')
  run(work,'refine.py')
  run(work,'district.py',old/'R10Places.bytes',work/'R10Places.bytes')
  run(work/'sidekit','bake_windows.py',new/'R13Windows.bytes',work/'sidekit/R144Sides.bytes')
  run(work/'sidekit','check_windows.py')
  if (work/'sidekit/R144Sides.bytes').read_bytes()!=(new/'R144Sides.bytes').read_bytes():raise ValueError('R144Sides')
  print('R144Sides matches')
  run(work/'cabin','bake.py')
  run(work/'cabin','backbake.py')
  if (work/'cabin/R14Rear.bytes').read_bytes()!=(new/'R14Rear.bytes').read_bytes():raise ValueError('R14Rear')
  print('R14Rear matches')
  run(work/'cabin','apply.py',old,work)
  for name in ['R10Kit','R10Places','R12Cabins','R13Field','R13Park']:
   baked=work/(('R14Kit' if name=='R10Kit' else name)+'.bytes')
   if baked.read_bytes()!=(new/(name+'.bytes')).read_bytes():raise ValueError(name)
   print(name,'matches')
if __name__=='__main__':main()
