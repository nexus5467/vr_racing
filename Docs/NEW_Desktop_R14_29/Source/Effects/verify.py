"""Run the actual friction synthesis, connection and quad-generation code on a controlled path."""
from pathlib import Path
from tempfile import TemporaryDirectory
import sys,subprocess,json
here=Path(__file__).resolve().parent
editor=Path(sys.argv[1]).resolve()
source=Path(sys.argv[2]).resolve() if len(sys.argv)>2 else here/'R169Effects.cs.txt'
s=source.read_text('utf-8-sig')
def piece(a,b):return s[s.index(a):s.index(b,s.index(a))]
code=(here/'Test.cs.txt').read_text('utf8').replace('/*ACTUAL_CODE*/','\n'.join([
 piece('[StructLayout','// The geometry'),piece('struct WheelTrace','readonly WheelTrace'),
 piece('uint random=','void OnEnable()'),piece('internal static float[] Friction','void Sound('),
 piece('static V Strip','void ResetEffects()')]))
runtime=editor/'NetCoreRuntime'
net=next((runtime/'shared/Microsoft.NETCore.App').glob('6.0.*'))
with TemporaryDirectory() as folder:
 wd=Path(folder)
 (wd/'Test.cs').write_text(code,encoding='utf8')
 dll=wd/'Test.dll'
 dll.with_suffix('.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':net.name}}}),encoding='ascii')
 refs=['-reference:'+str(net/('System.'+s+'.dll')) for s in ['Private.CoreLib','Runtime','Console','Collections']]
 subprocess.run([runtime/'dotnet.exe',editor/'DotNetSdkRoslyn/csc.dll','-noconfig','-nostdlib','-nologo','-out:'+str(dll),*refs,wd/'Test.cs'],cwd=wd,check=True)
 subprocess.run([runtime/'dotnet.exe',dll],cwd=wd,check=True)
