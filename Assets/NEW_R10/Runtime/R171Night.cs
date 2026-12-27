using UnityEngine;
using UnityEngine.Rendering;

namespace VRRacing.Desktop
{
    // NEW R14.31. One lighting state for both eyes, the external view and mirrors.
    // One additive batch for all halation. Receivers sample world-space emitters.
    [DefaultExecutionOrder(2060)]
    public sealed class R171Night : MonoBehaviour
    {
        public static R171Night Current {get;private set;}
        public float Strength {get;private set;}
        public int Lamps {get;private set;}
        public int Cars {get;private set;}
        public int Draws=>draw&&draw.enabled?1:0;
        public float BrakePeak {get;private set;}
        public static Vector3 Cabin {get;private set;}
        static readonly int Grade=Shader.PropertyToID("_R171Night");
        static readonly int Points=Shader.PropertyToID("_R171P");
        static readonly int Colors=Shader.PropertyToID("_R171C");
        const int Limit=10, Count=Limit+14+6;
        R159RoadLight player;
        readonly Vector4[] points=new Vector4[Count],colors=new Vector4[Count];
        // Rear lighting is temporary. Restore the exact primary-camera light
        // list without sorting the same fixtures and transforming 7 cars twice.
        readonly Vector4[] cockpitP=new Vector4[Count],cockpitC=new Vector4[Count];
        Vector4 cockpitGrade;
        Vector3 cockpitPos,cockpitAxis,cockpitBounce;
        int cockpitCars,cockpitFrame=-1;
        Camera owner;
        readonly float[] ranks=new float[Limit];
        readonly R163Models[] bodies=new R163Models[7];
        MeshRenderer draw;
        Mesh mesh;
        Material mat;
        XrViewDirector director;
        Light key;
        float intensity,ambient,probes;
        Color fog;
        bool held;
        // Sampled from R10Places street lamps (tag 6) and shop lettering (36).
        static readonly Vector4[] Fixtures={
            new Vector4(1240.997f,9.197f,345.437f,1),
            new Vector4(1296.258f,9.197f,374.308f,1),
            new Vector4(1280.288f,9.197f,315.883f,1),
            new Vector4(1329.558f,9.197f,331.054f,1),
            new Vector4(1307.821f,9.197f,354.526f,1),
            new Vector4(1338.065f,9.197f,365.728f,1),
            new Vector4(1354.586f,9.197f,410.837f,1),
            new Vector4(1362.571f,9.197f,358.598f,1),
            new Vector4(1423.602f,9.197f,427.122f,1),
            new Vector4(1379.588f,9.197f,409.374f,1),
            new Vector4(1458.328f,9.197f,472.036f,1),
            new Vector4(1387.413f,9.197f,448.285f,1),
            new Vector4(1448.546f,9.197f,499.749f,1),
            new Vector4(1454.316f,9.197f,431.766f,1),
            new Vector4(1522.532f,9.197f,383.032f,1),
            new Vector4(1577.449f,9.197f,351.169f,1),
            new Vector4(1553.527f,9.197f,266.293f,1),
            new Vector4(1523.146f,5.220f,412.407f,2),
            new Vector4(1525.654f,5.220f,412.922f,2),
            new Vector4(1449.335f,5.220f,507.491f,2),
            new Vector4(1451.870f,5.220f,507.133f,2),
            new Vector4(1507.560f,5.220f,453.815f,2),
            new Vector4(1507.560f,5.220f,451.255f,2),
            new Vector4(1490.947f,5.220f,438.609f,2),
            new Vector4(1490.947f,5.220f,436.049f,2),
            new Vector4(1525.947f,5.220f,429.060f,2),
            new Vector4(1528.507f,5.220f,429.060f,2),
            new Vector4(1429.047f,5.220f,427.892f,2),
            new Vector4(1429.047f,5.220f,425.332f,2),
            new Vector4(1430.793f,5.220f,509.759f,2),
            new Vector4(1433.299f,5.220f,509.234f,2),
            new Vector4(1446.001f,5.220f,472.319f,2),
            new Vector4(1443.441f,5.220f,472.319f,2),
            new Vector4(1383.728f,5.220f,344.018f,2),
            new Vector4(1381.660f,5.220f,345.528f,2),
            new Vector4(1366.498f,5.220f,274.441f,2),
            new Vector4(1363.938f,5.220f,274.441f,2),
            new Vector4(1544.738f,5.220f,227.690f,2),
            new Vector4(1542.178f,5.220f,227.690f,2),
            new Vector4(1307.283f,5.220f,429.407f,2),
            new Vector4(1307.283f,5.220f,426.847f,2),
            new Vector4(1277.236f,5.220f,444.311f,2),
            new Vector4(1279.796f,5.220f,444.311f,2),
            new Vector4(1249.267f,5.220f,494.414f,2),
            new Vector4(1249.267f,5.220f,491.854f,2),
            new Vector4(1306.587f,5.220f,446.467f,2),
            new Vector4(1309.147f,5.220f,446.467f,2),
            new Vector4(1480.922f,5.220f,365.479f,2),
            new Vector4(1478.540f,5.220f,366.416f,2),
            new Vector4(1442.532f,5.220f,347.615f,2),
            new Vector4(1442.532f,5.220f,345.055f,2),
            new Vector4(1492.353f,5.220f,365.489f,2),
            new Vector4(1489.793f,5.220f,365.489f,2),
            new Vector4(1468.768f,5.220f,377.807f,2),
            new Vector4(1466.540f,5.220f,379.069f,2),
            new Vector4(1448.766f,5.220f,306.634f,2),
            new Vector4(1448.766f,5.220f,304.074f,2),
            new Vector4(1499.627f,5.220f,285.204f,2),
            new Vector4(1499.627f,5.220f,287.764f,2),
            new Vector4(1230.470f,5.220f,400.835f,2),
            new Vector4(1227.910f,5.220f,400.835f,2),
            new Vector4(1237.231f,5.220f,327.321f,2),
            new Vector4(1237.231f,5.220f,329.881f,2),
            new Vector4(1278.346f,5.220f,306.138f,2),
            new Vector4(1275.786f,5.220f,306.138f,2),
            new Vector4(1312.724f,5.220f,296.553f,2),
            new Vector4(1310.164f,5.220f,296.553f,2),
            new Vector4(1415.713f,5.220f,460.634f,2),
            new Vector4(1417.855f,5.220f,459.232f,2),
            new Vector4(1240.700f,5.692f,373.037f,5),
            new Vector4(1237.106f,5.688f,347.608f,4),
            new Vector4(1233.152f,5.692f,381.397f,3),
            new Vector4(1240.403f,5.693f,525.086f,3),
            new Vector4(1336.114f,5.692f,302.618f,4),
            new Vector4(1256.000f,5.692f,309.102f,5),
            new Vector4(1301.222f,5.688f,365.057f,5),
            new Vector4(1268.399f,5.688f,308.654f,3),
            new Vector4(1248.487f,5.689f,322.461f,4),
            new Vector4(1298.720f,5.689f,437.911f,3),
            new Vector4(1266.663f,5.693f,392.495f,3),
            new Vector4(1326.640f,5.692f,427.012f,5),
            new Vector4(1255.225f,5.688f,446.645f,3),
            new Vector4(1259.511f,5.693f,469.096f,3),
            new Vector4(1250.879f,5.689f,501.168f,3),
            new Vector4(1350.467f,5.688f,285.737f,3),
            new Vector4(1364.304f,5.692f,284.413f,5),
            new Vector4(1366.196f,5.692f,353.673f,5),
            new Vector4(1432.971f,5.692f,362.850f,3),
            new Vector4(1422.764f,5.688f,365.410f,4),
            new Vector4(1374.953f,5.692f,471.356f,4),
            new Vector4(1375.121f,5.692f,457.210f,4),
            new Vector4(1428.104f,5.688f,441.019f,5),
            new Vector4(1408.882f,5.688f,389.477f,5),
            new Vector4(1382.042f,5.688f,444.571f,5),
            new Vector4(1389.525f,5.689f,423.935f,5),
            new Vector4(1385.689f,5.692f,490.223f,5),
            new Vector4(1418.876f,5.688f,509.868f,3),
            new Vector4(1395.844f,5.688f,497.398f,3),
            new Vector4(1437.285f,5.688f,526.255f,5),
            new Vector4(1500.633f,5.688f,272.242f,4),
            new Vector4(1443.882f,5.692f,316.840f,5),
            new Vector4(1456.950f,5.606f,388.567f,3),
            new Vector4(1503.790f,5.693f,464.158f,5),
            new Vector4(1498.448f,5.689f,474.492f,4),
            new Vector4(1479.231f,5.688f,494.807f,5),
            new Vector4(1465.297f,5.692f,501.979f,3),
            new Vector4(1565.812f,5.688f,267.830f,5),
        };
        void Start(){
            Current=this;
            director=FindObjectOfType<XrViewDirector>();
            R172Reflections.Bind(director);
            var shader=Resources.Load<Shader>("R171Glow");
            if(!shader||!shader.isSupported)return;
            mesh=new Mesh{name="R171 lens and spray glow"};
            Vector3[] v=new Vector3[Count*4];int[] t=new int[Count*6];
            for(int i=0;i<Count;i++){
                int a=i*4,b=i*6;
                v[a]=new Vector3(-1,-1,i);v[a+1]=new Vector3(1,-1,i);
                v[a+2]=new Vector3(1,1,i);v[a+3]=new Vector3(-1,1,i);
                t[b]=a;t[b+1]=a+1;t[b+2]=a+2;t[b+3]=a;t[b+4]=a+2;t[b+5]=a+3;
            }
            mesh.vertices=v;mesh.triangles=t;
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*226);
            mesh.UploadMeshData(true);
            mat=new Material(shader){name="R171 wet night"};
            var g=new GameObject("R171 emitters");
            g.transform.SetParent(transform,false);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            draw=g.AddComponent<MeshRenderer>();draw.enabled=false;
            draw.sharedMaterial=mat;draw.shadowCastingMode=ShadowCastingMode.Off;
            draw.receiveShadows=false;draw.lightProbeUsage=LightProbeUsage.Off;
            draw.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
        void Restore(){
            if(draw)draw.enabled=false;
            if(held){
                if(key)key.intensity=intensity;
                RenderSettings.fogColor=fog;
                RenderSettings.ambientIntensity=ambient;
                RenderSettings.reflectionIntensity=probes;
            }
            held=false;Cabin=Vector3.zero;cockpitFrame=-1;owner=null;
            Strength=0;Cars=Lamps=0;
            Shader.SetGlobalVector(Grade,Vector4.zero);
        }
        void LateUpdate(){
            float strength=R171Event.City;
            if(!director||!director.ActiveCamera||strength<=0){
                if(held)Restore();return;
            }
            if(!held){
                key=RenderSettings.sun;
                if(!key)foreach(var lamp in FindObjectsOfType<Light>()){
                    if(lamp.type==LightType.Directional&&lamp.isActiveAndEnabled&&
                        lamp.gameObject.scene==gameObject.scene&&(!key||lamp.intensity>key.intensity))key=lamp;
                }
                if(key)intensity=key.intensity;
                fog=RenderSettings.fogColor;
                ambient=RenderSettings.ambientIntensity;
                probes=RenderSettings.reflectionIntensity;
                held=true;
            }
            Strength=strength;
            if(key)key.intensity=intensity*(1-.9f*strength);
            RenderSettings.ambientIntensity=ambient*(1-.73f*strength);
            RenderSettings.reflectionIntensity=probes*(1-.74f*strength);
            RenderSettings.fogColor=Color.Lerp(fog,new Color(.085f,.137f,.216f),strength);
            FromCamera(director.ActiveCamera);
        }
        public void ReturnEye(){
            if(!held||!director||!director.ActiveCamera)return;
            Camera c=director.ActiveCamera;
            if(cockpitFrame!=Time.frameCount||owner!=c||director.XrActive||
               c.transform.position!=cockpitPos||c.transform.forward!=cockpitAxis){FromCamera(c);return;}
            Lamps=(int)cockpitGrade.y;Cars=cockpitCars;Cabin=cockpitBounce;
            if(draw)draw.transform.position=cockpitPos;
            Shader.SetGlobalVectorArray(Points,cockpitP);
            Shader.SetGlobalVectorArray(Colors,cockpitC);
            Shader.SetGlobalVector(Grade,cockpitGrade);
        }
        public void FromCamera(Camera camera){
            if(!held||!camera||!director||Strength<=0)return;
            float strength=Strength;
            bool eco=R160Quality.Tier==0||director.XrActive;
            var eye=camera.transform;
            var pos=eye.position;
            if(draw){draw.transform.position=pos;draw.enabled=true;}
            int max=eco?6:Limit;
            Lamps=0;Cars=0;
            for(int i=0;i<Count;i++){points[i]=colors[i]=Vector4.zero;if(i<Limit)ranks[i]=9900;}
            var forward=eye.forward;
            foreach(var f in Fixtures){
                Vector3 r=(Vector3)f-pos;
                float sq=r.sqrMagnitude;
                if(sq>6400)continue;
                float view=Mathf.Clamp01(.28f+Vector3.Dot(forward,r)/Mathf.Sqrt(sq+.01f));
                float cost=sq*(2.55f-1.97f*view)*(f.w==1?.29f:f.w==2?1.34f:.37f);
                if(cost>=ranks[max-1])continue;
                int k=max-1;
                while(k>0&&cost<ranks[k-1]){
                    ranks[k]=ranks[k-1];points[k]=points[k-1];k--;
                }
                ranks[k]=cost;points[k]=f;
                Lamps=Mathf.Min(max,Lamps+1);
            }
            Vector3 bounce=Vector3.zero;
            for(int i=0;i<Lamps;i++){
                var f=points[i];
                Vector3 c=f.w==1?new Vector3(1,.625f,.268f):f.w==2?new Vector3(1,.408f,.137f):
                    f.w==3?new Vector3(.041f,.805f,1):f.w==4?new Vector3(1,.081f,.285f):new Vector3(1,.342f,.063f);
                float sq=((Vector3)f-pos).sqrMagnitude;
                float fade=(1-Mathf.InverseLerp(1700,6400,sq))*(1-.96f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.69f*ranks[max-1],ranks[max-1],ranks[i])));
                colors[i]=new Vector4(c.x,c.y,c.z,fade);
                bounce+=c*(fade/(18+sq));
            }
            Cabin=bounce*strength;
            var race=R162Rivals.Current;
            int at=Limit;
            if(race)for(int i=0;i<race.Count&&i<7;i++){
                var root=race.DriverRoot(i);
                if(!root||!root.gameObject.activeInHierarchy)continue;
                var delta=pos-root.position;
                if(delta.sqrMagnitude>(eco?2304:5184))continue;
                var m=bodies[i];
                if(!m||m.transform!=root){m=bodies[i]=root.GetComponent<R163Models>();if(!m)continue;}
                var axis=root.forward;
                float facing=Vector3.Dot(axis,delta.normalized);
                bool front=facing>0;
                Vector3 offsets;
                switch(m.Slot){
                    case 0:offsets=front?new Vector3(.75f,.69f,2.17f):new Vector3(.62f,.89f,-2.25f);break;
                    case 1:offsets=front?new Vector3(.64f,.71f,2.39f):new Vector3(.42f,.83f,-2.46f);break;
                    case 5:offsets=front?new Vector3(.59f,.66f,2.24f):new Vector3(.72f,.86f,-2.11f);break;
                    case 9:offsets=front?new Vector3(.62f,.50f,2.10f):new Vector3(.44f,.74f,-2.08f);break;
                    default:offsets=front?new Vector3(.53f,.66f,2.17f):new Vector3(.59f,.86f,-2.25f);break;
                }
                float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.09f,.61f,Mathf.Abs(facing)));
                weight*=1-Mathf.InverseLerp(1120,eco?2304:5184,delta.sqrMagnitude);
                float brake=m.Brake;
                BrakePeak=Mathf.Max(BrakePeak,brake);
                var center=root.position+axis*offsets.z+root.up*(offsets.y+m.Spring);
                var arm=root.right*offsets.x;
                for(int j=0;j<2;j++){
                    var q=center+(j==0?-arm:arm);
                    points[at]=new Vector4(q.x,q.y,q.z,front?7:6);
                    colors[at++]=front?new Vector4(.69f,.84f,1,weight):new Vector4(1,.019f,.006f,weight*(.59f+1.14f*brake));
                }
                Cars++;
            }
            // The real player lights use the same mesh poses and switch circuits.
            // Each view rejects back-facing projectors, including a cockpit eye.
            var own=R169Thermal.Current;
            if(own&&(!player||player.transform!=own.transform))player=own.GetComponent<R159RoadLight>();
            if(own&&player&&player.isActiveAndEnabled&&player.Model==0){
                for(int j=0;j<6;j++){
                    bool head=j<2,outer=j>=4;
                    float sx=(j&1)==0?-1:1;
                    var local=head?new Vector3(.75f*sx,.65f,1.983f):
                        outer?new Vector3(.706f*sx,.847f,-2.135f):new Vector3(.553f*sx,.863f,-2.219f);
                    var q=own.transform.TransformPoint(local);
                    points[at]=new Vector4(q.x,q.y,q.z,head?8:9);
                    colors[at++]=head?new Vector4(.64f,.83f,1,player.Low*1.02f+player.High*1.38f):
                        new Vector4(1,.021f,.008f,player.Tail*.37f+player.Brake*.78f);
                }
            }
            Shader.SetGlobalVectorArray(Points,points);
            Shader.SetGlobalVectorArray(Colors,colors);
            var grade=new Vector4(strength,Lamps,at,eco?1:0);
            Shader.SetGlobalVector(Grade,grade);
            if(!director.XrActive&&camera==director.ActiveCamera){
                System.Array.Copy(points,cockpitP,Count);
                System.Array.Copy(colors,cockpitC,Count);
                owner=camera;cockpitGrade=grade;cockpitBounce=Cabin;
                cockpitCars=Cars;cockpitPos=pos;cockpitAxis=forward;cockpitFrame=Time.frameCount;
            }
        }
        void OnDisable(){if(Current==this){R172Reflections.Dispose();Restore();Current=null;}}
        void OnDestroy(){if(mat)Destroy(mat);if(mesh)Destroy(mesh);}
    }
}
