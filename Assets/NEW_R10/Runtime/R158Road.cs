using UnityEngine;

namespace VRRacing.Desktop
{
    // Sample the same contacts the UVCP controller uses. No new raycasts,
    // camera oscillation, force-feedback device writes or friction changes.
    public sealed partial class R157Ride
    {
        public enum Surface { City,Mountain,Karst,Exit,Bridge,Ocean,Finale,Rough,Kerb }
        struct Trace {
            public Collider ground;
            public Surface source;
            public float cell,rate;
            public bool valid;
        }
        readonly float[] nextJoint=new float[2];
        readonly Trace[] tracks=new Trace[4];
        Rigidbody chassis;
        R13Cockpit cabin;
        float distance,heave,flutter,knock,previousSpeed;
        Vector3 previousCenter;
        public Surface Road {get;private set;}
        public int FrontHits {get;private set;}
        public int RearHits {get;private set;}
        public int Hits=>FrontHits+RearHits;
        public int ContactMask {get;private set;}
        public float Thump {get;private set;}
        public float RollNoise {get;private set;}
        public float Texture {get;private set;}
        public float Balance {get;private set;}
        public float Pulse {get;private set;}
        static Surface Classify(Collider contact){
            string label=contact.name;
            if(label=="Entry_Deck")return Surface.Mountain;
            if(label=="Road_Deck")return Surface.Karst;
            if(label=="Exit_Deck")return Surface.Exit;
            if(label=="Bridge_Deck")return Surface.Bridge;
            if(label=="Ocean_RoadDeck")return Surface.Ocean;
            if(label.StartsWith("Road_",System.StringComparison.Ordinal))return Surface.Finale;
            string lower=label.ToLowerInvariant();
            if(lower.Contains("kerb")||lower.Contains("curb")||lower.Contains("rumble"))return Surface.Kerb;
            if(lower.Contains("grass")||lower.Contains("gravel")||lower.Contains("sand")||lower.Contains("dirt"))return Surface.Rough;
            return Surface.City;
        }
        // The long bridge and submerged mesh both have a near east-west
        // alignment. Fix audible expansion joints in world space so the same
        // seam is encountered when reversing. Each axle crosses separately.
        static float JointCell(Surface s,Vector3 hit){
            if(s==Surface.Bridge)return Mathf.Floor((-hit.x-1476.4f)*1.0038f/43.2f);
            if(s==Surface.Ocean)return Mathf.Floor((-hit.x-4065.3f)/64);
            if(s==Surface.Finale)return Mathf.Floor((-hit.x-8687.2f)/83);
            return 0;
        }
        static readonly float[] Grain={.33f,.53f,.71f,.44f,.38f,.29f,.21f,1,.92f};
        static readonly float[] GrainRate={2.53f,3.42f,4.12f,2.81f,2.1f,1.85f,1.55f,4.7f,6};
        void RoadUpdate(float dt){
            if(!chassis)chassis=GetComponent<Rigidbody>();
            float speed=chassis.velocity.magnitude;
            var center=chassis.position;
            bool skip=(center-previousCenter).sqrMagnitude>36||Mathf.Abs(speed-previousSpeed)>12;
            previousCenter=center;previousSpeed=speed;
            float moving=Mathf.Clamp01((speed-.58f)*.22f);
            float run=Mathf.Min(1,speed/34);
            int mask=0,hits=0;
            float impact=0,grain=0,weight=0,drift=0,front=0,rear=0,bias=0;
            for(int i=0;i<4;i++){
                ref var tr=ref tracks[i];
                var wh=wheels[i].wheel;
                var contact=wh.GetHit;
                var ground=contact.collider;
                if(skip||!wheels[i].loaded||!ground){
                    tr.valid=false;continue;
                }
                if(tr.ground!=ground){
                    tr.source=Classify(ground);
                    tr.ground=ground;tr.valid=false;
                }
                if(mask==0)Road=tr.source;
                mask|=1<<i;
                float g=Grain[(int)tr.source];
                float cell=JointCell(tr.source,contact.point);
                float rate=wh.SuspensionPosDiff*wheels[i].stroke/dt;
                float force=Mathf.Clamp(contact.force/(9.81f*Mathf.Max(10,wheels[i].collider.sprungMass)),0,2);
                float edge=0;
                if(tr.valid&&moving>0){
                    float contrast=Mathf.Abs(rate-tr.rate);
                    edge=Mathf.Clamp01((contrast-.054f)*1.75f+Mathf.Max(0,Mathf.Abs(rate)-.09f)*1.3f);
                    // Right and left tyres often hit the same seam one step
                    // apart. Debounce by axle, not vehicle, to keep the rear knock.
                    int axle=i>>1;
                    if(tr.cell!=cell&&Mathf.Abs(tr.cell-cell)<1.1f&&Time.fixedTime>=nextJoint[axle]){
                        nextJoint[axle]=Time.fixedTime+.125f;
                        edge=Mathf.Max(edge,tr.source==Surface.Bridge?.9f:tr.source==Surface.Ocean?.62f:.45f);
                        hits|=1<<i;
                    }
                    if(tr.source==Surface.Kerb)edge=Mathf.Max(edge,.5f);
                }
                tr.valid=true;tr.cell=cell;tr.rate=rate;
                float side=(i&1)==0?-1:1;
                bias+=side*(edge+.09f*g*force);
                if(i<2)front=Mathf.Max(front,edge);else rear=Mathf.Max(rear,edge);
                impact=Mathf.Max(impact,edge);
                grain+=g*(.6f+.4f*force)*.25f;
                weight+=.25f;
                drift+=.25f*Mathf.Min(1,Mathf.Abs(contact.sidewaysSlip)*.72f+Mathf.Abs(contact.forwardSlip)*.29f);
            }
            if(skip)nextJoint[0]=nextJoint[1]=0;
            ContactMask=mask;
            if(skip||mask==0||moving==0){
                Pulse=Thump=RollNoise=Balance=Texture=heave=flutter=knock=0;
                return;
            }
            if((hits&3)!=0)FrontHits++;
            if((hits&12)!=0)RearHits++;
            Thump=Mathf.Max(Thump*Mathf.Exp(-dt*24),impact*moving*(.53f+.47f*run));
            float response=1-Mathf.Exp(-dt*19);
            Balance=Mathf.Lerp(Balance,Mathf.Clamp(bias,-1,1),response);
            Texture=Mathf.Lerp(Texture,grain,response);
            RollNoise=Mathf.Lerp(RollNoise,Mathf.Min(1,moving*(.12f+.88f*run)*(grain+.34f*drift+.13f*weight)),response);
            distance=Mathf.Repeat(distance+speed*dt,512);
            float vibration=Mathf.Sin(distance*GrainRate[(int)Road])+.4f*Mathf.Sin(distance*1.137f);
            // Resist double-counting both tyres when a square-on joint is split
            // over two steps. Damped, signed receiver in the steering column.
            float excite=Mathf.Max(front,.34f*rear)*moving;
            if(excite>knock+.05f)flutter+=(excite-knock)*(.65f+.25f*Balance);
            knock=Mathf.Max(excite,knock*Mathf.Exp(-dt*20));
            flutter=(flutter-heave*Mathf.Min(1,dt*40))*Mathf.Exp(-dt*15);
            heave+=flutter;
            Pulse=Mathf.Clamp(heave+.27f*RollNoise*vibration,-1,1);
        }
        void LateUpdate(){
            if(!cabin&&R10Fleet.Instance)cabin=R10Fleet.Instance.GetComponent<R13Cockpit>();
            if(cabin)cabin.RoadPulse=Pulse;
        }
    }
}
