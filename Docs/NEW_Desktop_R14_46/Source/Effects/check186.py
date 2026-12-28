"""Only requires the standard library and base game assets. No application or device is opened."""
from pathlib import Path
import math,sys,wave,json,re
base=Path(sys.argv[1]);root=Path(__file__).resolve().parent.parent
dst=base
old=Path(sys.argv[2]) if len(sys.argv)>2 else base
f=base/'_Import/Leviathan/MoonHarvest_Leviathan.fbx'
models={i.decode('ascii') for i in re.findall(rb'([a-zA-Z0-9_.: -]+)\x00\x01Model',f.read_bytes())}
targets=['shld_tent_L','shld_tent_R','joint2_L','joint2_R','tail3','tail5','Eyes_small_low','Eyes_big_low']
assert set(targets)<=models
def data(path):
 return [(p/'NEW_R10'/path).read_text(encoding='utf8') for p in (old,dst)]
a,b=data('Runtime/R145Calls.cs')
assert [l for l in a.splitlines() if 'if(Window(' in l]==[l for l in b.splitlines() if 'if(Window(' in l]
assert a.count('Place(')==b.count('Place(')==4 and a.count('if(Window(')==5
a,b=data('Runtime/R11Companion.cs')
assert a[a.index('        public float CabinMix'):]==b[b.index('        public float CabinMix'):]
a,b=data('Resources/R145Abyss.shader')
assert a.count('SAMPLE_TEXTURE2D(')==b.count('SAMPLE_TEXTURE2D(')==4
assert a.count('HLSLPROGRAM')==b.count('HLSLPROGRAM')==1
def ease(x):
 x=max(0,min(x,1))
 return x*x*(3-2*x)
test={}
for name,pitch in [('Reef',1.013),('Answer',.97),('Arc',.99),('Trench',.981),('Wake',1.02)]:
 wake=name=='Wake';trench=name=='Trench'
 with wave.open(str(base/'NEW_R10'/'Resources'/('R145'+name+'.wav')),'rb') as f:
  assert f.getnchannels()==1 and f.getframerate()==48000
  seconds=f.getnframes()/f.getframerate()
 p=pitch*(1 if wake else (.967 if trench else .981))
 metrics=[]
 for hz in (8,20,60,72,90,120,144):
  for rate in (-.026,0,.026):
   age=out=0;dt=1/hz;left=seconds/p
   gains=[];envs=[]
   while left>dt:
    age+=dt
    fall=0 if wake else ease((age-.12)/(1.24-.12))*(.023 if trench else .013)
    breath=0 if wake else math.sin(age*(2.16 if trench else 2.57))
    shift=1+rate-fall+.003*breath;left-=dt*shift
    env=ease(age/(.23 if wake else (.49 if trench else .35)))*ease(left/(.34 if wake else .53))*(1 if wake else .956+.044*breath)
    new=min(env,out+min(.077,dt*1.55))
    assert 0<=new<=1.000001 and 0<=env<=1.000001 and new-out<=.0770001
    gains.append(new-out);envs.append(env);out=new
   metrics.append((max(gains),max(envs),age))
 test[name]=dict(wav_seconds=seconds,nominal_pitch=round(p,5),max_positive_gain_step=round(max(x[0] for x in metrics),6),peak_envelope=round(max(x[1] for x in metrics),6))
ang=[]
for k in range(4096):
 phase=math.tau*k/4096
 a=.83*math.sin(phase)+.22*math.sin(2*phase-.56)
 ang.append(abs(a)+abs(.09*math.sin(phase-.38)))
assert max(ang)<=1.14
print(json.dumps(dict(bones_and_meshes=targets,shoulder_peak_bound_deg=round(max(ang),4),sample_count=4,voices=3,cases=105,shapes=test),indent=2))
