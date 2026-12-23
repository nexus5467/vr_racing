"""NEW R14.8. Procedurally synthesised boarding cues. No sample inputs.
python synthesize.py <output folder>
"""
from pathlib import Path
import sys
import numpy as np
from scipy.signal import butter,sosfilt,fftconvolve
from scipy.io import wavfile
from scipy.interpolate import PchipInterpolator

F=48000
rng=np.random.default_rng(148662)
out=Path(sys.argv[1]) if len(sys.argv)>1 else Path('.')
out.mkdir(parents=True,exist_ok=True)
def osc(p):return np.sin(2*np.pi*p)
def begin(d):
    global t,m,dur
    dur=d;t=np.arange(round(F*d))/F;m=np.zeros(len(t))
def flt(x,lo,hi):return sosfilt(butter(3,[lo,hi],fs=F,btype='bandpass',output='sos'),x)
def noise(lo,hi):
    a=flt(rng.standard_normal(len(t)),lo,hi)
    return a/np.std(a)
def bend(p):return PchipInterpolator(*np.array(p).T)(t)
def rise(x):return np.sin(.5*np.pi*np.clip(x,0,1))**2
def gate(s,a,r,e):return rise((t-s)/(a-s))*rise((e-t)/(e-r))
def impulse(at,weight,base,decay,hardness=.5):
    # Sheet metal/castings: non-integer modal ratios and a short strike.
    u=np.maximum(t-at,0)
    lead=rise(u/.00044)
    for k,(ratio,a) in enumerate([(1.,.85),(1.52,.48),(2.76,.40),(4.43,.31),(6.71,.24),(9.43,.15)]):
        if base*ratio>14000:continue
        freq=ratio*base*(1+rng.uniform(-.02,.02))
        m[:]+=weight*a*(1 if k<2 else hardness)*lead*osc(freq*u+rng.random())*np.exp(-u*(1+.39*k)/decay)
    m[:]+=weight*(.157+.266*hardness)*lead*noise(840,9400)*np.exp(-u/.0048)
def hit(at,weight,a,b,d,att=.0008):
    x=np.maximum(t-at,0)
    m[:]+=weight*rise(x/att)*noise(a,b)*np.exp(-x/d)
def gear(at,top,off,level,freq):
    p=np.cumsum(freq*(.46+.64*rise((t-at)/.055)-.49*rise((t-top)/(off-top))))/F
    color=osc(p)+.47*osc(2*p+.018*noise(22,68))+.28*osc(5*p+.12)+.22*noise(780,1780)
    m[:]+=level*gate(at,at+.019,top,off)*color*(.83+.17*osc(.19*p))
def store(name,peak=.71,room=.045):
    b=flt(m,36,12600)
    # Light early reflections. The cockpit cues use a smaller space.
    ir=noise(140,6800)*np.exp(-t*27)*rise((t-.005)/.014)
    ir=ir[:int(.27*F)]/np.linalg.norm(ir)
    y=b+room*fftconvolve(b,ir)[:len(t)]
    for at,g in [(.011,.102),(.024,.073),(.047,.043)]:
        i=round(F*at);y[i:]+=b[:-i]*g*room/.045
    y*=rise(t/.002)*rise((dur-t)/.043)
    y=np.tanh(y*1.85/abs(y).max())
    z=np.rint(y*(32766*peak/abs(y).max())).astype('<i2')
    assert z[0]==z[-1]==0
    wavfile.write(out/('R148'+name+'.wav'),F,z)
    print(name,dur,'s peak %.2f RMS %.2f dBFS'%(20*np.log10(peak),10*np.log10(np.mean((z/32768.)**2))))

begin(.41)
impulse(.012,.40,624,.012);gear(.015,.098,.139,.103,326)
impulse(.114,.84,191,.024);impulse(.123,.55,691,.017)
impulse(.165,.27,1166,.012);impulse(.219,.58,218,.025);hit(.221,.17,340,1750,.026)
store('Unlock',.65,.074)

begin(.29)
m+=gate(.003,.035,.048,.098)*.067*noise(390,1470)
impulse(.041,.32,258,.022);impulse(.089,.63,405,.016);hit(.096,.22,520,3400,.018)
impulse(.128,.97,178,.031);impulse(.145,.5,823,.016);impulse(.203,.21,514,.018)
store('Handle',.61,.082)

begin(.70)
impulse(.012,.87,133,.037);impulse(.038,.48,621,.019)
hit(.028,.30,150,570,.062);hit(.045,.12,540,2360,.071)
m+=gate(.022,.092,.201,.58)*(.159*noise(66,205)+.061*noise(332,1217))
m+=.036*gate(.11,.15,.25,.421)*osc(np.cumsum(225+64*osc(2*t)+5*noise(8,48))/F)
impulse(.427,.25,275,.025);impulse(.53,.30,128,.042)
store('Open',.64,.077)

