"""Use the project's Roslyn and .NET runtime to exercise the actual traffic component, no editor launch."""
from pathlib import Path
from tempfile import TemporaryDirectory
import json
import subprocess
import sys

here = Path(__file__).resolve().parent
editor = Path(sys.argv[1]).resolve()
src = Path(sys.argv[2]).resolve() if len(sys.argv)>2 else here/'R168Pack.cs.txt'
runtime = editor/'NetCoreRuntime'
net = next((runtime/'shared/Microsoft.NETCore.App').glob('6.0.*'))
with TemporaryDirectory() as temp:
    dll = Path(temp)/'Test.dll'
    dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions': {
        'tfm': 'net6.0', 'framework': {'name': 'Microsoft.NETCore.App', 'version': net.name}}}), encoding='ascii')
    refs = ['-reference:'+str(net/('System.'+s+'.dll')) for s in ['Private.CoreLib','Runtime','Console','Collections']]
    subprocess.run([runtime/'dotnet.exe', editor/'DotNetSdkRoslyn/csc.dll', '-noconfig', '-nostdlib', '-nologo',
                    '-out:'+str(dll), *refs, here/'Test.cs.txt', src], check=True)
    subprocess.run([runtime/'dotnet.exe', dll], check=True)
