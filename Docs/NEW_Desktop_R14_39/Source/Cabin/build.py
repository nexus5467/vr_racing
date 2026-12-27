"""R14.39 instrument delta. Input R14.38 NEW_R10 folder. Output an isolated NEW_R10 staging folder."""
from pathlib import Path
import sys
base=Path(sys.argv[1]).resolve()
out=Path(sys.argv[2]).resolve()
assert base!=out
def read(path):
 global pathName
 pathName=path
 return (base/path).read_text('utf-8-sig')
def write():
 p=out/pathName;p.parent.mkdir(exist_ok=True,parents=True)
 p.write_bytes(src.encode('utf8'))
def swap(a,b):
 global src
 assert src.count(a)==1,(pathName,a)
 src=src.replace(a,b)
def block(a,b,code):
 swap(src[src.index(a):src.index(b,src.index(a))],code)
src=read('Runtime/R10Cluster.cs')
swap('    // Authored illuminated', '''    // R14.39. One per fitted cluster. Read the calibrated mechanical linkage
    // after it has advanced, never inject display values into the drivetrain.
    internal struct R179Readout
    {
        static readonly int Signals=Shader.PropertyToID("_R179Signals");
        bool announced;
        public static float Bank(PG.CarController car)
        {
            if(R148Instruments.Testing)return R148Instruments.Needle;
            float limit=car.Engine.RPMToNextGear;
            if(limit<=car.MinRPM || limit>car.MaxRPM)limit=car.MaxRPM;
            if(car.Engine.CutOffRPM>car.MinRPM)limit=Mathf.Min(limit,car.Engine.CutOffRPM);
            return Mathf.InverseLerp(limit*.55f,limit,car.EngineRPM);
        }
        public static float Slip(Vector3 local)
        {
            // Ignore vertical travel and suppress the zero-speed singularity in reverse.
            float planar=local.x*local.x+local.z*local.z;
            return Mathf.Atan2(local.x,Mathf.Max(.1f,Mathf.Abs(local.z)))*Mathf.Rad2Deg*
                Mathf.InverseLerp(4,16,planar);
        }
        public Vector4 Apply(PG.CarController car,R13Cockpit linkage,Material face)
        {
            bool connected=linkage&&linkage.BoundTo(car);
            if(connected&&!announced)
            {
                announced=true;
                Debug.Log($"R179 instruments cabin={linkage.Variant} face={face.shader.name} linkage={linkage.ShiftStyle} maxRPM={car.MaxRPM:0} nextRPM={car.Engine.RPMToNextGear:0}");
            }
            Vector4 pedals=connected?linkage.Travel:new Vector4(
                Mathf.Clamp01(car.CurrentAcceleration),Mathf.Clamp01(car.CurrentBrake),car.InHandBrake?1:0,0);
            float sweep=R148Instruments.Needle;
            Vector4 signal=R148Instruments.Testing?new Vector4(sweep,sweep,sweep,sweep):
                new Vector4(connected&&linkage.Electric?0:Bank(car),pedals.x,pedals.y,pedals.z);
            face.SetVector(Signals,signal);
            return signal;
        }
    }

    // Authored illuminated''')
swap('        float rpm;','        float rpm;\n        R179Readout instruments;')
swap('            if(shift)shift.SetVector("_Data",value);','''            var signal=instruments.Apply(car,linkage,dial);
            if(shift){
                // The strip only consumes y. Keep the calibrated face needle independent.
                value.y=signal.x;
                shift.SetVector("_Data",value);
            }''')
write()

src=read('Runtime/R11Cabins.cs')
swap('        float tripMetres, rpm;','''        float tripMetres, rpm;
        R179Readout readout;
        static readonly int Mechanical=Shader.PropertyToID("_R179Mechanical");''')