begin(.64)
m+=gate(.004,.092,.101,.126)*(.29*noise(63,225)+.063*noise(620,1940))
impulse(.106,.48,659,.017)
impulse(.112,1.37,84,.063,.22)
impulse(.121,.8,167,.048,.27)
u=np.maximum(0,t-.107)
m+=rise(u/.004)*np.exp(-u/.088)*osc(52*u+1.51*(1-np.exp(-29*u)))*1.39
hit(.112,.56,90,367,.081);hit(.127,.23,489,1770,.049)
impulse(.149,.36,903,.017)
impulse(.18,.62,121,.045,.32);impulse(.212,.21,373,.015)
impulse(.233,.21,1434,.069,.21)
store('Close',.82,.024)

begin(.86)
m+=gate(.009,.07,.331,.411)*(.085*noise(410,1460)+.051*noise(1850,5330))*(.83+.17*osc(21*t))
for j in range(10):impulse(.055+.025*j+.001*j*j,.051,388,.008)
impulse(.406,.14,846,.02)
impulse(.471,.53,538,.013);impulse(.482,.83,966,.017)
impulse(.495,.56,272,.023);impulse(.512,.4,1580,.013)
impulse(.554,.24,366,.021)
hit(.55,.065,685,2590,.043)
store('Belt',.67,.018)

begin(.84)
gear(.008,.312,.377,.091,231);gear(.389,.685,.764,.068,204)
impulse(.021,.12,650,.014);impulse(.38,.16,286,.016);impulse(.733,.16,312,.022)
store('Sweep',.44,.021)

begin(.36)
impulse(.01,.42,554,.015);impulse(.024,.54,253,.027)
hit(.037,.062,696,3750,.051)
impulse(.084,.15,86,.037,.23)
m+=.028*gate(.035,.071,.11,.265)*noise(1650,4460)
store('Radio',.49,.015)

for k in range(3):
    begin(.34)
    impulse(.013,.64,122+9*k,.034,.19)
    hit(.017,.37,115,389,.028)
    hit(.033,.14,710,2820,.028)
    hit(.086+k*.006,.19,99,553,.038,.008)
    hit(.088,.113,430,1900,.035,.012)
    m+=gate(.094,.117,.14,.21)*.049*noise(830,2900)
    store('Step'+str(k+1),.53,.13)

begin(1.2)
impulse(.019,.34,353,.022);impulse(.112,.43,185,.021)
impulse(.164,.29,336,.015)
hit(.127,.084,402,953,.036)
m+=.06*gate(.087,.24,.5,1.1)*osc(np.cumsum(80+128*rise((t-.093)/.282))/F)
for mark,f,gain in [(.223,392,.18),(.417,587.33,.13)]:
    u=np.maximum(0,t-mark)
    m+=rise(u/.049)*np.exp(-u/.218)*gain*(osc(f*u)+.18*osc(2.005*f*u))
store('Electric',.53,.016)

for name,cyl,settle,flare,delay in [('Twelve',12,752,1730,.49),('Eight',8,668,1490,.55),('Four',4,889,1880,.47),('Six',6,789,1710,.51)]:
    begin(1.62)
    impulse(.011,.53,344,.016);impulse(.068,.46,168,.024);hit(.069,.17,531,2402,.038)
    gear(.081,delay-.017,delay+.061,.111,368+6*cyl)
    # Compression strokes give way to combustion harmonics and a decaying flare.
    rpm=bend([(0,0),(.083,80),(.13,170),(.34,218),(delay,261),(delay+.105,1070),
              (delay+.262,flare),(1.105,settle+166),(1.34,settle),(1.62,settle+12)])
    crank=np.cumsum(rpm*(1+.009*noise(2,21))/60)/F
    cycle=crank*cyl*.5
    stroke=(.5+.5*osc(cycle))**1.8
    m+=gate(.081,.129,delay,delay+.06)*stroke*(.39*noise(72,215)+.11*noise(550,1480))
    hit(delay,.34,37,187,.101,.019)
    snap=gate(delay-.012,delay+.069,delay+.235,1.567)
    body=osc(cycle)+.54*osc(2*cycle+.11)+.4*osc(crank*2+.12)+.24*osc(3*cycle)
    body+=.12*osc(4*cycle+.07)+.09*osc(6*cycle+.31)
    throat=.29*noise(59,267)+.132*noise(263,1180)+.057*noise(1300,2140)
    m+=snap*(.53*body+throat*(.57+.63*stroke))*(.71+.29*rise((1.267-t)/.38))
    impulse(delay+.047,.39,213,.027,.44)
    store(name,.76,.025)
