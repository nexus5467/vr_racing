using System;
using UnityEngine;

namespace VRRacing.Desktop
{
    // This filter lives on a dedicated 2D stereo carrier, never on the
    // listener, radio or vehicle's shared collision/suspension source.
    public sealed class R157Powertrain : MonoBehaviour
    {
        internal readonly R157Synth Motor=new R157Synth();
        void OnAudioFilterRead(float[] data,int channels){Motor.Render(data,channels);}
    }

    // Audio-thread state is private to this generator. The main thread only
    // publishes scalar targets. No Unity API, locks or allocations in Render.
    internal sealed class R157Synth
    {
        // Force static tables to finish on the constructing (main) thread
        // even in release players where the debug description is stripped.
        static R157Synth(){}
        const int N=2048,Mask=N-1,DelayMask=16383;
        const float Tau=6.28318530718f;
        internal sealed class Voice
        {
            internal readonly string name;
            internal readonly float growl,breath,turbo,pop,pipe,rate;
            internal readonly float[] exhaust=new float[N],intake=new float[N];
            // A full 720-degree cycle: each bank has a different pressure
            // pulse train. Offset firing intervals and bank sequences are
            // built into the table, not jittered independently every frame.
            internal Voice(string name,string banks,float growl,float breath,float turbo,float pop,
                           float phase,float pipe,float rate,float stagger=0){
                this.name=name;this.growl=growl;this.breath=breath;this.turbo=turbo;
                this.pop=pop;this.pipe=pipe;this.rate=rate;
                if(banks.Length==0)return;
                int count=banks.Length;
                for(int j=0;j<count;j++){
                    float side=banks[j]=='R'?1:-1;
                    float start=(j+side*stagger)/count;
                    float hit=1+side*phase+.067f*(float)Math.Sin(j*4.03+pipe*.017);
                    for(int i=0;i<N;i++){
                        double turn=i/(double)N-start;
                        double x=(turn-Math.Floor(turn))*count;
                        if(x>4)continue;
                        // Damped primary, delayed collector reflection, airbox pulse.
                        double attack=1-Math.Exp(-x*19);
                        exhaust[i]+=hit*(float)(attack*(Math.Exp(-x*2.37)*Math.Cos(x*5.35)
                            +.29*Math.Exp(-x*4.2)*Math.Sin(x*14.1+side*.28)));
                        intake[i]+=(1-.52f*side*phase)*(float)(attack*Math.Exp(-x*2.97)*
                            (Math.Sin(x*8.25+.26)+.48*Math.Sin(x*17.4)+.18*Math.Sin(x*24.6)));
                    }
                }
                Normalize(exhaust);Normalize(intake);
            }
            static void Normalize(float[] table){
                double avg=0,power=0;
                for(int i=0;i<N;i++)avg+=table[i]/N;
                for(int i=0;i<N;i++){table[i]-=(float)avg;power+=table[i]*table[i];}
                float scale=.41f/(float)Math.Sqrt(power/N);
                for(int i=0;i<N;i++)table[i]*=scale;
            }
        }