block('            float throttle=connected?', '            instruments.SetVector(Telemetry', '''            var signals=readout.Apply(car,linkage,instruments);
            float slip=R179Readout.Slip(car.transform.InverseTransformDirection(velocity));
            float needle=connected?linkage.SpeedNeedle:velocity.magnitude*3.6f;
            float front=0,rear=0;
            // Live axle maxima from the player's simulation. No second wheel query.
            var heat=R169Thermal.Current;
            if(heat&&heat.gameObject==car.gameObject){
                var wheels=heat.Wheels;
                front=Mathf.Max(wheels[0].DiscC,wheels[1].DiscC);
                rear=Mathf.Max(wheels[2].DiscC,wheels[3].DiscC);
            }
            instruments.SetVector(Mechanical,R148Instruments.Testing ?
                new Vector4(320,888,888,1)*R148Instruments.Needle:
                new Vector4(needle,front,rear,R171ABS.Pulse));
''')
swap('                : new Vector4(throttle, brake, slip, rpm));','                : new Vector4(signals.y, signals.z, slip, rpm));')
write()

src=read('Runtime/R11Heritage.cs')
swap('        float trip;','        float trip;\n        R179Readout instruments;\n        Rigidbody chassisBody;')
swap('            car = driver;', '            car = driver;\n            chassisBody=driver.GetComponent<Rigidbody>();')
swap('            dials.Apply(R148Instruments.Level);','            instruments.Apply(car,linkage,material);\n            dials.Apply(R148Instruments.Level);')
block('            Vector3 attitude =', '        }\n\n        void OnDisable', '''            // Derive the attitude from gravity, independent of yaw and Euler wrapping.
            var up=car.transform.InverseTransformDirection(Vector3.up);
            float roll=Mathf.Atan2(up.x,up.y)*Mathf.Rad2Deg;
            float pitch=-Mathf.Asin(Mathf.Clamp(up.z,-1,1))*Mathf.Rad2Deg;
            float slip=chassisBody?R179Readout.Slip(car.transform.InverseTransformDirection(chassisBody.velocity)):
                speed<1?0:car.VelocityAngle;
            material.SetVector(Motion, new Vector4(roll,pitch,slip,
                connected?linkage.Travel.x:Mathf.Clamp01(car.CurrentAcceleration)));
''')
write()

src=read('Runtime/R177Dial.cs')
swap('        PG.CarController driver;', '        PG.CarController driver;\n        Rigidbody body;')
swap('                driver=owner.GetComponent<PG.CarController>();','                driver=owner.GetComponent<PG.CarController>();\n                if(slot==9)body=owner.GetComponent<Rigidbody>();')
block('            float rpm=R148Instruments', '            finish.SetVector(State', '''            float bank=R179Readout.Bank(driver);
            if(!R148Instruments.Testing){
                if(slot==9&&body){
                    float slip=R179Readout.Slip(driver.transform.InverseTransformDirection(body.velocity));
                    bank=Mathf.InverseLerp(3,40,Mathf.Abs(slip));
                }
                if(slot==11)bank=Mathf.InverseLerp(0,30,Vector3.Angle(driver.transform.up,Vector3.up));
            }
''')
write()
src=read('Resources/R177DialFinish.shader')
swap('Brightness, speed band','Brightness, slip / rev / inclination')
swap('     // Lamps progress from the driver\'s left to right without a flashing stage.', '''     // PG86 slip magnitude, S34 calibrated shift bank, 4x4 total inclination.
     // The three-lamp banks use the same continuous rise as the race bar.''')
swap('slot==9?float3(1,.35,.095):float3(.77,.66,.28);','''slot==9?lerp(float3(1,.53,.14),float3(1,.12,.046),indicator*.5):
                       lerp(float3(.35,.76,.38),float3(1,.37,.04),indicator*.5);''')
write()

