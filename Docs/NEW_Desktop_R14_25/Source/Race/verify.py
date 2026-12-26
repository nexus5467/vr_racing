"""Run this R164Race logic snapshot without starting the editor. Python 3.9+."""
from pathlib import Path
from tempfile import TemporaryDirectory
import json, subprocess, sys
here=Path(__file__).resolve().parent
editor=Path(sys.argv[1]).resolve()
runtime=editor/'NetCoreRuntime'
net=next((runtime/'shared/Microsoft.NETCore.App').glob('6.0.*'))
with TemporaryDirectory() as temp:
    dll=Path(temp)/'RaceTest.dll'
    dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{
        'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':net.name}}}),encoding='ascii')
    refs=['-reference:'+str(net/('System.'+s+'.dll')) for s in ['Private.CoreLib','Runtime','Console','Collections']]
    subprocess.run([runtime/'dotnet.exe',editor/'DotNetSdkRoslyn/csc.dll','-noconfig','-nostdlib','-nologo',
                    '-define:UNITY_EDITOR','-out:'+str(dll),*refs,here/'Test.cs.txt',here/'R164Race.cs.txt',
                    here/'R165StartGate.cs.txt',here/'R164RaceCues.cs.txt'],check=True)
    for args in (['-r160probe'],['-batchmode'],[]):
        print(args[0] if args else 'normal',flush=True)
        subprocess.run([runtime/'dotnet.exe',dll,*args],check=True)
