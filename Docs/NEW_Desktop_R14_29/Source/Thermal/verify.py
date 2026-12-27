"""Compile and exercise the actual R14.29 thermal integrator with Tuanjie's Roslyn and .NET 6."""
from pathlib import Path
from tempfile import TemporaryDirectory
import sys, subprocess, json, os
here=Path(__file__).resolve().parent
editor=Path(sys.argv[1]).resolve()
source=Path(sys.argv[2]).resolve() if len(sys.argv)>2 else here/'R169Thermal.cs.txt'
law=source.read_text('utf-8-sig').split('// BEGIN MODEL',1)[1].split('// END MODEL',1)[0]
code=(here/'Test.cs.txt').read_text('utf8').replace('/*ACTUAL_CODE*/',law)
runtime=editor/'NetCoreRuntime'
net=next((runtime/'shared/Microsoft.NETCore.App').glob('6.0.*'))
with TemporaryDirectory() as folder:
    wd=Path(folder)
    (wd/'Test.cs').write_text(code,encoding='utf8')
    dll=wd/'Test.dll'
    dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':net.name}}}),encoding='ascii')
    refs=['-reference:'+str(net/('System.'+s+'.dll')) for s in ['Private.CoreLib','Runtime','Console','Collections']]
    subprocess.run([runtime/'dotnet.exe',editor/'DotNetSdkRoslyn/csc.dll','-noconfig','-nostdlib','-nologo','-out:'+str(dll),*refs,wd/'Test.cs'],cwd=wd,check=True)
    proc=subprocess.run([runtime/'dotnet.exe',dll],cwd=wd,capture_output=True)
    print(proc.stderr.decode().strip())
    proc.check_returncode()
    text=proc.stdout.decode().replace('\r','')
    assert len(text.splitlines())==6721
    if '--export' in sys.argv:
        (here/'Controlled.csv').write_bytes(text.encode())
        (here/'Checks.txt').write_bytes((proc.stderr.decode().strip()+'\n').encode())
    else:
        assert text==(here/'Controlled.csv').read_text('utf8')
