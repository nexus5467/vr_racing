"""D3D11 checks. Run python check_shaders.py /path/to/Project/Assets [staging_root]"""
from pathlib import Path
import sys, subprocess
assert len(sys.argv) in (2,3)
total=0
for name,count in [('R10Enamel',16),('R147Finish',12),('R156Glass',4),('R13Screen',4),('R08Windscreen',4)]:
 cmd=[sys.executable,'-B',str(Path(__file__).with_name('compile.py')),sys.argv[1],name+'.shader',*sys.argv[2:]]
 ans=subprocess.run(cmd,stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
 text=ans.stdout.decode(errors='replace')
 if ans.returncode or len(text.splitlines())!=count or 'warning' in text.lower():
  print(text)
  raise SystemExit(name+' failed')
 print(name,count,'stages passed')
 total+=count
print(total,'D3D11 stages including stereo instancing, normal maps, rally livery, depth.')