src=read('Resources/R10Dial.shader')
swap('(value/divisor)%10','((uint)value/(uint)divisor)%10u')
swap(' Properties{',' Properties{_R179Signals("Bank, gas, brake, handbrake",Vector)=(0,0,0,0)\n ')
swap('float4 _Data,_Shift;','float4 _Data,_Shift,_R179Signals;')
swap('float f=saturate((_Data.y-.26)/.69);','float f=saturate(_Data.y);')
swap('x+.008<f?on:offColour','f>0&&x<=f?on:offColour')
swap('    return half4(lerp(colour,float3(.98,.46,.12),gear),1);','''    // 812. The gear aperture has a rev crown and separate pedal witnesses.
    float2 q=(uv-float2(.84,.828))/float2(.179,.075);
    float cell=saturate(q.x+.5)*5;
    float lens=1-smoothstep(.26,.50,length(float2(frac(cell)-.5,q.y)));
    float lit=smoothstep(.03,.15,5*_R179Signals.x-floor(cell));
    colour=lerp(colour,(cell<4?float3(1,.43,.06):float3(.29,.81,1))*(.068+.83*lit),
       lens*step(abs(q.x),.5));
    float2 feet=(uv-float2(.755,.15))/float2(.171,.10);
    float foot=feet.y>.5?_R179Signals.y:_R179Signals.z;
    float band=step(0,feet.x)*step(feet.x,1)*step(0,feet.y)*step(feet.y,1)*
        (1-smoothstep(.13,.24,abs(frac(feet.y*2)-.5)));
    colour=lerp(colour,(feet.y>.5?float3(.22,.86,.66):float3(.98,.11,.04))*
        (.09+.79*smoothstep(-.02,.02,foot-feet.x)),band);
    float3 accent=lerp(float3(.98,.46,.12),float3(1,.14,.05),smoothstep(.86,1,_R179Signals.x));
    return half4(lerp(colour,accent,gear),1);''')
swap('     float d=lineSeg(p,-.17*a,.856*a);','''     float along=dot(p,a);
     float d=lineSeg(p,-.17*a,.856*a);''')
swap('     clip(max(.034-d,.09-length(p)));','''     float r=length(p);
     float width=lerp(.046,.019,saturate(along*1.17));
     clip(max(width-d,.115-r));''')
swap('     return half4(lerp(float3(1,.155,.026),float3(.018,.008,.005),_R148Unlit),1);','''     float3 hand=lerp(float3(1,.155,.026),float3(1,.65,.31),1-smoothstep(.002,.010,d));
     float3 hub=lerp(.038.xxx,.29.xxx,saturate(.36+4*p.y));
     hub*=1-.8*smoothstep(.081,.099,r);
     return half4(lerp(r<.115?hub:hand,float3(.018,.008,.005),_R148Unlit),1);''')
write()

src=read('Resources/R11Cabins.shader')
swap('  _Telemetry(','''  _R179Signals("Bank, gas, brake, handbrake",Vector)=(0,0,0,0)
  _R179Mechanical("Pointer km/h, front and rear disc C, ABS",Vector)=(0,0,0,0)
  _Telemetry(''')
swap('   float4 _Telemetry,','   float4 _R179Mechanical,_R179Signals;\n   float4 _Telemetry,')
swap('((int)value/divisor)%10','((uint)value/(uint)divisor)%10u')
swap('    float tick=abs(frac(sweep*40+.5)-.5);','''    bool fastback=_CabinStyle==0;
    bool pocket=_CabinStyle==5;
    bool targa=_CabinStyle==8;
    float tick=abs(frac(sweep*(pocket?32:40)+.5)-.5);''')
swap('    float ring=smoothstep(.86,.91,r)*(1-smoothstep(.93,.97,r));','''    float ring=smoothstep(.86,.91,r)*(1-smoothstep(.93,.97,r));
    float arc=step(0,sweep)*step(sweep,1);
    float inner=1-smoothstep(.006,.026,abs(r-.586));
    float live=rev||pocket?_R179Signals.x:saturate(value);
    float band=smoothstep(.61,.64,r)*(1-smoothstep(.694,.724,r))*arc;
    float fill=1-smoothstep(live-.007,live+.007,sweep);''')
swap('    float high=rev?step(.87,sweep):0;','''    if(fastback){
        // Two brass chapter rings with long enamel batons over a dark well.
        dial+=tint*(.151*inner+.066*band+.31*major*band);
        dial*=.55+.45*smoothstep(.22,.81,r);
    }else if(targa){
        // Mint edge scale, ivory centre, two red registration marks.
        dial+=tint*(.034+.33*band*fill+.087*inner);
        dial+=float3(.68,.11,.04)*band*step(.95,sweep);
    }else{
        // On the Pocket speedometer the inner arc belongs to the engine.
        float3 accent=lerp(tint,float3(.98,.12,.025),smoothstep(.79,.93,sweep));
        dial+=accent*band*(.082+.72*fill);
    }
    float high=rev?step(.87,sweep):0;''')
