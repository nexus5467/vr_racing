using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using VRRacing.Finale;

namespace VRRacing.Desktop
{
    // The self-test only feeds display materials and existing needles. Trip
    // recording, virtual controls, vehicle telemetry and the engine stay live.
    internal static class R148Instruments
    {
        public static float Level => Mathf.Clamp01(R148Drive.DashLevel);
        public static bool Testing => Level < .999f || (R148Drive.Starting && R148Drive.RadioLevel <= 0);
        public static float Needle => Testing ? Mathf.Clamp01(R148Drive.Sweep) : 0;
        public static Vector4 Readout(float kmh,float revs,int gear,float trip)
        {
            if(!Testing)return new Vector4(kmh,revs,gear,trip);
            float t=Needle;
            // An all-segment test on LCDs is distinct from a speed reading.
            bool segments=t>.52f;
            return new Vector4(segments?888:0,t,segments?8:0,trip);
        }
    }

    // R14.39. One per fitted cluster. Read the calibrated mechanical linkage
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

    // Authored illuminated markings use ordinary URP submaterials. Preserve
    // their per-slot overrides, and put them back when the self-test ends.
    internal sealed class R148Backlights
    {
        sealed class Slot
        {
            public Renderer renderer;
            public int index;
            public Material material;
            public MaterialPropertyBlock original, working;
        }
        static readonly int Base=Shader.PropertyToID("_BaseColor");
        static readonly int Diffuse=Shader.PropertyToID("_Color");
        static readonly int Glow=Shader.PropertyToID("_EmissionColor");
        readonly List<Slot> slots=new List<Slot>();
        float last=1;
        public void Add(Renderer r,int index)
        {
            if(!r)return;
            var all=r.sharedMaterials;
            if(index>=all.Length||!all[index])return;
            slots.Add(new Slot{renderer=r,index=index,material=all[index]});
        }
        public void Apply(float light)
        {
            if(light==last)return;
            foreach(var s in slots)
            {
                if(!s.renderer||!s.material)continue;
                if(light>=1)
                {
                    s.renderer.SetPropertyBlock(s.original==null||s.original.isEmpty?null:s.original,s.index);
                    continue;
                }
                if(last>=1)
                {
                    if(s.original==null){s.original=new MaterialPropertyBlock();s.working=new MaterialPropertyBlock();}
                    s.renderer.GetPropertyBlock(s.original,s.index);
                    s.renderer.GetPropertyBlock(s.working,s.index);
                    if(s.working.isEmpty)s.renderer.GetPropertyBlock(s.working);
                }
                Tint(s,Base,Mathf.Lerp(.036f,1,light));
                Tint(s,Diffuse,Mathf.Lerp(.036f,1,light));
                Tint(s,Glow,light);
                s.renderer.SetPropertyBlock(s.working,s.index);
            }
            last=light;
        }
        static void Tint(Slot s,int id,float amount)
        {
            if(!s.material.HasProperty(id))return;
            Color c=s.material.GetColor(id);
            s.working.SetColor(id,new Color(c.r*amount,c.g*amount,c.b*amount,c.a));
        }
    }

