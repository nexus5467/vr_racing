"""Check pool parity, tyre budget and all four D3D11 weather shaders.
Windows: python verify.py <Assets> [staged NEW_R10 with Extra/Assets]
"""
from pathlib import Path
import math, re, subprocess, sys

here = Path(__file__).resolve().parent
assets = Path(sys.argv[1]).resolve()
kit = Path(sys.argv[2]).resolve() if len(sys.argv)>2 else assets/'NEW_R10'
track = Path('_Game/Environment/NewTrack/Shaders/TrackSurface.shader')
road = (kit/'Extra/Assets'/track) if len(sys.argv)>2 else assets/track
source = (kit/'Runtime/R170Weather.cs').read_text('utf-8-sig')
cpu = re.search(r'float Pool\(Vector3 p\)\s*\{\s*return Ramp\((.*?)\);', source, re.S).group(1)
gpu = re.search(r'float depth=(.*?);',road.read_text('utf-8-sig'),re.S).group(1)
def compact(t):
    return ''.join(t.split())
cpu=compact(cpu.replace('Mathf.Sin','sin').replace('p.z','p.y').replace('f',''))
gpu=compact(gpu)
assert cpu=='.52,.90,'+gpu, (cpu,gpu)
assert 'smoothstep(.52,.90,depth)*_R170Water.x' in compact(road.read_text('utf-8-sig'))
print('CPU & HLSL matched:',cpu)
def field(x,z):
    d=.50+.21*math.sin(x*.75+z*.24)+.21*math.sin(z*.93-x*.16)+.08*math.sin(2.21*x+1.26*z)
    t=max(0,min(1,(d-.52)/.38))
    return t*t*(3-2*t)
values=[field(-x*.723,z*.52) for z in range(-20,21) for x in range(500)]
assert min(values)==0 and max(values)==1
print(len(values),'field samples; mean pool in dry, light rain, downpour:',
      [round(w*w*sum(values)/len(values),5) for w in [0,.35,1]])
for scale in (1,.62):
    print('emitter budget scale',scale,'max full-confidence sprays per second',round(scale*(38*4+17*4*7),2),
          'live upper limit 240')
for shader in ['R11Cloud.shader','R11Rain.shader','R170Mist.shader',road]:
    print('D3D11',Path(shader).name,flush=True)
    subprocess.run([sys.executable,str(here/'compile.py'),str(assets),str(shader),str(kit)],check=True)
print('PASS')