swap('    float needle=1-smoothstep(.018,.033,segment(p,-.15*hand,.69*hand));','''    float along=dot(p,hand);
    float edge=segment(p,-.19*hand,.756*hand);
    float width=lerp(.043,.016,saturate((along+.11)*1.14));
    float feather=clamp(.33*length(fwidth(p)),.009,.055);
    float needle=1-smoothstep(width-feather,width+feather,edge);''')
swap('    float hub=1-smoothstep(.041,.076,r);','    float hub=1-smoothstep(.076,.102,r);')
swap('    dial=lerp(dial,tint*.86,reading);','''    float window=max(abs(uv.x-.5)-.218,abs(uv.y-.2725)-.083);
    dial=lerp(dial,float3(.002,.004,.005),1-smoothstep(0,.016,window));
    dial=lerp(dial,tint*.91,reading);''')
swap('    dial=lerp(dial,float3(.97,.30,.11),max(needle,hub));','''    float3 blade=fastback?float3(1,.52,.14):targa?float3(.98,.215,.074):float3(.91,.26,.031);
    blade=lerp(blade,tint,.49*(1-smoothstep(.002,.014,edge)));
    dial=lerp(dial,blade,needle);
    dial=lerp(dial,tint*(.23+.44*saturate(.53+8*p.y)),hub);''')
swap('lerp(speed/320,_Telemetry.y,_R148Testing)','lerp(_R179Mechanical.x/320,_Telemetry.y,_R148Testing)')
swap('     return half4(lerp(panel,tint,ink),1);','''     float3 gearColour=gear<0?float3(1,.24,.074):gear==0?float3(.22,.81,.48):tint;
     if(model==8){
        float r=length(uv-.5);
        panel=lerp(float3(.009,.021,.021),tint*.59,1-smoothstep(.009,.027,abs(r-.389)));
     }else{
        // Guard lamps flank the digit, clear of the neutral/reverse glyphs.
        float x=abs(uv.x-.5);
        float guard=(1-smoothstep(.017,.041,abs(x-.341)))*smoothstep(.162,.244,uv.y)*(1-smoothstep(.76,.84,uv.y));
        float level=model==6?_R179Signals.w:_R179Signals.x;
        float3 led=lerp(tint,float3(1,.13,.03),model==6?1:smoothstep(.74,.94,level));
        panel=lerp(panel,led*(.093+.79*smoothstep(uv.y-.065,uv.y+.065,.16+.68*level)),guard);
     }
     return half4(lerp(panel,gearColour,ink),1);''')