    [DefaultExecutionOrder(1900)]
    public sealed class R10Cluster:MonoBehaviour
    {
        PG.CarController car;
        Mesh mesh;
        Material dial,shift;
        Rigidbody body;
        MeshRenderer screen;
        XrViewDirector cameras;
        float rpm;
        R179Readout instruments;
        R13Cockpit linkage;
        readonly R148Backlights lights=new R148Backlights();
        public void Fit(PG.CarController driver,XrViewDirector view){
            car=driver;body=car.GetComponent<Rigidbody>();cameras=view;
            var points=new List<Vector3>();var uvs=new List<Vector2>();var faces=new List<int>();
            void Quad(Vector3 bottomLeft,Vector3 bottomRight,Vector3 topRight,Vector3 topLeft,int kind){
                int i=points.Count;
                points.AddRange(new[]{bottomLeft,bottomRight,topRight,topLeft});
                var offset=Vector2.right*(kind*2);
                uvs.AddRange(new[]{offset,offset+Vector2.right,offset+Vector2.one,offset+Vector2.up});
                faces.AddRange(new[]{i,i+2,i+1,i,i+3,i+2});
            }
            void Instrument(Vector3 center,float width,float height,float slope,int face,bool housing){
                var right=Vector3.right*(width*.5f);
                var up=new Vector3(0,1,slope)*(height*.5f);
                var a=center-right-up;
                var b=center+right-up;
                var c=center+right+up;
                var d=center-right+up;
                Quad(a,b,c,d,face);
                if(!housing)return;

                var foot=new Vector3(0,-.009f,.077f);
                var shoulder=new Vector3(0,-.016f,.051f);
                Quad(d,c,c+shoulder,d+shoulder,2);
                Quad(b,b+foot,c+shoulder,c,2);
                Quad(a+foot,a,d,d+shoulder,2);
                Quad(a+foot,b+foot,b,a,2);
                Quad(b+foot,a+foot,d+shoulder,c+shoulder,2);
            }
            Instrument(new Vector3(-.382f,.8746f,.147f),.084f,.084f,-.16f,0,false);
            Instrument(new Vector3(-.126f,.895f,.116f),.108f,.047f,.44f,1,true);

            mesh=new Mesh{name="812 instrument faces"};
            mesh.SetVertices(points);mesh.SetUVs(0,uvs);mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals();mesh.UploadMeshData(true);
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            screen=gameObject.AddComponent<MeshRenderer>();
            dial=new Material(Resources.Load<Shader>("R10Dial"));screen.sharedMaterial=dial;
            screen.shadowCastingMode=ShadowCastingMode.Off;screen.receiveShadows=false;
            foreach(var filter in driver.GetComponentsInChildren<MeshFilter>()){
                if(filter.name=="Instrument_Recess")lights.Add(filter.GetComponent<Renderer>(),3);
                if(filter.name=="Wheel_Switches"||filter.name=="Transmission_Buttons"||filter.name=="Turbine_Trim")
                    lights.Add(filter.GetComponent<Renderer>(),4);
                if(filter.name!="Wheel_Lacing"||filter.sharedMesh.subMeshCount<5)continue;
                var bounds=filter.sharedMesh.GetSubMesh(4).bounds;
                var r=filter.GetComponent<MeshRenderer>();
                if(!r||r.sharedMaterials.Length<5)continue;
                shift=new Material(dial){name="Progressive shift lights"};
                shift.SetVector("_Shift",new Vector4(1,bounds.min.x,1/Mathf.Max(.0001f,bounds.size.x),0));
                var materials=r.sharedMaterials;materials[4]=shift;r.sharedMaterials=materials;
            }
        }
        void LateUpdate(){
            if(!screen||!car)return;
            screen.enabled=cameras&&(cameras.DesktopCockpit||cameras.XrActive);
            if(!screen.enabled)return;
            if(!linkage&&R10Fleet.Instance)linkage=R10Fleet.Instance.GetComponent<R13Cockpit>();
            rpm=linkage&&linkage.BoundTo(car)?linkage.Tachometer:
                Mathf.Lerp(rpm,Mathf.Clamp01(car.EngineRPM/Mathf.Max(1,car.MaxRPM)),1-Mathf.Exp(-Time.deltaTime*22f));
            lights.Apply(R148Instruments.Level);
            var value=R148Instruments.Readout(body.velocity.magnitude*3.6f,rpm,car.CurrentGear,0);
            dial.SetVector("_Data",value);
            var signal=instruments.Apply(car,linkage,dial);
            if(shift){
                // The strip only consumes y. Keep the calibrated face needle independent.
                value.y=signal.x;
                shift.SetVector("_Data",value);
            }
        }
        void OnDisable()=>lights.Apply(1);
        void OnDestroy(){if(mesh)Destroy(mesh);if(dial)Destroy(dial);if(shift)Destroy(shift);}
    }

