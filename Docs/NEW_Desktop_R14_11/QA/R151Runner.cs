#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using System.IO;
using System.Collections;
using VRRacing.Desktop;
public class R151Runner:MonoBehaviour{
    string dir="../VRwork/R14/After151/";
    Camera cam;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run(){
        if(!SessionState.GetBool("R147QA",false))return;
        SessionState.EraseBool("R147QA");new GameObject().AddComponent<R151Runner>();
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
    IEnumerator Start(){
        startTime=Time.realtimeSinceStartup;Directory.CreateDirectory(dir);
        yield return null; yield return null;
        var hall=FindObjectOfType<R147Showroom>();hall.enabled=false; GameObject.Find("Dock signage").SetActive(false);cam=hall.Eye;var tr=cam.transform;
        for(int i=0;i<12;i++){
            var c=hall.Book.cars[i];var t=c.root.GetChild(0);
            float s=(i==9||i==10)?1:-1;var label=i.ToString("00");
            tr.position=t.TransformPoint(s*1.86f,1.13f,3.39f);tr.LookAt(t.TransformPoint(0,.70f,.54f));
            for(int n=0;n<60;n++)hall.Arrival.Observe(i,.03f);yield return new WaitForSecondsRealtime(.26f);Shot("front"+label);
            tr.position=t.TransformPoint(s*1.6f,1.33f+(i==11?.18f:0),i>=9?-.91f:-1.13f);tr.LookAt(t.TransformPoint(.22f*s,.79f,.15f));
            yield return new WaitForSecondsRealtime(.25f);
            var door=gameObject.AddComponent<R148Door>();door.Rig(c,i);door.Open(1);
            for(int n=0;n<30;n++)hall.Arrival.Observe(i,.03f);yield return null;yield return null;Shot("door"+label);
            tr.position=t.TransformPoint(s*1.10f,1.09f+(i==11?.22f:0),i==11?-.29f:i==0?-.81f:-.5f);tr.LookAt(t.TransformPoint(s*.16f,.72f+(i==11?.17f:0),i==0?-.14f:.16f));
            yield return null;yield return null;Shot("close"+label);
            float z=i==0?-.67f:i==2?.025f:i==11?-.10f:i==3||i==7?-.26f:i==9||i==10?-.41f:-.32f;
            tr.position=t.TransformPoint(s*1.26f,1.06f+(i==11?.19f:0),z);
            tr.LookAt(t.TransformPoint(s*.25f,.73f+(i==11?.16f:0),i==0?-.08f:i==2||i==3||i==7?.42f:.23f));
            yield return null;Shot("detail"+label);
            tr.position=door.Seat;tr.rotation=Quaternion.LookRotation(door.Facing,t.up)*Quaternion.Euler(19,s*21,0);
            door.Open(0);yield return null;Shot("seat"+label);door.Open(1);
            tr.position=door.Seat;
            tr.rotation=Quaternion.LookRotation(door.Facing,t.up)*Quaternion.Euler(10,s*47,0);
            door.Open(0);yield return null;Shot("mirror"+label);
            tr.position=t.TransformPoint(s*2.15f,.36f,-2.18f);tr.LookAt(t.TransformPoint(s*.67f,.43f,.06f));
            door.Open(1);yield return null;Shot("sill"+label);
            Debug.Assert(Shader.GetGlobalVector("_R151Swing").y>.92f,"no swing "+i);
            Debug.Assert(Shader.GetGlobalFloat("_R151Strength")==1,"no contact "+i);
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
        tr.position=new Vector3(0,1,-50);yield return new WaitForSecondsRealtime(.4f);
        foreach(var entry in hall.Book.cars)foreach(var mr in entry.root.GetComponentsInChildren<MeshRenderer>())
             if(mr.name.StartsWith("R150 ")||mr.name.StartsWith("PG86 cabin")||mr.name=="Glazing seal"||mr.name=="R151 driver mirror"||mr.name=="R151 fixed mirrors")Debug.Assert(!mr.enabled,"far renderer "+mr.name);
        Debug.Log("ROUND DONE");EditorApplication.Exit(0);
    }
}
#endif