block('     float led=smoothstep(.06', '     return half4(lerp(panel,lerp(ledColour', '''     // Hypercar closes in towards a centre shift cue. Track Day uses a
     // straight bank with an independent pit-style pedal display below.
     bool race=model==9;
     float cell=t*(race?16:13);
     float level=race?(floor(cell)+.5)/16:1-abs(floor(cell)-6)/6.5;
     float2 diode=float2(frac(cell)-.5,(uv.y-.5)*1.51);
     float shape=race?max(abs(diode.x),abs(diode.y)):length(diode);
     float lamps=(1-smoothstep(.29,.44,shape))*step(.087,uv.x)*step(uv.x,.913);
     float lit=smoothstep(level-.055,level+.009,_R179Signals.x);
     float3 ledColour=lerp(race?float3(.12,.81,.54):tint,float3(1,.57,.06),step(.54,level));
     ledColour=lerp(ledColour,float3(1,.11,.033),step(.82,level));
''')
swap('     float twin=step(1.2,i.face.y);','''     if(face==9){
        // Electric GT has no engine tach or fictitious state-of-charge.
        // The shallow repeater splits at zero. The square main screen
        // shows independently pressed pedals and a real R/N/D selector.
        if(i.face.y>2){
            float t=(uv.x-.5)/.397;
            float lane=1-smoothstep(.084,.148,abs(uv.y-.49));
            float level=t<0?_R179Signals.z:_R179Signals.y;
            float3 ink=t<0?float3(1,.31,.11):tint;
            panel=lerp(panel,ink*(.103+.787*(1-smoothstep(level-.017,level+.017,abs(t)))),lane*step(abs(t),1));
            return half4(lerp(panel,.78.xxx,(1-smoothstep(.009,.027,abs(t)))*step(abs(uv.y-.49),.28)),1);
        }
        bool gas=uv.y>.46;
        float3 ink=gas?tint:float3(1,.30,.11);
        float t=(uv.x-.378)/.479;
        float rail=smoothstep(.066,.221,frac(t*9))*(1-smoothstep(.817,.971,frac(t*9)));
        rail*=step(0,t)*step(t,1)*(1-smoothstep(.053,.077,abs(uv.y-(gas?.682:.374))));
        float level=gas?_R179Signals.y:_R179Signals.z;
        panel=lerp(panel,ink*(.108+.87*smoothstep(t-.041,t+.041,level)),rail);
        float legend=labelAt(uv,float2(.491,gas?.522:.221),float2(.222,.104),
            gas?int4(23530,29263,29263,0):int4(15083,23275,23277,0),3);
        int selector=_Telemetry.z<0?23275:_Telemetry.z>0?15211:0;
        float2 p=(uv-float2(.224,.505))/float2(.148,.359)+.5;
        float neutral=min(segment(p,float2(.07,.06),float2(.07,.94)),segment(p,float2(.93,.06),float2(.93,.94)));
        neutral=min(neutral,segment(p,float2(.07,.94),float2(.93,.06)));
        float range=selector==0?1-smoothstep(.071,.114,neutral):glyph(p,selector);
        return half4(lerp(panel,tint,max(.57*legend,range)),1);
     }
     if(model==9){
        // The pit display dedicates its outer fields to the hottest front
        // and rear brake discs, retaining a pair of physical travel bars.
        bool upper=uv.y>.5;
        float2 p=float2(uv.x,(uv.y-(upper?.563:.186))/.247);
        float temp=upper?_R179Mechanical.y:_R179Mechanical.z;
        float value=upper?_R179Signals.y:_R179Signals.z;
        float3 colour=upper?float3(.13,.86,.58):float3(.99,.21,.062);
        float t=(uv.x-.094)/.392;
        float rail=(1-smoothstep(.24,.38,abs(p.y-.5)))*step(0,t)*step(t,1);
        panel=lerp(panel,colour*(.13+.83*smoothstep(t-.018,t+.018,value)),rail);
        float number=temp>0?numeral(float2((p.x-.688)*.975+.5,p.y),round(temp),8.1):0;
        float axle=labelAt(uv,float2(.541,upper?.689:.309),float2(.043,.21),int4(upper?4815:23275,0,0,0),1);
        float unit=labelAt(uv,float2(.873,upper?.689:.309),float2(.041,.21),int4(29263,0,0,0),1);
        float3 heat=lerp(tint,float3(1,.28,.059),smoothstep(430,580,temp));
        return half4(lerp(panel,heat,max(number,max(unit,axle)*.74)),1);
     }
     float twin=step(1.2,i.face.y);''')
swap('     float ink=numeral(float2(uv.x,(uv.y-.19)/.39),round(abs(_InputData.z)),i.face.y);','''     float ink=numeral(float2(uv.x,(uv.y-.19)/.39),round(abs(_InputData.z)),3.8);
     // Mirrored angle scale with a handbrake witness on the left.
     float tick=(1-smoothstep(.026,.078,abs(frac(x*3+.5)-.5)))*step(abs(x),1);
     panel+=tint*.41*tick*(1-smoothstep(.016,.029,abs(uv.y-.818)));
     float lamp=labelAt(uv,float2(.191,.372),float2(.096,.174),int4(23533,0,0,0),1);
     panel=lerp(panel,float3(.99,.17,.055),lamp*(.13+.85*_R179Signals.w));''')