        // Catalogue order matches the starter families used in R148Foley.
        internal static readonly Voice[] Voices={
            new Voice("812 / V12","LRLRLRLRLRLR",.42f,.83f,0,.84f,.24f,342,1.03f),
            new Voice("Fastback / cross-plane V8","LRRLRLLR",.89f,.49f,0,.94f,.51f,169,.87f,.034f),
            new Voice("Electric GT / twin motor","",0,0,0,0,0,215,1),
            new Voice("Hyper / boosted twelve","LRLRRLLRLRLR",.32f,.97f,.68f,.84f,.18f,485,1.14f),
            new Voice("Pocket / turbo four","LRRL",.58f,.76f,.89f,.47f,.28f,256,1.04f,.019f),
            new Voice("Rally / unequal four","LLRR",.78f,.88f,.97f,1,.35f,223,.97f,.078f),
            new Voice("Targa / flat six","LRLRLR",.63f,.78f,0,.66f,.36f,296,1.08f,.027f),
            new Voice("Track / flat-plane V8","LRLRLRLR",.41f,1,0,.88f,.23f,437,1.12f),
            new Voice("Widebody / turbo six","LRRLLR",.68f,.71f,.84f,.94f,.32f,271,.96f,.026f),
            new Voice("PG86 / individual throttles","LRLR",.51f,1,0,.61f,.18f,387,1.16f),
            new Voice("S34 / twin turbo six","LLRLRR",.51f,.93f,1,.81f,.24f,364,1.055f),
            new Voice("4x4 / long-stroke V8","RLLRLRRL",1,.39f,0,.38f,.54f,135,.74f,.051f)
        };
        internal volatile int Model,Epoch,Rate,Shift,Pop,Gear;
        internal volatile float Rpm,Load,Speed,Gain,Cabin,Pan,Tunnel,Brake,Rev,Boost;
        internal volatile float Peak,Rms;
        internal volatile int Blocks;
        internal volatile R158Samples Bank;
        internal volatile float IdleRms,AirRms,PipeRms,CoastRms;
        internal volatile float WindRms,ShiftRms,LoadRise,DriveCompression;
        internal volatile float ShiftStrength,RoadSpeed;
        float airBody,pipeBody,overrun,airSpeed,windBase,windTop,knock,detent,throwPhase;
        R158Samples.Heads heads;
        float heldLoad,airEnvelope,releaseEnvelope;

