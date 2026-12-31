using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace VRRacing.Desktop
{
    [DefaultExecutionOrder(1850)]
    public sealed class R09Detail : MonoBehaviour
    {
        struct Piece
        {
            public Renderer renderer;
            public Vector3 center;
            public float away,back;
            public bool hidden;
            public bool additive;
            public bool reefAsleep;
        }

        // NEW R14.54. The ocean scene removes the source LODGroup and three
        // children from each plant. Only the surviving LOD1 renderer is in
        // this distance table. Store its index, never a second visibility
        // policy. Leave all colliders and GameObjects exactly as authored.
        readonly List<int> plants=new List<int>(960);
        int plantCursor,parked,returned,hardWake,wakePeak,livePeak;
        internal static int ReefRegistered=>active?active.plants.Count:0;
        internal static int ReefParked=>active?active.parked:0;
        internal static int ReefWoken=>active?active.returned:0;
        internal static int ReefUrgent=>active?active.hardWake:0;
        internal static int ReefWakePeak=>active?active.wakePeak:0;
        internal static int ReefLivePeak=>active?active.livePeak:0;
        int early,awakened;
        static bool SinglePlant(MeshRenderer r){
            string name=r.name;
            if(!name.EndsWith("_LOD1",StringComparison.Ordinal)||
               !(name.StartsWith("SM_Kelp_",StringComparison.Ordinal)||
                 name.StartsWith("SM_SeaSponge_Group_",StringComparison.Ordinal)))return false;
            var parent=r.transform.parent;
            return parent&&!parent.TryGetComponent<LODGroup>(out _);
        }
        void ParkDistant(Vector3 eye,float rangeSq){
            // No extra traversals of the scene hierarchy. A closed parent
            // allows cheap flag writes. Retire at most one live renderer.
            int n=plants.Count,limit=Math.Min(24,n),cold=12,hot=0;
            while(limit-->0){
                if(plantCursor>=n)plantCursor=0;
                int index=plants[plantCursor++];
                var it=parts[index];
                // Recheck the current distance, with a small outside margin
                // to prevent toggles while stopped at the hysteresis boundary.
                if(!it.hidden||it.reefAsleep||
                   (eye-it.center).sqrMagnitude<=it.away*rangeSq*1.12f)continue;
                var r=it.renderer;
                if(!r||!r.enabled||!r.forceRenderingOff)continue;
                bool live=r.gameObject.activeInHierarchy;
                r.enabled=false;
                it.reefAsleep=true;parts[index]=it;parked++;
                if(live){livePeak=Math.Max(livePeak,++hot);break;}
                if(--cold<=0)break;
            }
        }
        void Wake(ref Piece it,bool mandatory){
            it.reefAsleep=false;
            if(!it.renderer)return;
            it.renderer.enabled=true;
            returned++;
            if(mandatory)hardWake++;else early++;
            wakePeak=Math.Max(wakePeak,++awakened);
        }
        readonly List<Piece> parts=new List<Piece>(10560);
        // R14.28. A block may skip distance tests only when the entire
        // static group is already culled and even the largest quality
        // radius cannot reach the camera. Restore/popup rules stay local.
        // R14.38. Shorter contiguous blocks keep far groups asleep even if
        // one adjacent street or coral cluster is visible. No reordering.
        const int Block = 8;
        // NEW R14.41. Fold the padded bounds once on registration, keeping
        // timed scans in managed code even when checking both sides of a gate.
        struct Cluster {
            public Vector3 lower,upper;
            public int sleeping,count;
            public bool Contains(Vector3 p){
                return p.x>=lower.x&&p.x<=upper.x&&p.z>=lower.z&&p.z<=upper.z&&
                       p.y>=lower.y&&p.y<=upper.y;
            }
        }
        readonly List<Cluster> clusters=new List<Cluster>(1320);
        void Include(Vector3 p, float radius) {
            int at=parts.Count/Block;
            var pad=Vector3.one*(1.105f*radius);
            if(at==clusters.Count)clusters.Add(new Cluster{lower=p-pad,upper=p+pad,count=1});
            else {
                var c=clusters[at];
                c.lower=Vector3.Min(c.lower,p-pad);
                c.upper=Vector3.Max(c.upper,p+pad);
                c.count++;
                clusters[at]=c;
            }
        }
        readonly List<Renderer> cockpitOnly=new List<Renderer>(), exteriorOnly=new List<Renderer>();
        readonly HashSet<Mesh> visited=new HashSet<Mesh>();
        readonly List<R09Footprint> footprints=new List<R09Footprint>();
        readonly HashSet<int> included=new HashSet<int>();
        R09AudioBank bank;
        XrViewDirector view;
        R09Soundscape audioDirector;
        int startIndex,mode=-1;
        bool inFinale;
        int portalScan;
        // NEW R14.40. A committed gate has two visible neighbourhoods until the cut.
        // Share the normal cursor. Don't enable distant props by scanning all 10k at once.
        static R09Detail active;
        Vector3 destination;
        float until;
        int prepared,arrivalCount;
        internal static void PrepareArrival(Vector3 point,float seconds){
            if(!active || !active.isActiveAndEnabled)return;
            active.destination=point;
            active.until=Time.time+Mathf.Max(0,seconds)+.25f;
            active.prepared=active.arrivalCount=0;
        }
        Vector3 last;
        public int VisualMeshes => visited.Count;
        public int Registrations => parts.Count;
        public int Hidden {get;private set;}
        public int LodGroups {get;private set;}
        public int ShadowSavings {get;private set;}
        public int Footprints => footprints.Count;

        public void Prepare(R09AudioBank settings,XrViewDirector cameras)
        {
            active=this;bank=settings;view=cameras;audioDirector=GetComponent<R09Soundscape>();
            SceneManager.sceneLoaded+=Loaded;
            for(int i=0;i<SceneManager.sceneCount;i++)Loaded(SceneManager.GetSceneAt(i),LoadSceneMode.Additive);
        }
        static bool Detail(string name) => name=="Turbine_Trim"||name=="Fascia_Speakers"||name=="Wheel_Switches"||
            name=="Shift_Blades"||name=="Wheel_Lacing"||name=="Transmission_Buttons"||name=="Door_Controls"||
            name=="Pedals_Buckles"||name.StartsWith("ThumbKeys")||name.StartsWith("Dials")||name.StartsWith("Console_");
        static bool InsideWheel(string n)=>n.StartsWith("rear_brakes")||n.StartsWith("front_discs")||
            n.StartsWith("Wheel_F")||n.StartsWith("Wheel_RL")||n.StartsWith("Wheel_RR");
        public void Bind(PG.CarController car)
        {
            Restore(cockpitOnly);Restore(exteriorOnly);mode=-1;
            if(!car)return;
            var r=car.GetComponent<R09Footprint>();
            if(!r){r=car.gameObject.AddComponent<R09Footprint>();r.Setup(bank,false,0);}
            footprints.RemoveAll(item=>!item||(!item.gameObject.activeInHierarchy&&!item.name.StartsWith("AI Car ")));
            if(!footprints.Contains(r))footprints.Add(r);
            foreach(var f in car.GetComponentsInChildren<MeshFilter>(true)){
                if(!f.sharedMesh||!f.TryGetComponent<MeshRenderer>(out var mr)||!mr.enabled||mr.forceRenderingOff)continue;
                string key=f.sharedMesh.name;
                if(Detail(f.name))cockpitOnly.Add(mr);
                else if(InsideWheel(key)||InsideWheel(f.name))exteriorOnly.Add(mr);
            }
        }
        static void Restore(List<Renderer> items)
        {
            foreach(var r in items)if(r)r.forceRenderingOff=false;
            items.Clear();
        }
        void Loaded(Scene s,LoadSceneMode _)
        {
            if(!s.isLoaded||!included.Add(s.handle))return;
            bool ocean=s.name=="Ocean_Tunnel_Track";
            var work=Register(s,ocean);
            if(ocean||s.name=="Bridge_Standalone")StartCoroutine(work);
            else while(work.MoveNext()){}
        }
        System.Collections.IEnumerator Register(Scene s,bool ocean)
        {
            // The reef batches remain inactive for the whole bridge crossing.
            // Spread their bookkeeping over that interval. Populate immediately
            // on direct entry below the waterline or a teleport into that area.
            double started=R161Trace.Now;
            // Both additive scenes have an approach window. Keep activation light.
            bool span=s.name=="Bridge_Standalone";
            float edge=span?-1400:-3700;
            bool stagger=(ocean||span)&&view&&view.ActiveCamera&&view.ActiveCamera.transform.position.x>edge;
            if(stagger)yield return null;
            if(!s.isLoaded)yield break;
            var roots=s.GetRootGameObjects();
            bool additive=ocean||s.name=="Bridge_Standalone";
            int chunk=0;
            foreach(var g in roots){
                if(!g)continue;
                string n=g.name;
                if(n.StartsWith("AI Car ")){
                    var ground=g.GetComponent<R09Footprint>();
                    if(!ground)ground=g.AddComponent<R09Footprint>();
                    ground.Setup(bank,true,Mathf.Clamp(n[n.Length-1]-'1',0,2));
                    footprints.Add(ground);
                }
                bool forest=n=="NEW_R06_Forest"||n=="StoneForest_Pillars";
                bool mountain=n=="MountainWhitebox";
                bool city=n=="NEW_R05_City"||n=="CitySite_Buildings_Random"||n=="Sixpercentstreet";
                bool bridge=n=="NEW_R05_Bridge";
                bool reef=n=="NEW_R07_Reef"||n=="Ocean_Batch_CoralsAndShip"||n=="Ocean_Batch_ReefRocks";
                bool port=n=="NEW_R06_Finale";
                if(!forest&&!mountain&&!city&&!bridge&&!reef&&!port)continue;
                if(g.TryGetComponent<VRRacing.Desktop.R164Span>(out var spanLoad)){
                    while(spanLoad&&spanLoad.isActiveAndEnabled&&!spanLoad.Complete)yield return null;
                    if(!g)continue;
                }
                foreach(var l in g.GetComponentsInChildren<LODGroup>(true)){
                    if(stagger&&++chunk>=96){
                        chunk=0;yield return null;
                        if(!s.isLoaded)yield break;
                        stagger=view&&view.ActiveCamera&&view.ActiveCamera.transform.position.x>edge;
                    }
                    if(!l.enabled||l.lodCount<1)continue;
                    l.size*=port?.91f:mountain?.83f:bridge?.79f:forest?.81f:.87f;
                    LodGroups++;
                }
                bool nursery=ocean&&n=="Ocean_Batch_CoralsAndShip";
                foreach(var f in g.GetComponentsInChildren<MeshFilter>(true)){
                    if(stagger&&++chunk>=96){
                        chunk=0;
                        yield return null;
                        if(!s.isLoaded)yield break;
                        stagger=view&&view.ActiveCamera&&view.ActiveCamera.transform.position.x>edge;
                    }
                    if(!f)continue;
                    var mesh=f.sharedMesh;
                    if(!mesh||!f.TryGetComponent<MeshRenderer>(out var r)||!r.enabled||r.forceRenderingOff)continue;
                    visited.Add(mesh);
                    var b=r.bounds;
                    float size=b.extents.magnitude;
                    if(size<.001f||size>138||float.IsNaN(size))continue;
                    if((size<3.8f||reef||bridge&&size<16)&&r.shadowCastingMode==ShadowCastingMode.On){
                        r.shadowCastingMode=ShadowCastingMode.Off;ShadowSavings++;
                    }
                    // The finale already owns per-renderer visibility for both its weather and moving objects.
                    if(port)continue;
                    float distance=reef?Mathf.Clamp(size*19,76,267):
                        forest?Mathf.Clamp(size*37,100,565):
                        mountain?Mathf.Clamp(size*34,122,690):
                        city?Mathf.Clamp(size*32,150,790):Mathf.Clamp(size*39,182,1050);
                    distance+=size+25f;
                    Include(b.center,distance);
                    if(nursery&&SinglePlant(r))plants.Add(parts.Count);
                    parts.Add(new Piece{renderer=r,center=b.center,away=distance*distance,back=(distance-18)*(distance-18),additive=additive});
                }
            }
            if(span)R161Trace.End("bridge.detailFinished",started,parts.Count);
            if(ocean)R161Trace.End("ocean.detailFinished",started,parts.Count);
            Debug.Log($"R09 detail {s.name} meshes={VisualMeshes} culledByDistance={Registrations} lod={LodGroups} shadows={ShadowSavings}");
        }
        void LateUpdate()
        {
            if(!view||!view.ActiveCamera)return;
            int cameraMode=view.XrActive?2:(view.DesktopCockpit?1:0);
            if(cameraMode!=mode){
                foreach(var m in cockpitOnly)if(m)m.forceRenderingOff=cameraMode==0;
                foreach(var m in exteriorOnly)if(m)m.forceRenderingOff=cameraMode==1;
                mode=cameraMode;
            }
            bool night=audioDirector.Zone==R09Zone.Summit||audioDirector.Zone==R09Zone.Harbour;
            var p=view.ActiveCamera.transform.position;
            // NEW R14.62. Feed the existing distance table from the replay
            // lens, independent of the parked car and the tracked headset.
            if(R202View.Eye){
                p=R202View.Eye.transform.position;
                night=!R202Tape.Sand&&R202View.Stage==6;
            }
            // The finale owns its meshes. Distance pruning here concerns only
            // earlier zones, already hidden or outside the viewing distance.
            // Leave 'last' on the previous road and force a pass when returning.
            if(night){inFinale=true;return;}
            bool jump=inFinale||(p-last).sqrMagnitude>75*75;
            // Cover the existing two-frame blackout after the first portal.
            // The road and the car are not distance-managed by this pass.
            bool peakArrival=jump&&last.x>1100&&p.y>490&&p.z>930;
            if(jump)portalScan=0;
            inFinale=false;
            last=p;
            int n=parts.Count;
            if(n==0)return;
            early=awakened=0;
            int level=R160Quality.Tier;
            float rangeSq=level==0?.64f:level==2?1.21f:1;
            int steps=jump?n:Mathf.Min(n,Mathf.Max(level==0?336:420,n/(level==0?12:10)));
            bool approach=until>0&&Time.time<=until&&!jump;
            if(approach)prepared+=steps;
            bool covered=peakArrival&&Time.time<=until&&prepared>=n&&(p-destination).sqrMagnitude<625;
            if(jump){
                if(peakArrival)R161Trace.End(covered?"ridge.ready":"ridge.fallback",R161Trace.Now,arrivalCount);
                until=0;
            }
            if(covered){
                // The far city can sleep over ordinary passes. Keep the arrival
                // road and all physics on the original schedule.
                steps=Mathf.Min(n,Mathf.Max(420,n/10));
            }else if(peakArrival){
                steps=(n+1)/2;
                portalScan=n-steps;
            }else if(portalScan>0){
                steps=portalScan;portalScan=0;
            }
            // Read each block once, including partially registered tails
            // and portal half-passes. The cursor still visits precisely the
            // same pieces in the same frame at every PC and stereo tier.
            while(steps>0){
                if(startIndex>=n)startIndex=0;
                int cell=startIndex/Block;
                var cluster=clusters[cell];
                int end=Mathf.Min(startIndex+steps,cell*Block+cluster.count);
                steps-=end-startIndex;
                int asleep=cluster.sleeping;
                if(asleep==cluster.count && !cluster.Contains(p) && (!approach||!cluster.Contains(destination))){
                    startIndex=end;continue;
                }
                while(startIndex<end){
                    var it=parts[startIndex++];
                    float d=(p-it.center).sqrMagnitude;
                    if(approach&&!it.additive){
                        float target=(destination-it.center).sqrMagnitude;
                        if(it.hidden&&target<it.back*rangeSq&&d>=it.back*rangeSq)arrivalCount++;
                        d=Mathf.Min(d,target);
                    }
                    // Pre-register at most one hidden renderer in the original
                    // 18 m hysteresis band. A seek or a sudden quality change
                    // must never delay output, even when multiple plants wake.
                    if(it.reefAsleep&&early==0&&d<=it.away*rangeSq&&d>=it.back*rangeSq){
                        Wake(ref it,false);
                        parts[startIndex-1]=it;
                    }
                    if(it.hidden?d>=it.back*rangeSq:d<=it.away*rangeSq)continue;
                    if(!it.renderer)continue;
                    if(!it.hidden&&it.renderer.forceRenderingOff)continue;
                    if(it.reefAsleep)Wake(ref it,true);
                    it.hidden=!it.hidden;it.renderer.forceRenderingOff=it.hidden;
                    cluster.sleeping+=it.hidden?1:-1;
                    parts[startIndex-1]=it;
                }
                if(asleep!=cluster.sleeping){
                    Hidden+=cluster.sleeping-asleep;
                    clusters[cell]=cluster;
                }
            }
            if(plants.Count>0)ParkDistant(p,rangeSq);
        }
        void OnDisable(){
            foreach(int index in plants){
                var it=parts[index];
                if(!it.reefAsleep)continue;
                if(it.renderer)it.renderer.enabled=true;
                it.reefAsleep=false;
                parts[index]=it;
            }
        }
        void OnDestroy()
        {
            if(active==this)active=null;
            SceneManager.sceneLoaded-=Loaded;
            foreach(var p in parts)if(p.hidden&&p.renderer)p.renderer.forceRenderingOff=false;
            Restore(cockpitOnly);Restore(exteriorOnly);
        }
    }
}