swap('    float digits=numeral(float2(uv.x,(uv.y-.294)/.565),reading,i.face.y);','''    float2 display=uv;
    if(trip){
        // Rally co-driver trip. Keep 10 m resolution after 9999 m until
        // 100 km, then revert to rounded whole kilometres.
        if(kilometres&&_Telemetry.w<99995){
            reading=floor(_Telemetry.w*.1+.5);
            float decimalDot=1-smoothstep(.012,.022,length((uv-float2(.5,.339))*float2(1,.316)));
            panel=lerp(panel,tint,decimalDot);
        }
    }else if((model==0||model==8)&&face==3){
        // Centre console drive indicator: Fastback twin knobs leave only
        // the middle 65% clear. Targa repeats the dial on a longer scale.
        float t=(uv.x-.5)/(model==0?.283:.362);
        float y=model==0?.20:.19;
        float stroke=smoothstep(.106,.247,abs(t))*(1-smoothstep(.96,1,abs(t)))*
            (1-smoothstep(.022,.046,abs(uv.y-y)));
        stroke*=smoothstep(.32,.39,abs(t));
        float foot=t<0?_R179Signals.z:_R179Signals.y;
        float3 colour=t<0?float3(.94,.21,.08):tint;
        panel=lerp(panel,colour*(.137+.72*(1-smoothstep(.38+.55*foot,.41+.55*foot,abs(t)))),stroke);
    }else if(model==3&&revs){
        float b=bar(uv,_R179Signals.x,.166,.041)*smoothstep(.182,.211,abs(uv.x-.5));
        panel=lerp(panel,lerp(tint,float3(.96,.12,.039),smoothstep(.73,.88,uv.x)),b);
    }else if(model==5||model==6){
        float x=abs(uv.x-.5);
        float signal=model==5?_R179Signals.x:_R179Mechanical.w;
        float flag=(1-smoothstep(.013,.032,abs(x-.372)))*step(abs(uv.y-.531),.25);
        panel=lerp(panel,float3(1,.32,.061),flag*(.088+.83*signal));
    }
    float digits=numeral(float2(display.x,(display.y-.294)/.565),reading,i.face.y);''')
swap('    return half4(lerp(lerp(panel,tint*.52,unit)', '    return half4(lerp(lerp(panel,tint*.69,unit)')
swap('float2(.315,.128)','float2((model==0||model==8)?.173:.315,.128)')
write()

src=read('Resources/R11Heritage.shader')
swap('        _Data(','''        _R179Signals("Bank, gas, brake, handbrake",Vector)=(0,0,0,0)
        _Data(''')
swap('            float4 _Data, _Motion;', '            float4 _Data, _Motion, _R179Signals;')
swap('(int)_Data.z % 10','(uint)_Data.z % 10u')
swap('(value / divisor) % 10','((uint)value / (uint)divisor) % 10u')
swap('                float sweep = (tilt + 2.37) / 4.74;', '''                float sweep = (tilt + 2.37) / 4.74;
                float px=clamp(length(fwidth(p)),.014,.21);''')
swap('                float3 face = lerp(float3(.011,.015,.017), ink * .65, ticks);','''                float3 face = lerp(float3(.011,.015,.017), ink * .75, ticks);
                if(kind==10){
                    // PG86. A centred tell-tale sweeps to the side of the slide.
                    float fromZero=abs(sweep-.5);
                    float strip=smoothstep(.605,.65,r)*(1-smoothstep(.689,.74,r));
                    float live=step(min(.5,amount),sweep)*step(sweep,max(.5,amount));
                    float3 warn=lerp(ink,float3(1,.096,.025),smoothstep(.21,.36,fromZero));
                    face+=warn*strip*step(fromZero,.50)*(.082+.78*live);
                    float center=(1-smoothstep(.019,.055,abs(p.x)))*smoothstep(.48,.67,p.y);
                    face=lerp(face,.91.xxx,center);
                    float2 q=(uv-float2(.397,.249))/float2(.206,.142);
                    float reading=Number(q,(int)min(90,round(abs(_Motion.z))),2);
                    float dotRing=1-smoothstep(.008,.018,abs(length(uv-float2(.635,.372))-.019));
                    float hand=1-smoothstep(.028,.052,length(p-float2(0,-.667)));
                    face=lerp(face,ink,max(reading,dotRing));
                    face=lerp(face,float3(.98,.13,.04),hand*(.11+.76*_R179Signals.w));
                    float shadow=1-smoothstep(.022,.049+px*.31,Segment(p+float2(.014,.041),-.17*pointer,.70*pointer));
                    face*=1-.58*shadow;
                    face=lerp(face,float3(1,.36,.104),needle);
                    face=lerp(face,ink*(.21+.50*saturate(.4+5*p.y)),hub);
                }else{''')
