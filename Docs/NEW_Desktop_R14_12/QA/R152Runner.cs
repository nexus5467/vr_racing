#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;
using System.Collections;
using VRRacing.Desktop;
public class R152Runner:MonoBehaviour{
    string dir="../VRwork/R14/After152/";
    Camera cam;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run(){
        if(!SessionState.GetBool("R147QA",false))return;
        SessionState.EraseBool("R147QA");new GameObject().AddComponent<R152Runner>();
    }
    float startTime;
    void Update(){if(Time.realtimeSinceStartup-startTime>150)EditorApplication.Exit(5);}
    void Shot(string name){
        var rt=RenderTexture.GetTemporary(1440,810,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var prev=cam.targetTexture;var active=RenderTexture.active;
        cam.targetTexture=rt;cam.Render();
        RenderTexture.active=rt;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
        File.WriteAllBytes(dir+name+".jpg",tex.EncodeToJPG(94));Destroy(tex);
        cam.targetTexture=prev;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);
    }
    // Camera study used only for the lookbook. The game does not move the
    // viewer or substitute this camera for an HMD.
    IEnumerator Tour(R147Showroom hall){
        int frame=0;
        var tr=cam.transform;
        int[] ids={0,0,1,2,9,10,3,0};
        int[] duration={105,80,80,80,80,80,82,103};
        for(int k=0;k<ids.Length;k++){
            int id=ids[k];
            var root=hall.Book.cars[id].root;
            int ticks=duration[k];
            for(int j=-8;j<ticks;j++){
                float f=Mathf.Max(0,j)/(float)(ticks-1);
                float u=.6f*f+.4f*Mathf.SmoothStep(0,1,f);
                Vector3 from,to,target;float fov=48;
                switch(k){
                    case 0:
                        from=new Vector3(-2.57f,1.14f,4.32f);to=new Vector3(-1.08f,.971f,3.05f);target=new Vector3(-.46f,.725f,1.47f);fov=52;break;
                    case 1:
                        from=new Vector3(-1.11f,.92f,-3.1f);to=new Vector3(-.23f,.96f,-2.905f);target=new Vector3(-.61f,.9f,-2.1f);fov=37;break;
                    case 2:
                        from=new Vector3(.2f,.79f,3.62f);to=new Vector3(1.16f,.82f,3.13f);target=new Vector3(.62f,.68f,2.20f);fov=39;break;
                    case 3:
                        from=new Vector3(-1.18f,.85f,-3.41f);to=new Vector3(.3f,1.05f,-3.65f);target=new Vector3(0,.82f,-1.84f);fov=46;break;
                    case 4:
                        from=new Vector3(1.67f,.79f,3.8f);to=new Vector3(.38f,.56f,3.22f);target=new Vector3(.31f,.585f,1.95f);fov=45;break;
                    case 5:
                        from=new Vector3(.27f,1.04f,-3.17f);to=new Vector3(1.41f,1.11f,-3.26f);target=new Vector3(.54f,.92f,-2.11f);fov=36;break;
                    case 6:
                        from=new Vector3(-1.49f,1.15f,2.61f);to=new Vector3(-1.96f,.87f,3.73f);target=new Vector3(-.42f,.59f,1.28f);fov=51;break;
                    default:
                        from=new Vector3(-2.32f,1.08f,1.83f);to=new Vector3(-3.19f,1.5f,4.42f);target=new Vector3(-.23f,.696f,.54f);fov=52;break;
                }
                tr.position=root.TransformPoint(Vector3.Lerp(from,to,u));
                tr.LookAt(root.TransformPoint(0,.85f,0));
                if(j==-8){
                    for(int n=0;n<49;n++)hall.Arrival.Observe(-1,1f/30);
                    yield return new WaitForSecondsRealtime(.225f);
                }
                if(j<0)continue;
                hall.Arrival.Observe(j>10?id:-1,1f/30);
                tr.LookAt(root.TransformPoint(target));cam.fieldOfView=fov;
                yield return null;
                Shot("tour/T"+(frame++).ToString("D4"));
            }
            Debug.Assert(hall.Arrival.Unlocked==id,"camera study unlock "+id);
        }
        Debug.Log("STUDIO MOVIE frames="+frame);
    }
    IEnumerator Start(){
        Time.captureDeltaTime=1f/30;startTime=Time.realtimeSinceStartup;Directory.CreateDirectory(dir);
        yield return null; yield return null;
        var hall=FindObjectOfType<R147Showroom>();hall.enabled=false; GameObject.Find("Dock signage").SetActive(false);cam=hall.Eye;var tr=cam.transform;
        for(int i=0;i<12;i++){
            var c=hall.Book.cars[i];var t=c.root.GetChild(0);
            float s=(i==9||i==10)?1:-1;var label=i.ToString("00");
            // Fix the observation target while moving the inspection camera.
            void Frame(float x,float y,float z,float ax,float ay,float az){
                tr.position=c.root.TransformPoint(s*x,y,z);
                tr.LookAt(c.root.TransformPoint(s*ax,ay,az));
            }
            float[] frontZ={1.91f,2.24f,1.86f,1.80f,1.90f,1.87f,1.95f,1.80f,1.95f,2,2.03f,2.14f};
            float[] frontH={.71f,.66f,.67f,.61f,.62f,.67f,.67f,.61f,.67f,.51f,.77f,.96f};
            float[] tailH={.88f,.85f,.86f,.72f,.79f,.87f,.77f,.72f,.77f,.85f,.97f,.88f};
            float[] tailZ={2.13f,2.31f,1.93f,2.13f,1.91f,1.98f,2.14f,2.13f,2.14f,2,2.14f,2.08f};
            void Head(){Frame(1.06f,frontH[i]+.25f,frontZ[i]+.79f,.60f,frontH[i],frontZ[i]);}
            void Tail(){Frame(1.05f,tailH[i]+.16f,-tailZ[i]-.84f,.57f,tailH[i],-tailZ[i]);}
            void Nose(){Frame(1.82f,1.22f,3.61f,0,.72f,.49f);}
            Nose();
            for(int n=0;n<60;n++)hall.Arrival.Observe(-1,.03f);
            yield return new WaitForSecondsRealtime(.31f);
            Debug.Assert(hall.Arrival.Unlocked<0,"reset "+i);
            var front=c.root.Find("R152 front optics "+i);
            var rear=c.root.Find("Rear lens carriers "+i);
            Debug.Assert(front&&rear&&front.GetComponent<MeshRenderer>().enabled&&rear.GetComponent<MeshRenderer>().enabled,"lens check "+i);
            Debug.Log($"OPTICS {i} head={front.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0)/3} tail={rear.GetComponent<MeshFilter>().sharedMesh.GetIndexCount(0)/3}");
            Head();Shot("off"+label);Tail();Shot("dark"+label);
            Nose();hall.Arrival.Observe(i,.067f);
            var flash=Shader.GetGlobalVector("_R148Welcome");
            Debug.Assert(flash.y>.9f && hall.Arrival.Unlocked==i,"unlock "+i);
            Head();Shot("flash"+label);Tail();Shot("amber"+label);
            Nose();for(int n=0;n<34;n++)hall.Arrival.Observe(i,.03f);
            yield return null;yield return null;
            var full=Shader.GetGlobalVector("_R148Welcome");
            Debug.Assert(full.z>.99f && full.y<.01f,"welcome "+i);
            Shot("front"+label);
            Head();Shot("head"+label);Tail();Shot("tail"+label);
            Frame(1.81f,1.18f,-3.68f,0,.77f,-.54f);Shot("rear"+label);
            Frame(2.57f,1.22f,1.71f,.76f,.85f,.32f);Shot("paint"+label);
            Debug.Log($"LIGHT {i} flash={flash.y:F3} white={full.z:F3}");
            tr.position=t.TransformPoint(s*1.6f,1.33f+(i==11?.18f:0),i>=9?-.91f:-1.13f);tr.LookAt(t.TransformPoint(.22f*s,.79f,.15f));
            yield return new WaitForSecondsRealtime(.25f);
            var door=gameObject.AddComponent<R148Door>();door.Rig(c,i);door.Open(1);
            for(int n=0;n<30;n++)hall.Arrival.Observe(i,.03f);yield return null;yield return null;Shot("door"+label);
            int count=0,extras=0,batches=0;
            foreach(var mr in t.GetComponentsInChildren<MeshRenderer>()){
                if(!mr.enabled||mr.forceRenderingOff)continue;
                count++;
                if(mr.name=="Cabin trim"){batches++;continue;}
                if(mr.name.StartsWith("R150 ")||mr.name.StartsWith("PG86 cabin")||mr.name=="PG86_Door_F_R trim")extras++;
                if(mr.name=="R151 driver mirror"||mr.name=="R150 door trim"||mr.name=="PG86_Door_F_R trim")Debug.Assert(mr.transform.IsChildOf(door.Hinge),"unhinged "+i);
                foreach(var mat in mr.sharedMaterials)Debug.Assert(mat&&mat.shader.isSupported,"invalid material "+mr.name);
                var f=mr.GetComponent<MeshFilter>();var m=f?f.sharedMesh:null;
                Debug.Log("PART "+i+" "+mr.name+" "+(m?m.vertexCount:0)+" "+(m&&m.isReadable)+" "+t.InverseTransformPoint(mr.bounds.center).ToString("F3")+" "+mr.bounds.size.ToString("F3"));
            }
            Debug.Assert(extras>=(i==9?4:3)&&batches<=8,"missing details "+i);
            Debug.Log("ROUND "+i+" parts="+extras+" batches="+batches+" "+c.prefab+" angle="+door.Angle+" visible="+count+" seat="+t.InverseTransformPoint(door.Seat));
            door.RestoreExhibit();yield return null;yield return null;
            Debug.Assert(Shader.GetGlobalVector("_R151Swing").y<.01f,"no reset "+i);
            if(i!=0)Debug.Assert(t.Find("R151 driver mirror")!=null,"mirror return "+i);
            Debug.Assert(t.Find("Driver hinge")==null,"hinge leak");
            if(i!=9)Debug.Assert(t.Find("R150 door trim")!=null,"trim return "+i);
        }
        tr.position=new Vector3(0,1.5f,-5.55f);tr.rotation=Quaternion.Euler(0,0,0);for(int n=0;n<60;n++)hall.Arrival.Observe(-1,.03f);
        yield return new WaitForSecondsRealtime(.3f);Shot("hall");
        tr.position=new Vector3(0,1,-50);yield return new WaitForSecondsRealtime(.4f);
        foreach(var entry in hall.Book.cars)foreach(var mr in entry.root.GetComponentsInChildren<MeshRenderer>())
             if(mr.name.StartsWith("R150 ")||mr.name.StartsWith("PG86 cabin")||mr.name=="Glazing seal"||mr.name=="R151 driver mirror"||mr.name=="R151 fixed mirrors")Debug.Assert(!mr.enabled,"far renderer "+mr.name);
        foreach(var mr in hall.GetComponentsInChildren<MeshRenderer>()){
            if(mr.name.StartsWith("Rear lens carriers"))Debug.Assert(!mr.enabled,"distant light");
            foreach(var mat in mr.sharedMaterials)Debug.Assert(mat&&mat.shader.isSupported,"shader failed "+mr.name);
        }
        if(File.Exists("../VRwork/R14/tour152.flag")){
            Directory.CreateDirectory(dir+"tour");
            yield return Tour(hall);
        }
        Debug.Log("ROUND DONE");EditorApplication.Exit(0);
    }
}
#endif