        internal volatile float Track,Impact,Width,Material,SampleRms,GroundRms;
        float lower,upper,run,track,impact,width,texture,roadLow,roadBand,roadBass,bodyRattle,bed;
        readonly float[] left=new float[DelayMask+1],right=new float[DelayMask+1];
        static readonly float[] sine=MakeSine();
        static float[] MakeSine(){
            var table=new float[N];for(int i=0;i<N;i++)table[i]=(float)Math.Sin(i*Tau/N);return table;
        }
        uint seed=812713;
        int epoch=-1,cursor,lastShift,lastPop;
        float speed,rpm,load,gain,cabin,pan,wet,rev,boost,brake;
        float meshGain,cycle,fan,whine,whiteSlow,broad,hiss,body,head,flutter;
        float reson,velocity,clutch,crackle,rebound,shiftPhase,release,ring;
        float airL,airR,echoL,echoR;
        static float Read(float[] table,float phase){
            int n=(int)phase;
            float a=table[n&Mask];return a+(table[(n+1)&Mask]-a)*(phase-n);
        }
        static float Wrap(float x)=>x>=N?x-N:x;
        static float Low(float hz,float sr)=>1-(float)Math.Exp(-Tau*hz/sr);
        static float Soft(float x)=>x/(1+.58f*Math.Abs(x));
        void Reset(int token){
            heads=default;
            heldLoad=Load;airEnvelope=releaseEnvelope=0;
            airBody=pipeBody=overrun=windBase=windTop=knock=detent=throwPhase=0;
            airSpeed=RoadSpeed;
            WindRms=ShiftRms=LoadRise=DriveCompression=0;
            lower=upper=run=track=impact=width=texture=roadLow=roadBand=roadBass=bodyRattle=bed=0;
            epoch=token;lastShift=Shift;lastPop=Pop;
            speed=Speed;rpm=Rpm;load=Load;gain=0;cabin=Cabin;pan=Pan;wet=0;
            rev=Rev;boost=Boost;brake=Brake;
            meshGain=cycle=fan=whine=whiteSlow=broad=hiss=body=head=flutter=0;
            reson=velocity=clutch=crackle=rebound=shiftPhase=release=ring=0;
            airL=airR=echoL=echoR=0;
            Array.Clear(left,0,left.Length);Array.Clear(right,0,right.Length);
        }
        internal void Render(float[] samples,int channels){
            int hz=Rate,token=Epoch;
            if(hz<8000||channels<1||samples.Length==0){Array.Clear(samples,0,samples.Length);return;}
            if(epoch!=token)Reset(token);
            int id=Model;
            bool ev=id==2;
            Voice profile=Voices[id];
            int shift=Shift,pop=Pop;
            if(shift!=lastShift){
                lastShift=shift;
                if(!ev){
                    clutch=1;shiftPhase=throwPhase=0;release=profile.turbo*.66f;
                    knock=detent=ShiftStrength;
                }
            }
            if(pop!=lastPop){lastPop=pop;crackle=1;release=profile.turbo;}
            int frames=samples.Length/channels;
            float step=N/(float)hz;
            float cRpm=Low(7.4f,hz),cLoad=Low(6,hz),cGain=Low(10,hz),cSpace=Low(3.4f,hz);
            float targetRpm=Rpm,targetLoad=Load,targetGain=Gain,targetSpeed=Speed,targetRev=Rev;
            float targetWet=Tunnel,targetCabin=Cabin,targetPan=Pan,targetBoost=Boost,targetBrake=Brake;
            float low=Low(195,hz),mid=Low(1490,hz),high=Low(4200,hz);
            float lowExhaust=Low(1840-770*cabin-250*rev,hz),lowIntake=Low(2960-1240*cabin-430*rev,hz);
            float reflect=Low(2130,hz),pass=Low(6000-2200*cabin-1450*rev,hz);
            float damp=Low(.26f,hz);
            float w=Tau*profile.pipe/hz;
            float thud=(float)Math.Exp(-31.0/hz),spit=(float)Math.Exp(-45.0/hz);
            float hissFall=(float)Math.Exp(-12.0/hz),trail=Low(7,hz);
            // Meshing noise recedes in taller gears. Keep this continuous
            // across shifts, and do not model a gearbox on the EV motor.
            int gear=Gear;
            float gearTarget=gear<0?.10f:gear==0?0:.043f/(1+.29f*(gear-1));
            int closeL=Math.Min(DelayMask,hz*37/10000),closeR=Math.Min(DelayMask,hz*61/10000);
            float maximum=0,energy=0;
            R158Samples bank=Bank;
            float pace=24000f/hz;
            float tow=Track,strike=Impact,balance=Width,grain=Material;
            float samplePower=0,roadPower=0;
            float idlePower=0,airPower=0,pipePower=0,coastPower=0;
            float windPower=0,shiftPower=0,riseMax=0,compression=0;
            float roadSpeed=RoadSpeed,velocitySlew=Low(2.4f,hz);
            float wind1=Low(91,hz),wind2=Low(783-257*cabin,hz);
            float ram=Low(2940-1240*cabin-385*rev,hz),can=Low(540+250*rev,hz);
            float runOff=Low(1490-411*cabin,hz);
            float knockFall=(float)Math.Exp(-17.5/hz);
            float keep=Low(1.82f,hz),breathe=Low(4.5f,hz),lift=Low(2.6f,hz);
            float intakeTrim=.147f+.080f*profile.breath;
            float pipeTrim=.238f+.146f*profile.growl;
            float road1=Low(64,hz),road2=Low(195+610*grain,hz),road3=Low(38,hz);
            float cRoll=Low(12,hz),cShock=Low(39,hz),cRelease=Low(4,hz);
            float bumpStep=step*(68+grain*31);
            int a=Math.Min(DelayMask,hz*29/1000),b=Math.Min(DelayMask,hz*43/1000);
            int c=Math.Min(DelayMask,hz*73/1000),d=Math.Min(DelayMask,hz*107/1000);
            for(int frame=0;frame<frames;frame++){
                rpm+=cRpm*(targetRpm-rpm);load+=cLoad*(targetLoad-load);gain+=cGain*(targetGain-gain);
                speed+=cRpm*(targetSpeed-speed);rev+=cLoad*(targetRev-rev);brake+=cLoad*(targetBrake-brake);
                cabin+=cSpace*(targetCabin-cabin);pan+=cSpace*(targetPan-pan);wet+=cSpace*(targetWet-wet);
                boost+=cSpace*(targetBoost-boost);
                seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;
                float noise=((int)seed)*(1f/2147483648f);
                whiteSlow+=low*(noise-whiteSlow);broad+=mid*(noise-broad);hiss+=high*(noise-hiss);
                flutter+=damp*(noise-flutter);
                float wind=broad-whiteSlow;
                float exhaust,intake,gearHit=0;
                if(ev){
                    // Continuous shaft speed. No UVCP gear resets, combustion
                    // pulses, starter coughs or fake gear changes on Electric GT.
                    cycle=Wrap(cycle+step*(39+speed*3.55f));
                    fan=Wrap(fan+step*(126+speed*12.4f));
                    whine=Wrap(whine+step*(161+speed*12.95f));
                    float regen=brake*Math.Min(1,speed*.11f);
                    float roll=Math.Min(1,speed*.12f);
                    exhaust=(.094f*Read(sine,cycle)+.047f*Read(sine,cycle*2))*(.22f+roll+.83f*load);
                    intake=(.049f*Read(sine,fan)+.026f*Read(sine,whine))*(.09f+roll+load+.81f*regen)
                        +wind*(.042f+.21f*roll+.21f*load+.14f*regen);
                }else{
                    float freq=rpm*profile.rate/120;
                    cycle=Wrap(cycle+step*freq*(1+flutter*.17f+.012f*Read(sine,cycle)*(.92f-rev)));
                    fan=Wrap(fan+step*(780+rev*718+boost*306));
                    float pressure=Read(profile.exhaust,cycle);
                    float draw=Read(profile.intake,cycle+43+profile.pipe*.083f);
                    float crank=Read(sine,2*cycle)+.42f*Read(sine,cycle*3+17);
                    // A damped resonator supplies manifold colour independently
                    // of crank speed, without a fixed high-frequency boost.
                    velocity+=w*(pressure-reson-.76f*velocity);
                    reson+=w*velocity;
                    float pulse=pressure*(.58f+.13f*profile.growl)+.29f*reson+.26f*profile.growl*crank;
                    float air=.16f+profile.breath*(.13f+.63f*load);
                    exhaust=(pulse*(.37f+.62f*load)+whiteSlow*(.25f+.43f*load))*(1-.47f*clutch);
                    intake=air*(.426f*draw+wind*(.49f+.19f*pressure));
                    intake+=profile.turbo*boost*(.028f*Read(sine,fan)+.126f*wind);
                    intake+=release*(hiss-broad)*.259f;
                    meshGain+=cLoad*(gearTarget-meshGain);
                    whine=Wrap(whine+step*(93+Math.Min(849,speed*17)));
                    intake+=meshGain*Read(sine,whine)*Math.Min(1,speed*.25f)*(.66f+.34f*load);
                    // Pawl impact, short torque cut, broadband overrun and a
                    // filtered second pulse. Each envelope decays in real time.
                    shiftPhase=Wrap(shiftPhase+step*(75+112*clutch));
                    rebound+=trail*(crackle-rebound);
                    ring+=low*(noise*(crackle+.55f*rebound)-ring);
                    // A short filtered selector click precedes the lower
                    // driveline return. Subtract the two envelopes so the
                    // second hit builds continuously from silence.
                    throwPhase=Wrap(throwPhase+step*(58+23*clutch+profile.growl*8));
                    gearHit=detent*(.274f*Read(sine,shiftPhase)+.405f*wind)
                        +(knock-detent)*(.80f+.17f*cabin)*Read(sine,throwPhase);
                    intake+=gearHit;
                    knock*=knockFall;detent*=thud;
                    exhaust+=profile.pop*(2.26f*ring+(crackle+.72f*rebound)*broad*1.49f);
                    clutch*=thud;crackle*=spit;release*=hissFall;
                }
                shiftPower+=gearHit*gearHit;
                body+=lowExhaust*(exhaust-body);
                head+=lowIntake*(intake-head);
                float tail=body*(1-.26f*cabin),nose=head*(.89f+.09f*cabin);
                // Four more field-recording loops share the output bus and
                // existing delay lines. Place induction toward the front and
                // the low collector behind the seat, using listener yaw.
                float live=0,nearField=0;
                if(bank!=null){
                    float band=ev?Math.Min(1,speed/46):rev;
                    float raw=bank.Sample(band,pace,ref lower,ref run,ref upper);
                    bank.Detail(band,pace,ref heads,out float i0,out float i1,out float i2,out float i3);
                    heldLoad+=keep*(load-heldLoad);
                    airEnvelope+=breathe*(load-airEnvelope);
                    float falling=Math.Min(1,Math.Max(0,heldLoad-load)*2.7f);
                    float runout=Math.Min(1,speed*.17f)*(1-load);
                    float decel=ev?brake*runout:Math.Min(1,runout*(.6f+rev)+.55f*falling);
                    releaseEnvelope+=lift*(decel-releaseEnvelope);
                    float turning=ev?Math.Min(1,speed*.15f):Math.Min(1,rpm*.002f);
                    float idleGate=ev?turning*(1-band):turning*Math.Max(0,1-band*3.94f)*(1-.82f*load);
                    float idle=i0*idleGate*(ev?.078f:.29f);
                    float pull=turning*airEnvelope*(1-.55f*clutch);
                    float opening=Math.Min(1,Math.Max(0,load-heldLoad)*2.3f);
                    riseMax=Math.Max(riseMax,opening);
                    // The small plenum leads the collector on throttle tip-in.
                    // Preserve the PCM phases. Bank 2 has motor and regen
                    // recordings rather than combustion or overrun impulses.
                    if(!ev){
                        airBody+=ram*(i1-airBody);
                        pipeBody+=can*(i2-pipeBody);
                        overrun+=runOff*(i3-overrun);
                        i1=airBody+.22f*(i1-airBody);
                        i2+=.39f*(pipeBody-i2);
                        i3+=.52f*(overrun-i3);
                    }
                    float gulp=ev?pull*.089f:pull*(.52f+.48f*rev+.40f*opening)*intakeTrim;
                    float air=i1*gulp*(1-.29f*cabin);
                    float tailLoad=ev?pull:turning*(.76f*airEnvelope+.24f*heldLoad)*(1-.61f*clutch);
                    float pipe=i2*tailLoad*(ev?.106f:pipeTrim*(1+.16f*profile.growl*load))*(1-.21f*cabin);
                    float coast=i3*releaseEnvelope*turning*(ev?.14f:.108f+.196f*rev)*(1-.14f*cabin);
                    idlePower+=idle*idle;airPower+=air*air;pipePower+=pipe*pipe;coastPower+=coast*coast;
                    float weight=ev?.11f+.121f*load:.242f+.267f*load;
                    float bedGain=turning*weight*(1-.48f*clutch)*(1-.16f*cabin);
                    bed+=lowExhaust*(raw-bed);
                    live=bed*bedGain+idle+air+pipe+coast;
                    nearField=(pipe+coast-air)*.265f+bed*bedGain*.12f;
                    tail*=ev?.91f:.685f;
                    nose*=ev?.90f:.735f;
                }
                samplePower+=live*live;
                // A separate short suspension knock and granular tyre bed
                // follow actual contact. Filter coefficients are block-rate.
                track+=cRoll*(tow-track);impact+=(strike>impact?cShock:cRelease)*(strike-impact);
                width+=cRoll*(balance-width);texture+=cRoll*(grain-texture);
                roadLow+=road1*(noise-roadLow);roadBand+=road2*(noise-roadBand);
                roadBass+=road3*(roadLow-roadBass);
                bodyRattle=Wrap(bodyRattle+bumpStep);
                float ground=((roadBand-roadLow)*(.44f+.34f*texture)+(roadLow-roadBass)*1.51f)*track;
                ground+=impact*(.121f*Read(sine,bodyRattle)+.52f*(roadLow-roadBass)+.22f*(roadBand-roadLow));
                ground*=1-.16f*cabin;
                roadPower+=ground*ground;
                // A broad pressure band at the seals. Rotate the existing
                // noise word to decorrelate it from the mechanical bed.
                airSpeed+=velocitySlew*(roadSpeed-airSpeed);
                float flow=Math.Min(1,Math.Max(0,(airSpeed-10f)*.01852f));
                float rush=((int)((seed<<16)|(seed>>16)))*(1f/2147483648f);
                windBase+=wind1*(rush-windBase);windTop+=wind2*(rush-windTop);
                float exposure=flow*flow*(3-2*flow)*(1-.49f*wet)*(1-cabin*(id==0?.23f:.49f));
                float stream=(windTop-windBase)*exposure*.246f;
                windPower+=stream*stream;
                float dry=tail+nose+live+ground+stream;
                float side=(tail-nose)*pan*.53f+wind*(.018f+.025f*load);
                side+=ground*width*.5f-nearField*pan+wind*exposure*.034f;
                // Short body reflections retain width straight ahead and
                // cancel in a mono fold-down. The tunnel path stays separate.
                side+=(left[(cursor-closeL)&DelayMask]-right[(cursor-closeR)&DelayMask])*(.078f+.027f*cabin);
                float l=left[(cursor-a)&DelayMask]*.51f+right[(cursor-c)&DelayMask]*.37f;
                float r=right[(cursor-b)&DelayMask]*.50f+left[(cursor-d)&DelayMask]*.38f;
                echoL+=reflect*(l-echoL);echoR+=reflect*(r-echoR);
                left[cursor]=dry+side+.53f*echoR*wet;
                right[cursor]=dry-side+.54f*echoL*wet;
                cursor=(cursor+1)&DelayMask;
                airL+=pass*(dry+side+wet*.53f*echoL-airL);
                airR+=pass*(dry-side+wet*.53f*echoR-airR);
                float drive=gain*(1-.12f*wet);
                float outL=Soft(airL*drive),outR=Soft(airR*drive);
                // A linked 0.82 ceiling preserves stereo balance. The low
                // level response is unchanged. Only this source is limited.
                float peak=Math.Max(Math.Abs(outL),Math.Abs(outR));
                if(peak>.54f){
                    float excess=peak-.54f;
                    float trim=(.54f+.28f*excess/(.28f+excess))/peak;
                    outL*=trim;outR*=trim;
                    compression=Math.Max(compression,1-trim);
                }
                int at=frame*channels;
                if(channels==1)samples[at]=.5f*(outL+outR);
                else{
                    samples[at]=outL;samples[at+1]=outR;
                    for(int ch=2;ch<channels;ch++)samples[at+ch]=0;
                }
                energy+=outL*outL+outR*outR;
                maximum=Math.Max(maximum,Math.Max(Math.Abs(outL),Math.Abs(outR)));
            }
            if(knock<1e-12f)knock=0;
            if(detent<1e-12f)detent=0;
            if(clutch<1e-12f)clutch=0;
            if(crackle<1e-12f)crackle=0;
            if(release<1e-12f)release=0;
            if(rebound<1e-12f)rebound=0;
            if(Math.Abs(ring)<1e-15f)ring=0;
            WindRms=(float)Math.Sqrt(windPower/frames);
            ShiftRms=(float)Math.Sqrt(shiftPower/frames);
            LoadRise=riseMax;DriveCompression=compression;
            Peak=maximum;Rms=(float)Math.Sqrt(energy/(frames*2));Blocks++;
            IdleRms=(float)Math.Sqrt(idlePower/frames);AirRms=(float)Math.Sqrt(airPower/frames);
            PipeRms=(float)Math.Sqrt(pipePower/frames);CoastRms=(float)Math.Sqrt(coastPower/frames);
            SampleRms=(float)Math.Sqrt(samplePower/frames);GroundRms=(float)Math.Sqrt(roadPower/frames);
        }
    }
}
