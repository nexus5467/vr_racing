"""Compile the NEW R14.27 damage shaders outside the editor on Windows."""
from pathlib import Path
import subprocess, sys

assert len(sys.argv)==2, 'python check_shaders.py path/to/project/Assets'
tool=Path(__file__).with_name('compile.py')
total=0
for name in ('R10Enamel','R10Hardware','R11Lens','R152Front','R152Tail',
             'R153LampBacking','R155Aero','R162Rival'):
    res=subprocess.run([sys.executable,str(tool),sys.argv[1],name+'.shader'],
                       stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    output=res.stdout.decode(errors='replace').strip()
    lines=output.splitlines()
    expected=16 if name=='R10Enamel' else 4
    if res.returncode or len(lines)!=expected or 'warning' in output.lower():
        print(output)
        raise SystemExit('Check failed: '+name)
    print(name,expected,'stages')
    total+=len(lines)
print(total,'D3D11 stages passed, stereo instancing on and off.')
