"""Run R14.28's pure steering law with the C# compiler supplied by the editor."""
from pathlib import Path
import json, os, subprocess, sys
from tempfile import TemporaryDirectory
here = Path(__file__).resolve().parent
editor = Path(sys.argv[1]).resolve()
src = Path(sys.argv[2]).resolve() if len(sys.argv)>2 else here/'R168Drift.cs.txt'
text=src.read_text('utf-8-sig')
section=text.split('// BEGIN motion',1)[1].split('// END motion',1)[0]
test=(here/'Test.cs.txt').read_text('utf8').replace('/*MotionLaw*/',section)
runtime=editor/'NetCoreRuntime'
net=next((runtime/'shared/Microsoft.NETCore.App').glob('6.0.*'))
with TemporaryDirectory() as wd:
    work=Path(wd)
    code=work/'Test.cs'
    code.write_text(test,encoding='utf8')
    dll=work/'Test.dll'
    dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {
        'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':net.name}}}),encoding='ascii')
    refs=['-reference:'+str(net/('System.'+s+'.dll')) for s in ['Private.CoreLib','Runtime','Console','Collections']]
    subprocess.run([runtime/'dotnet.exe',editor/'DotNetSdkRoslyn/csc.dll','-noconfig','-nostdlib','-nologo',
        '-out:'+str(dll),*refs,code],cwd=work,check=True)
    subprocess.run([runtime/'dotnet.exe',dll],cwd=work,check=True)
