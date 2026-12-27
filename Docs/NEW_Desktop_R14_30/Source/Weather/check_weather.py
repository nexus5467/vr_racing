"""NEW R14.30 offline checks. python check_weather.py Assets/NEW_R10 [staged-kit]"""
import itertools
import math
import re
import struct
import sys
from pathlib import Path

if not __debug__:
    raise SystemExit("Run without -O so checks remain enabled.")
if len(sys.argv) not in (2, 3):
    raise SystemExit(__doc__)
assets = Path(sys.argv[1])
runtime = Path(sys.argv[-1]) / "Runtime"

def source(name):
    return (runtime / (name + ".cs")).read_text(encoding="utf-8-sig")

def contains(name, *terms):
    text = "".join(source(name).split())
    for term in terms:
        assert term in text, (name, term)

weather = source("R170Weather")
slots = re.search(r"evacuation=\{([^}]+)\}", weather).group(1)
pump = [float(v.strip().rstrip("f")) for v in slots.split(",")]
assert len(pump) == 12 and min(pump) > 0
# Bind numerical checks below to the implementation. Update the reference
# model deliberately if a future tuning pass changes these expressions.
contains("R170Weather", "Puddle=Wet*Wet", "Puddle*Pool(pos)", "if(t>=131||t<=8)return0",
         "Ramp(4565,4599,-p.x)", "if(stage>=6)return0", "if(save&&!R164Race.Isolated)",
         "evacuation[slot]*(i>=2?.965f:1)", "Ramp(13,49,speed/pump)*water",
         "Mathf.Min(soft?.265f:.37f,.173f*damp+.178f*lift)",
         "Mathf.Min(soft?.33f:.43f,.225f*damp+.19f*lift)",
         "(.60f*Wet+.47f*water)*Ramp(1,35,speed)*pump*Ramp(0,.42f,load)",
         "dt*(storm>film?.045f:.017f)", "dt*(soft?9:15)")
contains("R169Thermal", "R170Weather.Contact(i,Slot,p.Point,speed,p.Load,soft,dt)",
         "c.maxTorque*p.Fade*(.24f+.76f*drive)", "s.stiffness*=p.Grip*lateral",
         "f.stiffness*=p.Grip*drive", "R170Weather.ResetWheel(i)")
contains("R164Race", "12*3*8*3*3*4", "+R170Weather.Mode*(12*3*8*3*3)",
         "if(Started&&!Finished)Practising=true", "HoldWeather(hold,select,holdDt)")
contains("R164Convoy", "R170Weather.Risk(", "11-2.2f*risk", "acceleration*(1-.14f*risk)")
contains("R165Duel", "reserve+=a.weatherRisk*", "a.weatherRisk>.5f?early:LateBrake")
contains("R167Draft", "R170Weather.AiYields++", "AbortTow(w)")

def ramp(a, b, x):
    t = max(0, min(1, (x-a)/(b-a)))
    return t*t*(3-2*t)

def patch(slot, wheel, speed, pool, load, soft, wet):
    p = pump[slot] * (.965 if wheel >= 2 else 1)
    water = wet*wet*pool
    lift = ramp(13, 49, speed/p)*water*max(.75, min(1.16, 1.18-.18*load))
    damp = wet*ramp(0, 4, speed)/p
    side = 1-min(.265 if soft else .37, .173*damp+.178*lift)
    drive = 1-min(.33 if soft else .43, .225*damp+.19*lift)
    spray = min(1, (.60*wet+.47*water)*ramp(1, 35, speed)*p*ramp(0, .42, load))
    return side, drive, .24+.76*drive, spray

checks = 0
cases = itertools.product(range(12), range(4), (0,.01,1,4,13,20,27.78,34,50,70,100),
                          (0,.25,.5,.75,1), (.01,.2,.6,1,1.7,2.3), (False, True))
for case in cases:
    dry, light, heavy = [patch(*case, f) for f in (0, .35, 1)]
    assert dry == (1, 1, 1, 0)
    assert all(dry[i] >= light[i] >= heavy[i] for i in range(3))
    assert 0 <= light[3] <= heavy[3] <= 1
    assert heavy[0] >= .63 and heavy[1] >= .57
    if case[-1]:
        assert heavy[0] >= .735-1e-6 and heavy[1] >= .67-1e-6
    if case[2] >= 4:
        assert all(dry[i] > light[i] > heavy[i] for i in range(3))
    checks += 1
print("Steady wheel cases:", checks)
for f in (0, .35, 1):
    rows = [patch(i, w, 100/3.6, 1, 1, True, f) for i in range(12) for w in range(4)]
    print("Film", f, "at 100 km/h, deepest pool, comfort, side/drive/brake cap/spray",
          [(round(min(col),3), round(max(col),3)) for col in zip(*rows)])

# All four weather modes, three contact levels, three grid sizes,
# twelve cars, three difficulties and seven splits plus overall.
dims = [range(n) for n in (4,3,3,12,3,8)]
keys = [((c*3+j)*12*3+k*3+q)*8+l+w*2592 for w,c,j,k,q,l in itertools.product(*dims)]
assert keys[:2592] == list(range(2592)) and sorted(keys) == list(range(10368))
print("Disjoint records:", len(set(keys)), "with original dry range 0..2591")

def forecast(t):
    if t <= 8 or t >= 131:
        return 0
    return .35*ramp(8,25,t)+.65*ramp(39,65,t)-.65*ramp(86,107,t)-.35*ramp(115,131,t)

for fps in (15,30,60,90,120,144):
    rain = wet = 0
    dt = 1/fps
    for i in range(164*fps+1):
        t = i*dt
        rain += max(-dt*.29, min(dt*.29, forecast(t)-rain))
        wet += max(-dt*.017, min(dt*.045, rain-wet))
        if i == 25*fps:
            assert abs(rain-.35)<1e-6
        if i == 70*fps:
            assert rain == wet == 1
        if i == 131*fps:
            assert rain == 0 and .23 < wet < .28
        if i >= 150*fps:
            assert rain == wet == 0
print("Forecast and delayed drying: PASS at 15/30/60/90/120/144 Hz")

track = (assets / "Resources/R164Line.bytes").read_bytes()
assert struct.unpack_from("<I", track)[0] == 0x34363152
def x_at(metres):
    return struct.unpack_from("<f", track, 4+(metres//2)*20)[0]
def cover(metres):
    return ramp(4565, 4599, -x_at(metres))
assert all(cover(s) == 0 for s in range(10694,13298,2))
assert all(cover(s) == 1 for s in range(13840,18060,2))
fade = [s for s in range(13296,14000,2) if 0 < cover(s) < 1]
assert len(fade) >= 15
print("Canopy blend, route metres:", min(fade), "to", max(fade))
print("PASS: offline reference model and source checks. No engine braking or frame timings.")