block('                float word = kind == 10','                        ? LabelAt(uv, float2(.33,.26)', '                float word = kind == 13\n')
swap('                return lerp(face, float3(.98,.25,.072), max(needle, hub));','''                face=lerp(face, float3(.98,.25,.072), max(needle, hub));
                }
                return face;''')
block('                float axis = p.y*cos(roll)', '                float left = Segment', '''                // 4x4. The gravity-normalised horizon moves by 0.25 radius
                // per ten degrees. Bank scale stays attached to the casing.
                float2 q=float2(dot(p,float2(cos(roll),-sin(roll))),dot(p,float2(sin(roll),cos(roll))));
                float axis=q.y-clamp(_Motion.y/40,-.80,.80);
                float3 sky=lerp(float3(.026,.072,.104),float3(.065,.19,.228),saturate(axis));
                float3 soil=lerp(float3(.174,.091,.041),float3(.062,.039,.017),saturate(-axis));
                float3 color=lerp(soil,sky,smoothstep(-.013,.013,axis));
                float marks=(1-smoothstep(.039,.108,abs(frac(axis*4+.5)-.5)))*
                    (1-smoothstep(.21,.28,abs(q.x)))*(1-smoothstep(.67,.751,r));
                float horizon=1-smoothstep(.014,.039,abs(axis));
                color=lerp(color,ink*.83,max(horizon,marks*.59));
                float arc=abs(atan2(p.x,p.y));
                float major=1-smoothstep(.032,.096,abs(frac(arc*1.90986+.5)-.5));
                float tick=1-smoothstep(.071,.209,abs(frac(arc*5.72958+.5)-.5));
                tick*=step(arc,1.086)*smoothstep(.838-.098*major,.887-.098*major,r);
                float caret=(1-smoothstep(.018,.043,abs(q.x)-.55*(.85-q.y)))*step(.686,q.y)*step(q.y,.85);
                color=lerp(color,.86.xxx,tick);
                color=lerp(color,float3(.985,.43,.079),caret);
''')
swap('                    return screen + ink * gear + float3(.08,.70,.24)*lamp;', '''                    float3 colour=_Data.z<0?float3(1,.17,.053):_Data.z==0?float3(.12,.83,.37):ink;
                    float side=abs(uv.x-.5);
                    float rail=(1-smoothstep(.018,.052,abs(side-.361)))*step(abs(uv.y-.421),.273);
                    float pedal=uv.x<.5?_R179Signals.z:_R179Signals.y;
                    float3 travel=uv.x<.5?float3(.90,.166,.056):float3(.188,.78,.482);
                    return screen+colour*gear+float3(.08,.70,.24)*lamp+
                        rail*travel*(.082+.72*smoothstep(uv.y-.027,uv.y+.027,.148+.546*pedal));''')
swap('                float rev = kind == 11 ? _Data.y : _Motion.w;', '''                if(kind==11){
                    // S34. Physical lamps handle shift timing. Use the screen for
                    // matched-length pedal traces, a large gear and a speed field.
                    float travel=uv.x<.5?_R179Signals.z:_R179Signals.y;
                    float3 hue=uv.x<.5?float3(.97,.188,.069):float3(.12,.84,.54);
                    float x=abs(uv.x-.5);
                    float track=step(.029,x)*step(x,.45)*(1-smoothstep(.039,.071,abs(uv.y-.835)));
                    screen+=track*hue*(.114+.816*smoothstep(x-.013,x+.013,.029+travel*.421));
                    float2 p=(uv-float2(.063,.218))/float2(.551,.464);
                    float speedMark=Number(p,(int)clamp(round(_Data.x),0,999),3);
                    float unitMark=LabelAt(uv,float2(.224,.063),float2(.213,.117),int4(23277,23549,4772,23533),4);
                    float gearMark=Gear((uv-float2(.706,.143))/float2(.193,.517));
                    float3 gearColour=lerp(float3(1,.71,.116),float3(1,.116,.033),smoothstep(.87,.994,_R179Signals.x));
                    float barLine=BoxMask(uv,float2(.648,.11),float2(.657,.685));
                    return screen+ink*max(speedMark,max(.67*unitMark,.38*barLine))+gearMark*gearColour;
                }
                float rev = _Motion.w;''')
write()