    [DefaultExecutionOrder(1910)]
    public sealed class R10Exhaust:MonoBehaviour
    {
        AudioSource pulse,lift;
        AudioEchoFilter echo,pipe;
        AudioClip crack;
        R09Soundscape mix;
        PG.CarController car;
        float throttle,next;

        int previousOverruns;
        public int Overruns=>mix&&mix.CustomMotor?mix.CustomMotor.Backfires:previousOverruns;
        public void Attach(PG.CarController driver,R09Soundscape sound){
            if(!pulse){
                AudioSource Source(string key){
                    var g=new GameObject(key);
                    g.transform.SetParent(transform,false);
                    var a=g.AddComponent<AudioSource>();a.spatialBlend=0;a.volume=0;a.priority=78;
                    a.clip=Resources.Load<AudioClip>(key);a.playOnAwake=false;return a;
                }
                pulse=Source("R10Pulse");pulse.loop=true;
                lift=Source("R10Lift");
                echo=lift.gameObject.AddComponent<AudioEchoFilter>();echo.delay=137;echo.decayRatio=.36f;
                echo.wetMix=0;echo.dryMix=1;
                pipe=pulse.gameObject.AddComponent<AudioEchoFilter>();pipe.delay=89;pipe.decayRatio=.26f;
                pipe.wetMix=0;pipe.dryMix=1;
                crack=Resources.Load<AudioClip>("R11Cough");
            }
            mix=sound;car=driver;throttle=0;next=Time.time+.6f;

            pulse.Stop();lift.Stop();pulse.volume=0;
        }
        void LateUpdate(){
            if(!car||!mix||!pulse)return;
            if(mix.CustomMotor){
                if(pulse.isPlaying)pulse.Stop();
                if(lift.isPlaying)lift.Stop();
                return;
            }
            var mode=mix.Timbre;
            bool combustion=mode=="Hammer8"||mode=="Velvet12"||mode=="Tour6";
            if(!combustion){if(pulse.isPlaying)pulse.Stop();return;}
            float gas=car.CarControl==null?0:Mathf.Clamp01(car.CarControl.Acceleration);
            float rev=car.EngineRPM;float rpm=Mathf.InverseLerp(670,6800,rev);
            float gain=mix.FXLevel*(mix.Cabin?.6f:1f)*(1-mix.Duck*.75f);
            bool tunnel=mix.Zone==R09Zone.Karst||mix.Zone==R09Zone.Ocean;
            echo.wetMix=Mathf.MoveTowards(echo.wetMix,tunnel?.28f:0,Time.deltaTime*.8f);
            pipe.wetMix=echo.wetMix*(mix.Cabin?.48f:.68f);
            float target=rev<450?0:gain*(mode=="Hammer8"?.42f:.185f)*(.59f+gas*.41f);
            pulse.pitch=Mathf.Lerp(pulse.pitch,Mathf.Clamp(.59f+rev/3850,.65f,2.3f),Time.deltaTime*11);
            pulse.volume=Mathf.MoveTowards(pulse.volume,target,Time.deltaTime*.8f);
            if(!pulse.isPlaying&&target>.002f)pulse.Play();
            if(target==0&&pulse.volume==0&&pulse.isPlaying)pulse.Stop();
            if(throttle>.55f&&gas<.21f&&rpm>.43f&&Time.time>next&&mix.Speed>8&&gain>.02f){
                lift.pitch=.81f+.38f*rpm;lift.volume=.32f*gain;
                lift.Play();
                if(crack&&rpm>.62f&&gas<.09f)lift.PlayOneShot(crack,.49f);
                next=Time.time+2.7f;previousOverruns++;
            }
            throttle=Mathf.Lerp(throttle,gas,Time.deltaTime*10);
        }
    }
}
