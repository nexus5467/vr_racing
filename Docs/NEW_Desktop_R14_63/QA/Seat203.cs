#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using System;
using System.Collections;
using System.Reflection;
using System.IO;
using VRRacing;
using VRRacing.Desktop;
using Stage=VRRacing.Desktop.R149Visitor.Stage;

public class R147Runner:MonoBehaviour
{
    const int ID=11;
    static readonly string folder=System.IO.Path.Combine(System.Environment.GetEnvironmentVariable("VR168_WORK"),"Seat195_11")+"/";
    const bool film=false;
    Camera cam;R149Visitor vr;R147Showroom hall;
    int failures,frame;float start;
    bool recording;FileStream audio;
    R149Visitor.Frame sample;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Run(){
        if(!SessionState.GetBool("R147QA",false))return;
        SessionState.EraseBool("R147QA");
        var g=new GameObject("VR pose checks");DontDestroyOnLoad(g);g.AddComponent<R147Runner>();
    }
    void Check(bool ok,string what){if(!ok)failures++;Debug.Log("XRTEST "+what+" "+ok);}
    void Update(){if(Time.realtimeSinceStartup-start>181){Debug.LogError("XR timeout");EditorApplication.Exit(4);}}
    void Shot(string name){
        var rt=RenderTexture.GetTemporary(1440,810,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var prev=cam.targetTexture;var active=RenderTexture.active;
        cam.targetTexture=rt;Canvas.ForceUpdateCanvases();cam.Render();
        RenderTexture.active=rt;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
        File.WriteAllBytes(folder+name+".jpg",tex.EncodeToJPG(94));Destroy(tex);
        cam.targetTexture=prev;RenderTexture.active=active;RenderTexture.ReleaseTemporary(rt);
    }
    // R14.51 isolated editor inspection. Never shipped.
    void ShopLens(string label){
        if(ID!=0)return;
        var oldCamera=cam;
        var obj=new GameObject("Street eye diagnostics");
        try{
            cam=obj.AddComponent<Camera>();
            cam.CopyFrom(oldCamera);cam.enabled=false;cam.stereoTargetEye=StereoTargetEyeMask.None;
            cam.targetTexture=null;cam.cullingMask&=~(1<<5);cam.ResetProjectionMatrix();cam.ResetWorldToCameraMatrix();cam.fieldOfView=45;
            Vector3[] centres={new Vector3(1566.2f,4.12f,268.05f),new Vector3(1500.4f,4.12f,271.83f),new Vector3(1524.2f,4.12f,319.4f)};
            Vector3[] from={new Vector3(-2, .28f,-4.6f),new Vector3(4.85f,.46f,-1.71f),new Vector3(4.34f,-.32f,-2.85f)};
            for(int i=0;i<centres.Length;i++){
                cam.transform.SetPositionAndRotation(centres[i]+from[i],Quaternion.LookRotation(-from[i]));
                Shot("Shop"+label+i);
            }
        }finally{cam=oldCamera;Destroy(obj);}
    }
    void Capture(){
        if(!film||!recording)return;
        Shot("Take"+frame.ToString("D4"));
        if(recording){
            int samples=AudioRenderer.GetSampleCountForCaptureFrame();
            if(samples>0)using(var a=new Unity.Collections.NativeArray<float>(samples*2,Unity.Collections.Allocator.Temp)){
                AudioRenderer.Render(a);
                byte[] raw=new byte[samples*8];Buffer.BlockCopy(a.ToArray(),0,raw,0,raw.Length);audio.Write(raw,0,raw.Length);
            }
        }
        frame++;
    }
    // Door safety and ignition run on the unscaled wall clock in RC1.
    IEnumerator Real203(float seconds){
        for(float elapsed=0;elapsed<seconds;elapsed+=Mathf.Min(.055f,Time.unscaledDeltaTime)){
            if(vr)vr.Sample=sample;
            yield return null;
        }
    }
    IEnumerator Phase203(Stage stage,float settle){
        float until=Time.realtimeSinceStartup+9f;
        do{yield return Wait(1);}while(vr&&vr.Phase!=stage&&Time.realtimeSinceStartup<until);
        Check(vr&&vr.Phase==stage,"203 reached "+stage);
        if(settle>0)yield return Real203(settle);
    }
    IEnumerator Wait(int n){
        for(int i=0;i<n;i++){if(vr)vr.Sample=sample;yield return null;Capture();}
    }
    void Eyes(string name){
        var tr=cam.transform;var p=tr.position;var shift=tr.right*.032f;
        tr.position=p-shift;Shot(name+"L");
        tr.position=p+shift;Shot(name+"R");tr.position=p;
    }
    void CheckSeat(Vector3 raw,Quaternion q){
        var go=new GameObject("Synthetic rig");
        var seat=new GameObject("Synthetic seat");
        var test=go.AddComponent<VrCockpitRig>();test.enabled=false;
        var camera=new GameObject("Synthetic eyes").AddComponent<Camera>();camera.enabled=false;
        camera.transform.SetParent(go.transform,false);
        seat.transform.SetPositionAndRotation(new Vector3(35,3,90),Quaternion.Euler(0,-38,0));
        test.RigRoot=go.transform;test.PlayerTarget=seat.transform;test.ViewCamera=camera;
        Vector3 delta=new Vector3(.072f,-.028f,.048f);
        camera.transform.localPosition=raw+delta+Vector3.up*1.36f;
        camera.transform.localRotation=q*Quaternion.Euler(0,14,0);
        var flags=BindingFlags.Instance|BindingFlags.NonPublic;
        typeof(VrCockpitRig).GetMethod("TryCalibrateHeadOffset",flags).Invoke(test,new object[]{true,raw+delta});
        typeof(VrCockpitRig).GetMethod("ApplyRigTransform",flags).Invoke(test,null);
        var expected=seat.transform.position+seat.transform.rotation*Quaternion.Euler(0,-q.eulerAngles.y,0)*delta;
        float err=Vector3.Distance(camera.transform.position,expected);
        Check(test.EyeReady&&err<.0001f,"retained lean at grid err="+err);
        var desired=seat.transform.rotation*Quaternion.Euler(0,-q.eulerAngles.y,0)*camera.transform.localRotation;
        Check(Quaternion.Angle(camera.transform.rotation,desired)<.1f,"retained yaw at grid");
        // R14.47. Pose stability, no head filtering, and stopped-mask behavior.
        var rigtype=typeof(VrCockpitRig);
        var apply=rigtype.GetMethod("ApplyRigTransform",flags);
        rigtype.GetField("rollAssist",flags).SetValue(test,1f);
        rigtype.GetField("tiltWeight",flags).SetValue(test,.5f);
        seat.transform.rotation=Quaternion.Euler(0,36,12);
        apply.Invoke(test,null);
        // Undo the physical calibration yaw before reading vehicle bank.
        float baseline=(float)rigtype.GetField("headYawOffsetDeg",flags).GetValue(test);
        float bank=Mathf.DeltaAngle(0,(go.transform.rotation*Quaternion.Euler(0,baseline,0)).eulerAngles.z);
        Check(Mathf.Abs(bank-1.2f)<.02f,"soft bank 12 to "+bank);
        rigtype.GetField("stableDeck",flags).SetValue(test,1f);
        apply.Invoke(test,null);
        float deckBank=Mathf.DeltaAngle(0,(go.transform.rotation*Quaternion.Euler(0,baseline,0)).eulerAngles.z);
        Check(Mathf.Abs(deckBank-.30f)<.025f,"bridge assist 12 to "+deckBank);
        rigtype.GetField("stableDeck",flags).SetValue(test,0f);
        apply.Invoke(test,null);
        // Test the production scoring state at controlled forward distances.
        var run186=new R164Race.DriftRun();
        float at186=0;
        void Leg186(int side, bool hit=false,bool soft=false){
            for(int k=0;k<8;k++)run186.Sample(.05f,at186+=.8f,16f,side*(soft?4f:15f),true,hit&&k>=5,soft);
            for(int k=0;k<5;k++)run186.Sample(.05f,at186+=.8f,16f,0,false,false,soft);
        }
        Leg186(1);int single=run186.points;
        Leg186(-1);Leg186(1);Leg186(-1);Leg186(1);
        Check(single>0&&run186.best==4&&run186.completed==5&&Mathf.Abs(run186.points-14*single)<8,"style 1 2 3 4 4 "+run186.points);
        int mark186=run186.points;
        Leg186(-1,true);Check(run186.points==mark186&&run186.combo==0,"collision cancels provisional style");
        for(int k=0;k<60;k++)run186.Sample(.05f,at186,12f,15f,true,false,false);
        Check(run186.points==mark186&&run186.preview==0,"no points without new road");
        Leg186(1,false,true);Check(run186.points>mark186&&run186.combo==1,"soft angle earns");
        for(int k=0;k<120;k++)run186.Sample(.05f,at186+=.8f,16,0,false,false,false);
        Leg186(-1);Check(run186.combo==1,"combo expiry");
        for(int k=0;k<7;k++)run186.Sample(.05f,at186+=.8f,16,15,true,false,false);
        run186.Sample(.05f,at186+=54,16,15,true,false,false);
        Check(run186.preview==0&&run186.combo==0,"warp cancels style");
        int noSpin186=run186.points;
        for(int k=0;k<9;k++)run186.Sample(.05f,at186+=.8f,16,55,true,false,false);
        for(int k=0;k<9;k++)run186.Sample(.05f,at186-=.8f,-16,17,true,false,false);
        Check(run186.points==noSpin186&&run186.preview==0,"no spin or reverse points");
        var centre=camera.transform.position;
        var before=camera.transform.rotation;
        camera.transform.localRotation*=Quaternion.Euler(0,31,0);
        apply.Invoke(test,null);
        Check(Mathf.Abs(Quaternion.Angle(camera.transform.rotation,before)-31)<.06f&&Vector3.Distance(camera.transform.position,centre)<.0001f,"turn head immediate 31 deg");
        camera.transform.localPosition+=Vector3.right*.085f;
        apply.Invoke(test,null);
        Check(Mathf.Abs(Vector3.Distance(camera.transform.position,centre)-.085f)<.0001f,"lean 85mm");
        var demand=rigtype.GetMethod("TurnDemand",BindingFlags.Static|BindingFlags.NonPublic);
        float D(float speed,float yaw,float slide)=>(float)demand.Invoke(null,new object[]{speed,yaw,slide});
        Check(D(0,2,0)==0&&D(35,0,0)==0&&D(20,1.11f,0)>.99f&&D(20,0,-4)>.8f,"peripheral demand");
        // NEW R14.47. Keep the original neutral-bank tests above.
        Check(D(45,.4f,0)>D(20,.4f,0)+.4f&&D(65,.06f,.1f)==0f,"187 fast bend and straight");
        Check(Mathf.Abs(D(45,-.4f,-2f)-D(45,.4f,2f))<.0001f,"187 symmetric turn load");
        rigtype.GetField("edge",flags).SetValue(test,1f);
        apply.Invoke(test,null);
        var cornerPose187=go.transform.rotation*Quaternion.Euler(0,baseline,0);
        float bank187=Mathf.DeltaAngle(0,cornerPose187.eulerAngles.z);
        Check(Mathf.Abs(bank187-.54f)<.02f&&Mathf.Abs(Mathf.DeltaAngle(36,cornerPose187.eulerAngles.y))<.02f,"187 loaded bank 12 to "+bank187+" yaw retained");
        rigtype.GetField("stableDeck",flags).SetValue(test,1f);
        apply.Invoke(test,null);
        float deck187=Mathf.DeltaAngle(0,(go.transform.rotation*Quaternion.Euler(0,baseline,0)).eulerAngles.z);
        Check(Mathf.Abs(deck187-.135f)<.02f,"187 loaded deck 12 to "+deck187);
        rigtype.GetField("edge",flags).SetValue(test,0f);
        rigtype.GetField("stableDeck",flags).SetValue(test,0f);
        apply.Invoke(test,null);


        var view=R149Comfort.Create(camera);view.gameObject.layer=5;
        var draw=view.GetComponent<MeshRenderer>();
        view.Turn(0);Check(!draw.enabled,"no straight draw");
        view.Turn(1);Check(draw.enabled&&draw.sharedMaterial.shader.isSupported,"turn shader");
        camera.transform.position=new Vector3(-5000,3000,-2500);
        camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.white;camera.cullingMask=1<<5;
        camera.fieldOfView=90;camera.nearClipPlane=.05f;camera.farClipPlane=4;
        camera.stereoTargetEye=StereoTargetEyeMask.None;
        var tex=RenderTexture.GetTemporary(256,256,24,RenderTextureFormat.ARGB32);
        var old=RenderTexture.active;
        camera.targetTexture=tex;camera.Render();RenderTexture.active=tex;
        var image=new Texture2D(256,256,TextureFormat.RGB24,false);
        image.ReadPixels(new Rect(0,0,256,256),0,0);image.Apply();
        var white=image.GetPixel(128,128).r;
        var corner=image.GetPixel(6,6).r;
        Check(white>.93f&&corner<white-.12f&&corner>.25f,"mask raster center="+white+" corner="+corner);
        File.WriteAllBytes(folder+"Periphery.png",image.EncodeToPNG());
        RenderTexture.active=old;camera.targetTexture=null;RenderTexture.ReleaseTemporary(tex);Destroy(image);
        view.Turn(0);Check(!draw.enabled,"mask clear");
        var nested=rigtype.GetNestedType("RoadResponse",BindingFlags.NonPublic);
        var next=nested.GetMethod("Next");
        var relief=nested.GetProperty("PitchRelief");
        using(var samples=new StreamWriter(folder+"Response.csv")){
            samples.WriteLine("hz,sec,pitch,correction,mask,speed");
            foreach(int hz in new[]{60,72,90,120,144}){
                var instance=Activator.CreateInstance(nested);
                float edge=0,brakePeak=0,gradeErr=0,mid=1,peak=0,accelPeak=0;
                for(int i=0;i<=hz*6;i++){
                    float t=i/(float)hz;
                    float turn=t>=1.2f&&t<1.85f||t>=1.95f&&t<2.5f?.82f:0f;
                    float speed=14+7*Mathf.Min(t,1f)-9*Mathf.Clamp01(t-3.4f);
                    float pitch=t<.4f?0:t<1.1f?-3f:t<3f?0f:6f;
                    edge=(float)next.Invoke(instance,new object[]{speed,pitch,turn,t,1f/hz,edge});
                    float correction=(float)relief.GetValue(instance);
                    samples.WriteLine(FormattableString.Invariant($"{hz},{t:F4},{pitch:F3},{correction:F5},{edge:F4},{speed:F3}"));
                    peak=Mathf.Max(peak,Mathf.Abs(correction));
                    if(t>1.86f&&t<1.95f)mid=Mathf.Min(mid,edge);
                    if(t<1)accelPeak=Mathf.Max(accelPeak,edge);
                    if(t>3.55f&&t<4.4f)brakePeak=Mathf.Max(brakePeak,edge);
                    if(t>5.5f)gradeErr=Mathf.Max(gradeErr,Mathf.Abs(correction));
                }
                Check(mid>.74f&&peak<1.45f&&peak>1.1f&&brakePeak>.22f&&accelPeak>.12f&&gradeErr<.002f&&edge<.001f,"rollout "+hz+" Hz held="+mid+" brake="+brakePeak+" steady="+gradeErr);
            }
        }
        // R14.48. Test the production damper directly, including the zero
        // crossing of chassis yaw during countersteer. No XR pose as input.
        foreach(int hz188 in new[]{60,72,90,120,144}){
            float dt188=1f/hz188;
            float Trim188(float speed,float accel,float slip,bool slide,bool unwind){
                var damper188=new R168Drift.YawDamper();
                float half=.5f*accel*dt188;
                damper188.Next(dt188,speed,-half,slip,slide,unwind);
                return damper188.Next(dt188,speed,half,slip,slide,unwind);
            }
            float road188=Trim188(40f,-8f,5f,false,false);
            float catch188=Trim188(40f,-9f,10f,true,true);
            float start188=Trim188(40f,-9f,10f,true,false);
            Check(road188>2f&&road188<=2.6f&&catch188>2f&&catch188<=2.35f&&start188>0f&&start188<catch188&&
                Mathf.Abs(catch188+Trim188(40f,9f,-10f,true,true))<.0001f,
                "188 yaw zero crossing "+hz188+" Hz road="+road188+" catch="+catch188+" entry="+start188);
            Check(Trim188(40,0,0,false,false)==0f&&Trim188(40,3,0,true,false)==0f&&
                Trim188(40,25,0,true,true)==0f&&Trim188(40,-9,16,true,true)==0f,
                "188 steady entry impact skid bypass "+hz188+" Hz");
            float Mask188(float speed,float duration){
                object response188=Activator.CreateInstance(nested);
                float e188=0;
                for(int j=0;j<Mathf.RoundToInt(duration*hz188);j++){
                    float steer188=j*dt188<.5f?.95f:0f;
                    e188=(float)next.Invoke(response188,new object[]{speed,0f,steer188,j*dt188,dt188,e188});
                }
                return e188;
            }
            float early188=Mask188(40f,.1f),gap188=Mask188(40f,.76f);
            Check(early188>Mask188(20f,.1f)+.1f&&early188<.62f&&gap188>.90f&&Mask188(40f,2f)==0f,
                "188 fast turn mask "+hz188+" Hz attack="+early188+" gap="+gap188);
        }


        // R14.49. Replay the same rising tyre moment against the original
        // and current correction. A unit-load check, not a tyre simulation.
        foreach(int hz189 in new[]{60,72,90,120,144}){
            float dt189=1f/hz189;
            float Trim189(float speed,float slip,float steer,float request,float rate=0f){
                var test189=new R168Drift.YawDamper();
                float start189=slip<0f?1f:-1f;
                test189.WithSteer(dt189,speed,start189,slip,true,true,steer,request);
                return test189.WithSteer(dt189,speed,start189+rate*dt189,slip,true,true,steer,request);
            }
            float right189=Trim189(36f,-8f,.7f,-1f);
            Check(right189<0f&&Mathf.Abs(right189+Trim189(36f,8f,-.7f,1f))<.0001f&&
                  Mathf.Abs(right189-Trim189(36f,-8f,-.7f,0f))<.0001f&&
                  Trim189(36f,-8f,0f,0f)==0f&&Trim189(36f,-8f,.7f,1f)==0f,
                  "189 early opposite lock and wheel "+hz189+" Hz");
            Check(Trim189(36f,-8f,-1f,-1f,-22f)==0f&&Trim189(36f,-16f,-1f,-1f)==0f&&
                  Trim189(22f,-8f,-1f,-1f)==0f,
                  "189 impact skid low speed bypass "+hz189+" Hz");
            var old189=new R168Drift.YawDamper();
            var new189=new R168Drift.YawDamper();
            float prev189=1f,yaw189=1f,oldPeak189=0f,peak189=0f;
            int oldCross189=0,cross189=0;
            for(int n189=0;n189*dt189<.34f;n189++){
                float elapsed189=n189*dt189;
                float tyre189=-Mathf.Lerp(1f,10.4f,elapsed189/.17f);
                float rack189=Mathf.Lerp(1f,-1f,elapsed189/.17f);
                float oldRate189=tyre189+old189.Next(dt189,36f,prev189,-8f,true,true);
                float rate189=tyre189+new189.WithSteer(dt189,36f,yaw189,-8f,true,true,rack189,-1f);
                prev189+=oldRate189*dt189;
                yaw189+=rate189*dt189;
                oldPeak189=Mathf.Max(oldPeak189,Mathf.Abs(oldRate189));
                peak189=Mathf.Max(peak189,Mathf.Abs(rate189));
                if(prev189<=0f&&oldCross189==0)oldCross189=n189+1;
                if(yaw189<=0f&&cross189==0)cross189=n189+1;
            }
            Check(cross189>0&&cross189<oldCross189&&peak189<oldPeak189,
                  "189 rising torque "+hz189+" Hz zeroStep="+oldCross189+" to "+cross189+
                  " peakRad="+oldPeak189+" to "+peak189);
        }


        // NEW R14.50. No HMD state in either of these production functions.
        foreach(int hz190 in new[]{60,72,90,120,144}){
            float dt190=1f/hz190;
            var right190=new R168Drift.WallCatch();
            var left190=new R168Drift.WallCatch();
            bool mirrored190=true;
            float high190=0f,travel190=0f;
            float rightAt190=right190.Step(dt190,true,true,38f,1f,-8f,0f,-.9f);
            left190.Step(dt190,true,true,38f,-1f,8f,0f,.9f);
            for(int i190=0;i190<hz190;i190++){
                float a190=right190.Step(dt190,false,true,38f,1f,-8f,0f,-.9f);
                float b190=left190.Step(dt190,false,true,38f,-1f,8f,0f,.9f);
                mirrored190&=Mathf.Abs(a190+b190)<.0001f && a190<=0f && a190>=-1.75f;
                high190=Mathf.Max(high190,-a190);
                travel190-=a190*dt190;
            }
            Check(rightAt190==0f&&mirrored190&&!right190.Armed&&high190>1.7f&&
                  travel190>.47f&&travel190<.51f,"190 wall release "+hz190+" Hz integral="+travel190);
            var clear190=new R168Drift.WallCatch();
            clear190.Step(dt190,true,true,38f,1f,-8f,0f,0f);
            Check(clear190.Step(dt190,false,true,38f,1f,-8f,0f,1f)==0f&&
                  clear190.Step(dt190,false,true,38f,1f,-8f,1.2f,0f)==0f&&
                  clear190.Step(dt190,false,true,38f,1f,8f,0f,0f)==0f&&
                  clear190.Step(dt190,false,true,38f,1f,-18f,0f,0f)==0f&&
                  clear190.Step(dt190,false,false,38f,1f,-8f,0f,0f)==0f&&!clear190.Armed&&
                  R168Drift.WallCatch.Merge(-1.4f,-2f)==-2f&&
                  R168Drift.WallCatch.Merge(-1.4f,-1f)==-1.4f&&
                  R168Drift.WallCatch.Merge(-1.4f,.4f)==.4f,
                  "190 no conflict or replay "+hz190+" Hz");

            object road190=Activator.CreateInstance(nested);
            float shade190=0f,mid190=1f,prior190=0f,rate190=0f;
            for(int i190=0;i190<=hz190*4;i190++){
                float t190=i190*dt190;
                float bend190=t190<.5f?.95f:t190>=.8f&&t190<1f?.72f:t190>=1.3f&&t190<1.5f?.95f:0f;
                float pitch190=t190<.4f?0f:t190<.55f?-4f:t190<.72f?4f:0f;
                shade190=(float)next.Invoke(road190,new object[]{38f,pitch190,bend190,t190,dt190,shade190});
                float relief190=(float)relief.GetValue(road190);
                rate190=Mathf.Max(rate190,Mathf.Abs(relief190-prior190)/dt190);
                prior190=relief190;
                if(t190>.5f&&t190<1.3f)mid190=Mathf.Min(mid190,shade190);
            }
            Check(mid190>.83f&&shade190==0f&&rate190<=22.01f&&rate190>12f&&Mathf.Abs(prior190)<.001f,
                  "190 linked turns "+hz190+" Hz min="+mid190+" pitchDps="+rate190);
            float long190=(float)next.Invoke(road190,new object[]{38f,0f,1f,4.05f,.05f,0f});
            Check(long190>.11f&&long190<.124f,"190 long frame "+hz190+" Hz mask="+long190);
        }


        foreach(int hz191 in new[]{60,72,90,120,144}){
            var stop191=new VrCockpitRig.Transients191();
            var crash191=new VrCockpitRig.Transients191();
            var turn191=new VrCockpitRig.Transients191();
            float dt191=1f/hz191;
            float max191=0,press191=0,recover191=0,post191=0,kink191=0;
            float mid191=0;
            for(int n191=0;n191<2*hz191;n191++){
                float age191=n191*dt191;
                float fall191=stop191.Step(dt191,34f,age191<.5f?1:0,false,false,0);
                float pulse191=crash191.Step(dt191,27f,0,true,false,0);
                bool active191=age191<.36f||(age191>.56f&&age191<.87f);
                float linked191=turn191.Step(dt191,35f,0,false,active191,active191?.85f:0);
                if(age191>=.4f&&age191<.49f)press191=fall191;
                if(age191>=.456f&&age191<.49f)mid191=linked191;
                max191=Mathf.Max(max191,pulse191);
                if(age191>=1.8f)recover191=Mathf.Max(recover191,Mathf.Max(fall191,linked191));
                if(age191>=1f)post191=Mathf.Max(post191,pulse191);
            }
            Check(press191>.45f&&press191<=.461f&&recover191<.001f,"191 brake "+hz191+" Hz peak="+press191+" release="+recover191);
            Check(max191>.38f&&max191<=.6f&&post191<.001f,"191 collision "+hz191+" Hz peak="+max191+" held="+post191);
            Check(mid191>.55f&&mid191<.64f,"191 linked "+hz191+" Hz mid="+mid191);
            var skip191=new VrCockpitRig.Transients191();
            kink191=skip191.Step(.05f,30f,1,true,true,1);
            Check(kink191>0&&kink191<.087f&&skip191.Step(.15f,38f,1,true,true,1)==0
                 &&skip191.Step(dt191,0,1,false,false,0)==0,"191 pause "+hz191+" Hz kink="+kink191);
        }
        foreach(int hz in new[]{60,72,90,120,144}){
            var longRun=new VrCockpitRig.Transients191();
            var contact=new VrCockpitRig.Transients191();
            var steady=new VrCockpitRig.Transients191();
            float dt192=1f/hz, min192=1f,peak192=0,delta192=0,prior192=0,after192=0,wave192=0;
            bool clear192=true;
            for(int i192=0;i192<hz*34;i192++){
                float time192=i192*dt192;
                bool turning=time192<30f && time192%1f<.74f;
                float link=longRun.Step(dt192,37,0,false,turning,turning?.79f:0f);
                if(time192>=1f&&time192<30f)min192=Mathf.Min(min192,link);
                float hit=contact.Step(dt192,32,0,time192<.48f&&time192%.11f<.04f,false,0);
                float reference=steady.Step(dt192,32,0,time192<.48f,false,0);
                if(Mathf.Abs(hit-reference)>.0001f)clear192=false;
                if(time192>.58f&&time192<.62f)after192=Mathf.Max(after192,contact.Recovery192);
                if(time192>32)wave192=Mathf.Max(wave192,link+hit+contact.Recovery192);
                peak192=Mathf.Max(peak192,link);
                delta192=Mathf.Max(delta192,Mathf.Abs(link-prior192));prior192=link;
            }
            Check(min192>.53f&&peak192<=.631f,"192 chain "+hz+" Hz min="+min192+" peak="+peak192);
            Check(clear192&&after192>.03f,"192 contact "+hz+" Hz release="+after192);
            Check(wave192<.0001f&&delta192<=dt192*3.601f,"192 stable "+hz+" Hz maxStep="+delta192);
        }
        foreach(int hz193 in new[]{60,72,90,120,144}){
            var load193=new VrCockpitRig.Bend193();
            var shock193=new VrCockpitRig.Bend193();
            var apex193=new VrCockpitRig.Bend193();
            float dt193=1f/hz193;
            float floor193=1, step193=0,previous193=0, decay193=0, acute193=0, regain193=0;
            for(int frame193=0;frame193<34*hz193;frame193++){
                float age193=frame193*dt193;
                bool drift193=age193<30f&&age193%1f<.74f;
                float yaw193=load193.Step(dt193,40f,drift193?.94f:0,drift193,0,false);
                float hit193=shock193.Step(dt193,28f,0,false,age193<.22f?.48f:0,false);
                float sharp193=apex193.Step(dt193,25f,age193<.64f?.94f:0,false,0,false);
                if(age193>1&&age193<30)floor193=Mathf.Min(floor193,yaw193);
                if(age193>.30f&&age193<.42f)decay193=Mathf.Max(decay193,hit193);
                if(age193>32)regain193=Mathf.Max(regain193,yaw193+hit193+sharp193);
                acute193=Mathf.Max(acute193,sharp193);
                step193=Mathf.Max(step193,Mathf.Abs(yaw193-previous193));previous193=yaw193;
            }
            Check(floor193>.90f&&step193<dt193*3.201f,"193 drift "+hz193+" Hz low="+floor193+" step="+step193);
            Check(decay193>.58f&&acute193>.5f&&regain193<.0001f,"193 impact "+hz193+" Hz retain="+decay193+" apex="+acute193);
            for(int k193=0;k193<hz193;k193++)load193.Step(dt193,40f,1,true,0,false);
            Check(load193.Load>.99f&&load193.Step(dt193,40f,1,true,0,true)==0f&&
                load193.Step(dt193,40f,0,false,0,false)==0f,"193 reset "+hz193+" Hz");
        }
        Check(VRRacing.Desktop.R10Fleet.Stable193(Vector3.forward,Vector3.forward,false,false)&&
              !VRRacing.Desktop.R10Fleet.Stable193(Vector3.forward,Vector3.forward,true,false)&&
              !VRRacing.Desktop.R10Fleet.Stable193(Vector3.forward,Vector3.forward,false,true)&&
              !VRRacing.Desktop.R10Fleet.Stable193(Vector3.forward,Vector3.right,false,false),"193 mirror mounting and override");
        foreach(int hz194 in new[]{60,72,90,120,144})
        {
            var link194 = new VrCockpitRig.DriftLink194();
            var roll194 = new VrCockpitRig.Bend193();
            var base194 = new VrCockpitRig.Bend193();
            float dt194 = 1f/hz194, min194=1f, previous194=1f, quiet194=0f, exit194=0f;
            for(int n194=0;n194<6*hz194;n194++)
            {
                float t194=n194*dt194, p194=t194%1f;
                bool sliding194=t194<4f&&p194<.56f;
                float side194=(((int)t194&1)==0?1f:-1f);
                float yaw194=sliding194?.7f*side194:(t194<4f&&p194>.73f?-.13f*side194:0f);
                float demand194=sliding194?.97f:0f;
                float keep194=link194.Step(dt194,40f,yaw194,sliding194?3.5f*side194:0f,demand194,sliding194,false);
                roll194.Retain194=keep194;
                float y194=roll194.Step(dt194,40f,demand194,sliding194,0,false);
                float b194=base194.Step(dt194,40f,demand194,sliding194,0,false);
                if(t194>1f&&t194<3.5f){min194=Mathf.Min(min194,y194);previous194=Mathf.Min(previous194,b194);}
                if(t194>5f)exit194=Mathf.Max(exit194,Mathf.Max(keep194,y194));
            }
            Check(min194>.92f && min194>previous194+.12f && exit194<.0001f,"194 crossover "+hz194+" Hz base="+previous194+" linked="+min194+" exit="+exit194);
            for(int k194=0;k194<hz194;k194++){
                quiet194=Mathf.Max(quiet194,link194.Step(dt194,40f,.7f,3.5f,.97f,false,false));
                quiet194=Mathf.Max(quiet194,link194.Step(dt194,12f,-.7f,3.5f,.97f,true,false));
            }
            link194.Step(.095f,40f,.7f,3.5f,.97f,true,false);
            Check(quiet194==0f && link194.Step(dt194,40f,-.15f,0,0,false,false)==0f,"194 unarmed "+hz194+" Hz");
            for(int k194=0;k194<hz194;k194++)link194.Step(dt194,40f,-.7f,-3.5f,.97f,true,false);
            float hitch194=link194.Step(.085f,40f,.15f,0f,0f,false,false);
            for(int k194=0;k194<5;k194++)link194.Step(.10f,40f,.15f,0f,0f,false,false);
            Check(hitch194>.9f && link194.Step(dt194,40f,.15f,0,0,false,false)==0f,"194 hitch expiry "+hz194+" Hz");
            for(int k194=0;k194<hz194;k194++)link194.Step(dt194,40f,.7f,3.5f,.97f,true,false);
            bool pause194=link194.Step(.15f,40f,-.15f,0,0,false,false)==0f && link194.Step(dt194,40f,-.15f,0,0,false,false)==0f;
            for(int k194=0;k194<hz194;k194++)link194.Step(dt194,40f,.7f,3.5f,.97f,true,false);
            Check(pause194 && link194.Step(dt194,40f,-.15f,0,0,false,true)==0f&&link194.Step(dt194,40f,-.15f,0,0,false,false)==0f,"194 discontinuity "+hz194+" Hz");
        }


        var carry=typeof(HollowRiftTeleportVR).GetMethod("EntryCarry",BindingFlags.Static|BindingFlags.NonPublic);
        float C(float road,float car,bool soft)=>(float)carry.Invoke(null,new object[]{road,car,soft});
        Check(C(30,30,true)==9&&C(30,30,false)==12&&C(-3,30,false)==0&&C(20,0,false)==0&&Mathf.Abs(C(5,12,false)-3.25f)<.001f,"gate carry and reverse");
        var overlay=Shader.Find("Custom/URP/HollowTeleportVR");
        Check(overlay&&overlay.isSupported,"portal overlay");
        if(overlay){
            var curtain=GameObject.CreatePrimitive(PrimitiveType.Quad);
            curtain.transform.SetParent(camera.transform,false);
            curtain.layer=5;curtain.transform.localPosition=Vector3.forward*1.1f;
            var mat=new Material(overlay);
            curtain.GetComponent<MeshRenderer>().sharedMaterial=mat;
            mat.SetFloat("_ComfortPass",1);
            var buf=RenderTexture.GetTemporary(256,256,24,RenderTextureFormat.ARGB32);
            var prev=RenderTexture.active;camera.targetTexture=buf;
            var sampleTex=new Texture2D(256,256,TextureFormat.RGB24,false);
            float prior=2;
            foreach(float progress in new[]{.0f,.18f,.38f,.56f,.88f,1f}){
                mat.SetFloat("_Progress",progress);
                camera.Render();RenderTexture.active=buf;
                sampleTex.ReadPixels(new Rect(0,0,256,256),0,0);sampleTex.Apply();
                float c=sampleTex.GetPixel(128,128).r;
                Check(c<=prior+.005f&&Mathf.Abs(c-sampleTex.GetPixel(2,2).r)<.02f&&(progress<.56f||c<.02f),"portal cover "+progress+" luminance="+c);
                prior=c;
            }
            camera.targetTexture=null;RenderTexture.active=prev;RenderTexture.ReleaseTemporary(buf);
            Destroy(mat);Destroy(sampleTex);Destroy(curtain);
        }
        Destroy(go);Destroy(seat);
    }
    IEnumerator Start(){
        start=Time.realtimeSinceStartup;
        Time.captureDeltaTime=1f/30;QualitySettings.vSyncCount=0;
        Directory.CreateDirectory(folder);
        yield return null;yield return null;
        hall=FindObjectOfType<R147Showroom>();cam=hall.Eye;vr=hall.Visitor;
        int desktopCount=0;
        if(ID==0){
            var init=hall.GetComponent<R176Studio>();
            var fi=typeof(R147Showroom).GetField("feet", BindingFlags.NonPublic|BindingFlags.Instance);
            var pos=fi.GetValue(hall);
            fi.SetValue(hall,new Vector3(-3.36f,0,-2.95f));
            for(int t=0;t<32;t++)yield return null;
            desktopCount=init.Updates;
            Check(desktopCount>0&&init.NeighbourMask==0xffe&&init.Refracting,"desktop neighbours before VR "+init.NeighbourMask.ToString("X"));
            Shot("DesktopBeforeVR");
            fi.SetValue(hall,pos);
            yield return null;yield return null;
        }
        // Include both desktop return frames before the switch.
        var tracker=hall.GetComponent<R176Studio>();
        desktopCount=tracker.Updates;
        int desktopFaces=tracker.Submitted;
        Debug.Log($"XRTEST switch desktop updates={desktopCount} faces={desktopFaces} glass={tracker.Refracting}");
        vr.Preview=true;
        sample=new R149Visitor.Frame{tracked=true,position=new Vector3(.19f,1.62f,.13f),rotation=Quaternion.identity};
        var zero=sample.position;
        yield return Wait(18);
        Check(vr.Opacity<.01f&&vr.Near<0,"initial");
        // The scene starts with the old automation gate. Mount the real menu
        // after synthetic tracking is stable, then return to physical browsing.
        var gate195=typeof(R195Session).GetProperty("Enabled",BindingFlags.Static|BindingFlags.NonPublic);
        // NEW R14.58. Never activate the menu if its profile would resolve to the player.
        if(!R195Session.Testing){
            Debug.LogError("XRTEST R198 requires batch mode and an isolated profile");
            EditorApplication.Exit(4);yield break;
        }
        R195Session.TestDirectory=Path.Combine(folder,"Sandbox");
        Directory.CreateDirectory(R195Session.TestDirectory);
        gate195.SetValue(null,true);
        R195Menu.OpenHall(hall);yield return Wait(5);
        var m195=hall.GetComponent<R195Menu>();
        var c195=GameObject.Find("R195 • Race centre").GetComponent<Canvas>();
        Check(m195.ScreenName=="Home"&&c195.renderMode==RenderMode.WorldSpace&&c195.worldCamera==cam,"195 stereo menu");
        var refPos195=c195.transform.position;var refRot195=c195.transform.rotation;
        var head195=cam.transform.position;
        var destination=c195.transform.TransformPoint(new Vector3(-480,25,0));
        int hit196=m195.Pointed(new Ray(cam.transform.position,destination-cam.transform.position),out var local196);
        Check(hit196==1&&local196.y>397&&local196.y<457,"196 pointer route hit");
        Check(m195.Pointed(new Ray(cam.transform.position,cam.transform.position-destination),out _) <0,"196 pointer miss");
        Shot("Main195");
        sample.position+=new Vector3(.095f,0,.032f);sample.rotation=Quaternion.Euler(0,14,0);
        yield return Wait(5);
        Check(Vector3.Distance(c195.transform.position,refPos195)<.001f&&Quaternion.Angle(refRot195,c195.transform.rotation)<.05f&&Vector3.Distance(cam.transform.position,head195)>.055f,"195 independent head pose");
        sample.position=zero;sample.rotation=Quaternion.identity;yield return Wait(3);
        var choose196=typeof(R195Menu).GetMethod("Use",BindingFlags.NonPublic|BindingFlags.Instance);
        var back196=typeof(R195Menu).GetMethod("Cancel",BindingFlags.NonPublic|BindingFlags.Instance);
        choose196.Invoke(m195,new object[]{4,0});yield return Wait(3);
        Check(m195.ScreenName=="Options"&&R196Settings.Locked(0,1)&&R196Settings.Locked(0,3)&&R196Settings.Locked(3,0)&&c195.renderMode==RenderMode.WorldSpace,"196 XR display guard");
        Shot("Display196");
        choose196.Invoke(m195,new object[]{0,-1});yield return Wait(4);
        Check(m195.ScreenName=="Options"&&c195.worldCamera==cam&&c195.renderMode==RenderMode.WorldSpace&&R197Wheel.Count==16,"197 stereo wheel settings");
        Shot("Wheel197");
        // NEW R14.58. Hit the production world canvas, including buttons appended
        // after the variable number of options. Exercise actual Use / Cancel.
        var focus198=typeof(R195Menu).GetField("focus",BindingFlags.Instance|BindingFlags.NonPublic);
        bool Mounted198(string screen)=>m195.ScreenName==screen&&c195.renderMode==RenderMode.WorldSpace&&
            c195.worldCamera==cam&&R195Session.Blocked&&R195Session.Testing&&
            R195Session.TestDirectory==Path.Combine(folder,"Sandbox");
        void Pick198(string screen,float x,float y,int step=0){
            if(!Mounted198(screen)){Check(false,"198 missing screen "+screen+" got "+m195.ScreenName);return;}
            Vector3 target=c195.transform.TransformPoint(new Vector3(x-800,450-y,0));
            int index=m195.Pointed(new Ray(cam.transform.position,target-cam.transform.position),out var point);
            bool hit=index>=0&&Mathf.Abs(point.x-x)<2&&Mathf.Abs(point.y-y)<2;
            Check(hit,"198 XR pointer "+screen+" hit "+index+" xy="+point);
            if(!hit)return;
            focus198.SetValue(m195,index);
            choose196.Invoke(m195,new object[]{index,step});
        }
        bool had198=R198Devices.Complete;
        var before198=R198Devices.Saved;
        Check(!R198Devices.First&&R196Settings.ReleaseWheel,"198 synthetic session bypasses first boot and releases force");
        Pick198("Options",1080,176);yield return Wait(3);
        Check(Mounted198("Setup"),"198 stereo device selection");
        Shot("Setup198");
        int source198=R198Devices.Edit.source;
        Pick198("Setup",546,300,1);yield return Wait(2);
        Check(R198Devices.Edit.source==(source198+1)%3,"198 XR adjust driving device");
        Pick198("Setup",312,463);yield return Wait(3);
        int angle198=R198Devices.Edit.angle;
        Check(Mounted198("Calibration")&&R196Settings.ReleaseWheel,"198 stereo wheel calibration motor off");
        Pick198("Calibration",552,294,1);yield return Wait(3);
        Check(Mounted198("Calibration")&&R198Devices.Edit.angle!=angle198,"198 XR adjust steering angle");
        Shot("Calibration198");
        back196.Invoke(m195,null);yield return Wait(2);
        Check(Mounted198("Setup")&&R198Devices.Edit.angle==angle198,"198 discard angle");
        back196.Invoke(m195,null);yield return Wait(2);
        Check(Mounted198("Options")&&had198==R198Devices.Complete&&R198Devices.Saved.angle==before198.angle&&
            R198Devices.Saved.source==before198.source,"198 return without saving XR setup");
        Pick198("Options",1382,176);yield return Wait(3);
        Check(Mounted198("Library"),"198 XR music library");
        Shot("Library198");
        back196.Invoke(m195,null);yield return Wait(2);
        Check(Mounted198("Options"),"198 XR library back to options");
        back196.Invoke(m195,null);choose196.Invoke(m195,new object[]{1,0});yield return Wait(3);
        Check(m195.ScreenName=="Tracks"&&c195.worldCamera==cam,"196 XR track selection");
        Shot("Tracks196");
        back196.Invoke(m195,null);
        choose196.Invoke(m195,new object[]{3,0});choose196.Invoke(m195,new object[]{0,0});yield return Wait(3);
        Check(m195.ScreenName=="Tasks"&&c195.worldCamera==cam,"196 XR task selection");
        back196.Invoke(m195,null);yield return Wait(2);
        Pick198("Career",919,749);yield return Wait(3);
        Check(Mounted198("History"),"198 stereo race history");
        Shot("History198");
        Pick198("History",381,283,1);yield return Wait(2);
        Check(Mounted198("History"),"198 XR history filtering");
        Pick198("History",332,744);yield return Wait(3);
        Check(Mounted198("Records"),"198 stereo personal records");
        Shot("Records198");
        back196.Invoke(m195,null);yield return Wait(2);
        Check(Mounted198("History"),"198 records back to history");
        back196.Invoke(m195,null);back196.Invoke(m195,null);
        Pick198("Home",1250,164);yield return Wait(3);
        Check(Mounted198("Profiles"),"199 driver slots");Shot("Profiles199");
        Pick198("Profiles",271,633);yield return Wait(3);
        Check(Mounted198("DriverName"),"199 wheel name editor");Shot("Name199");
        back196.Invoke(m195,null);back196.Invoke(m195,null);yield return Wait(2);
        Pick198("Home",352,555);yield return Wait(2);
        Pick198("Career",1162,747);yield return Wait(2);
        Pick198("Campaign",745,750);yield return Wait(2);
        Check(Mounted198("Season"),"199 championship calendar");Shot("Season199");
        Pick198("Season",1450,198);yield return Wait(2);
        Check(R199Season.Difficulty(3)==1&&R199Season.Difficulty(5)==2,"203 adaptive grid pointer");
        Pick198("Season",815,748);yield return Wait(2);
        Check(Mounted198("SeasonTable"),"199 championship standings");Shot("Points199");
        back196.Invoke(m195,null);back196.Invoke(m195,null);back196.Invoke(m195,null);back196.Invoke(m195,null);
        yield return Wait(2);Check(Mounted198("Home"),"199 back from season");
        Pick198("Home",323,430);yield return Wait(2);
        Pick198("Tracks",415,745);yield return Wait(2);
        choose196.Invoke(m195,new object[]{0,0});yield return Wait(3);
        Check(Mounted198("Grid")&&R198Desert.Active,"199 independent desert");
        Pick198("Grid",563,299,1);yield return Wait(2);
        Check(R199SandRace.Cars==4,"199 desert 4 cars");
        Pick198("Grid",563,299,1);yield return Wait(2);
        Check(R199SandRace.Cars==6,"199 desert 6 cars");
        Pick198("Grid",563,299,1);yield return Wait(2);
        Check(R199SandRace.Cars==8,"199 desert 8 cars");Shot("Sand199");
        back196.Invoke(m195,null);back196.Invoke(m195,null);back196.Invoke(m195,null);yield return Wait(2);
        Check(Mounted198("Home")&&!R198Desert.Active&&!R199SandRace.Racing,"199 exit desert");
        Pick198("Home",326,425);yield return Wait(2);
        Pick198("Tracks",412,694);yield return Wait(2);
        Check(Mounted198("Events"),"200 stereo event list");Shot("Modes200");
        for(int type200=1;type200<=4;type200++){
            Pick198("Events",306,301+92*(type200-1));yield return Wait(2);
            Check(Mounted198("Cars")&&R200Event.Kind==type200,"200 chosen mode "+type200);
            choose196.Invoke(m195,new object[]{0,0});yield return Wait(3);
            Check(Mounted198("Grid")&&R199SandRace.Cars==(type200==4?1:4),"200 event grid "+type200);
            if(type200==1){
                Pick198("Grid",577,520,1);yield return Wait(2);
                Check(R200Event.Laps==2,"200 lap setting");
                Shot("Circuit200");
            }else if(type200==4){
                Pick198("Grid",570,295,1);yield return Wait(2);
                Check(R195Session.Difficulty==2,"200 advance time limit");
                Shot("Clock200");Pick198("Grid",346,295,-1);yield return Wait(2);
            }
            back196.Invoke(m195,null);back196.Invoke(m195,null);yield return Wait(2);
            Check(Mounted198("Events")&&!R198Desert.Active&&R200Event.Kind==0,"200 cancel mode "+type200);
        }
        back196.Invoke(m195,null);back196.Invoke(m195,null);yield return Wait(2);
        Check(Mounted198("Home")&&!R196Practice.Active,"200 return home");
        // R14.61. Operate the real world-space targets inside the temporary driver slot.
        Pick198("Home",1215,324);yield return Wait(4);
        Check(Mounted198("Garage")&&R199Profiles.Root==R195Session.TestDirectory,"201 dealer on XR");Shot("Garage201");
        int balance201=R201Bank.Balance;
        Pick198("Garage",217,616);yield return Wait(4);
        Check(Mounted198("Workshop")&&R195Session.Car==9,"201 PG86");
        Pick198("Workshop",247,589);yield return Wait(4);
        Check(Mounted198("Invoice"),"201 review order");Shot("Confirm201");
        Pick198("Invoice",1053,745);yield return Wait(3);
        Check(Mounted198("Workshop")&&balance201==R201Bank.Balance&&!R201Bank.Owned(9),"201 cancel untouched");
        Pick198("Workshop",240,587);yield return Wait(3);
        Pick198("Invoice",474,744);yield return Wait(3);
        Check(Mounted198("Workshop")&&balance201-R201Bank.Price(9)==R201Bank.Balance&&R201Bank.Owned(9),"201 purchase");
        Pick198("Workshop",265,344);yield return Wait(3);
        Check(Mounted198("Parts"),"201 part levels");Shot("Parts201");
        Pick198("Parts",247,403);yield return Wait(3);
        Check(Mounted198("Invoice"),"201 upgrade order");
        Pick198("Invoice",458,744);yield return Wait(4);
        Check(Mounted198("Parts")&&R201Bank.Equipped(9,0)==1&&R201Bank.Balance==1650,"201 fitted");
        Pick198("Parts",241,303);yield return Wait(2);
        Check(R201Bank.Equipped(9,0)==0&&R201Bank.Balance==1650,"201 free revert");
        back196.Invoke(m195,null);back196.Invoke(m195,null);yield return Wait(2);
        Pick198("Garage",210,295);yield return Wait(2);
        back196.Invoke(m195,null);back196.Invoke(m195,null);yield return Wait(3);
        Check(Mounted198("Home")&&R195Session.Car==0,"201 home");
        // Actual recorded isolated circuit, never open a player archive.
        Pick198("Home",1213,399);yield return Wait(3);
        Check(Mounted198("Reel")&&R202Tape.Ready&&R202Tape.Count==4,"202 reel summary");Shot("Reel202");
        back196.Invoke(m195,null);yield return Wait(3);
        Pick198("Home",291,554);yield return Wait(3);
        Pick198("Career",801,190);yield return Wait(3);
        Check(Mounted198("Honours"),"202 honour room");Shot("Honours202");
        Pick198("Honours",198,744);yield return Wait(2);
        Check(Mounted198("FinalBrief")&&!R202Finale.Champion,"202 final locked");
        Pick198("FinalBrief",243,743);yield return Wait(2);
        Check(Mounted198("FinalBrief")&&!R202Finale.Engaged,"202 locked no entry");
        back196.Invoke(m195,null);yield return Wait(2);
        Pick198("Honours",554,744);yield return Wait(2);
        Check(Mounted198("Goals"),"202 goals");Shot("Goals202");
        back196.Invoke(m195,null);yield return Wait(2);
        Pick198("Honours",849,743);yield return Wait(2);
        Check(Mounted198("Trophies"),"202 trophies");Shot("Trophies202");
        back196.Invoke(m195,null);back196.Invoke(m195,null);back196.Invoke(m195,null);yield return Wait(3);
        Check(Mounted198("Home")&&R202Tape.Ready&&!R202Replay.Pending,"202 back home");
        choose196.Invoke(m195,new object[]{0,0});choose196.Invoke(m195,new object[]{0,0});
        choose196.Invoke(m195,new object[]{1,1});yield return Wait(4);
        Check(m195.ScreenName=="Grid"&&R195Session.Mode==1&&c195.worldCamera==cam,"197 time trial controls");
        bool oldGhost=R197Ghost.Enabled;
        choose196.Invoke(m195,new object[]{3,1});yield return Wait(3);
        Check(oldGhost!=R197Ghost.Enabled,"197 ghost toggle");
        choose196.Invoke(m195,new object[]{3,1});
        choose196.Invoke(m195,new object[]{4,0});yield return Wait(3);
        Check(m195.ScreenName=="Times"&&c195.worldCamera==cam&&c195.renderMode==RenderMode.WorldSpace,"197 stereo records");
        Shot("Times197");
        back196.Invoke(m195,null);choose196.Invoke(m195,new object[]{1,-1});
        back196.Invoke(m195,null);back196.Invoke(m195,null);
        Check(m195.ScreenName=="Home"&&R195Session.Mode==0,"197 back to home");
        typeof(R195Menu).GetMethod("Browse",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(m195,null);
        yield return Wait(4);
        Check(m195.ScreenName=="Off"&&!R195Session.Blocked&&!c195.gameObject.activeSelf&&vr.Phase==Stage.Browse,"195 back to VR browsing");
        Destroy(m195);yield return Wait(3);
        gate195.SetValue(null,false);
        R195Session.Configured=false;
        Shot("Entrance");var glow=FindObjectOfType<R147Hall>();
        Check(glow&&glow.ReflectedCars==12,"12 hall dyes"); int rev=glow.DyeRevisions;
        sample.confirm=true;yield return Wait(3);sample.confirm=false;
        Check(vr.Phase==Stage.Browse,"far confirmation ignored");
        sample.turn=.96f;yield return Wait(14);sample.turn=0;yield return Wait(3);
        Check(Mathf.Abs(Mathf.DeltaAngle(cam.transform.eulerAngles.y,30))<.1f,"single 30 degree snap");
        sample.turn=-.96f;yield return Wait(4);sample.turn=0;yield return Wait(4);
        if(ID>1){
            var car=hall.Book.cars[ID];
            int side=(ID%2==0?-1:1);
            sample.position+=car.root.position-new Vector3(side*2.5f,0,3.35f)+Vector3.forward*5.55f;
            sample.rotation=Quaternion.Euler(10,side*35,0);
            yield return Wait(32);
        }else{
            sample.walk=new Vector2(ID==0?-1:1,1).normalized;
            yield return Wait(92);
            sample.walk=Vector2.zero;
            for(int j=1;j<=20;j++){sample.rotation=Quaternion.Euler(10f*j/20,(ID==0?-1:1)*40f*j/20,0);yield return Wait(1);}
            yield return Wait(30);
        }
        Debug.Log($"XRTEST near {vr.Near} eye={cam.transform.position} unlock={hall.Arrival.Unlocked}");
        Check(vr.Near==ID&&hall.Arrival.Unlocked==ID,"physical approach");
        if(ID==9){
            var body=Array.Find(hall.Book.cars[9].root.GetComponentsInChildren<MeshRenderer>(),x=>x.name=="PG86_Body");
            var mat=body.sharedMaterials[0];
            Check(mat.IsKeywordEnabled("_R147_NORMAL_MAP")&&mat.GetTexture("_BumpMap")&&mat.GetTexture("_BaseMap"),"PG86 normal active "+mat.GetTexture("_BumpMap")?.name);
            Check(GameObject.Find("PG86 cabin 3")!=null,"PG86 new seat present");
        }
        Shot("Near");Eyes("Pair");
        var shop=hall.Garage;
        var still=cam.transform.position;
        sample.workshop=true;yield return Wait(4);sample.workshop=false;yield return Wait(3);
        Check(shop.Active==ID&&shop.InVR,"open workshop");
        var survey=hall.GetComponent<R176Studio>();Debug.Log($"XRTEST after switch updates={survey.Updates} faces={survey.Submitted} glass={survey.Refracting}");
        Check(survey&&survey.Submitted==desktopFaces&&survey.Updates==desktopCount&&!survey.Refracting,"VR survey disabled");
        Check(R174Detail.GalleryXR&&R174Detail.ExhibitLevel(ID)==0,"pinned VR showroom");
        if(ID==0)Check(R174Detail.ExhibitBodyFaces==202316,"VR near geometry");
        Check(Vector3.Distance(still,cam.transform.position)<.0002f,"no forced VR movement");
        sample.walk=Vector2.right;yield return Wait(7);sample.walk=Vector2.zero;yield return Wait(3);
        Check(shop.Preview.paint==1,"thumbstick hold one step");
        sample.rack=true;yield return Wait(3);sample.rack=false;yield return Wait(3);
        Check(shop.Preview.paint==0&&shop.Preview.rim==ID,"reset preview");
        sample.walk=Vector2.right;yield return Wait(2);sample.walk=Vector2.zero;yield return Wait(2);
        sample.cancel=true;yield return Wait(3);sample.cancel=false;yield return Wait(3);
        Check(shop.Active<0&&shop.Coats[ID].Index==0&&vr.Phase==Stage.Browse,"cancel preview");
        if(ID==5){
            var unit=R154Rally.Current;
            Check(unit&&!unit.Pod.Mounted,"rally stand without rack");
            sample.rack=true;yield return Wait(6);
            Check(unit.Pod.Mounted&&unit.Pod.Hardware.enabled&&unit.Pod.Emitters.enabled,"VR held Y single mount");
            Shot("StandOn");sample.rack=false;yield return Wait(3);
            sample.rack=true;yield return Wait(2);sample.rack=false;yield return Wait(2);
            Check(!unit.Pod.Mounted,"VR unmount");Shot("StandOff");
            sample.rack=true;yield return Wait(3);sample.rack=false;yield return Wait(3);
            Check(R154Rally.Mode==R154Rally.Choice.Auto,"VR reset auto");
        }
        var previous=cam.transform.position;
        sample.confirm=true;yield return Phase203(Stage.Wait,.52f);
        Check(vr.Phase==Stage.Wait&&hall.Arrival.Door.Angle>53,"open and hold");
        Shot("Door");
        sample.confirm=false;yield return Wait(5);
        sample.position+=new Vector3(.08f,-.11f,.09f);
        yield return Wait(3);
        var lean=cam.transform.position;
        sample.tracked=false;yield return Wait(1);sample.tracked=true;yield return Wait(1);
        Check(vr.Opacity<.01f,"one dropped sample has no blackout");
        sample.tracked=false;yield return Real203(.5f);
        Check(vr.Opacity>.99f&&vr.Phase==Stage.Wait,"tracking loss");
        sample.position+=Vector3.right*.5f;
        sample.tracked=true;yield return Real203(.64f);
        Check(Vector3.Distance(cam.transform.position,lean)<.001f&&vr.Opacity<.01f,"tracking recovery without jump");
        sample.cancel=true;yield return Wait(1);sample.cancel=false;yield return Phase203(Stage.Browse,0);yield return Wait(20);
        Check(vr.Phase==Stage.Browse&&hall.Selected==-1&&Vector3.Distance(cam.transform.position,previous)<.002f,"cancel and return");
        yield return Wait(26);
        Check(hall.Book.cars[ID].root.GetComponent<R148Door>()==null,"released cancelled rig");
        if(film){
            sample.walk=Vector2.down;yield return Wait(44);
            sample.walk=Vector2.zero;yield return Wait(56);
            recording=AudioRenderer.Start();audio=File.Create(folder+"native.f32");
            Debug.Log("EXPO AUDIO "+recording+" "+AudioSettings.outputSampleRate+" "+AudioSettings.speakerMode);
        }
        if(film){
            sample.walk=Vector2.up;yield return Wait(44);
            sample.walk=Vector2.zero;yield return Wait(35);
            Check(hall.Arrival.Unlocked==ID,"reapproach");
            if(ID==5){
                sample.rack=true;yield return Wait(4);sample.rack=false;yield return Wait(24);
                Check(R154Rally.Current.Pod.Mounted,"second mount");
            }
        }
        if(ID==5&&!film){
            sample.rack=true;yield return Wait(4);sample.rack=false;yield return Wait(8);
            Check(R154Rally.Current.Pod.Mounted,"second mount");
        }
        yield return Wait(18);
        sample.workshop=true;yield return Wait(4);sample.workshop=false;yield return Wait(7);
        var holdRotation=sample.rotation;
        for(int j=1;j<=14;j++){sample.rotation=holdRotation*Quaternion.Euler(0,13*Mathf.SmoothStep(0,1,j/14f),0);yield return Wait(1);}
        int show=film?10:3;
        foreach(var axis in new[]{Vector2.right,Vector2.down,Vector2.right,Vector2.down,Vector2.left,Vector2.down,Vector2.right}){
            sample.walk=axis;yield return Wait(3);sample.walk=Vector2.zero;yield return Wait(show);
            if(shop.Row==1)Shot("WheelChoice");
        }
        Shot("Menu");Eyes("Panel");
        var config=shop.Preview;
        Check(config.paint==1&&config.rim==(ID+1)%12&&config.finish==3&&config.brake==(R155Garage.Spec.Factory(ID).brake+1)%4,"four selections");
        sample.confirm=true;yield return Wait(5);sample.confirm=false;yield return Wait(3);
        Check(shop.Active<0&&vr.Phase==Stage.Browse,"confirm without boarding");
        for(int j=1;j<=14;j++){sample.rotation=holdRotation*Quaternion.Euler(0,13*Mathf.SmoothStep(1,0,j/14f),0);yield return Wait(1);}
        Shot("Tuned");yield return Wait(10);Check(glow.DyeRevisions>rev,"paint revision reflected");
        Debug.Log($"XRTEST R165 hall sources={glow.ReflectedCars} updates={glow.DyeRevisions}");
        sample.confirm=true;yield return Wait(3);sample.confirm=false;yield return Phase203(Stage.Wait,.53f);
        Check(vr.Phase==Stage.Wait,"second visit");Shot("Wait");
        Check(hall.Arrival.LightBay==ID&&hall.Arrival.Footwell>.9f&&hall.Arrival.SillLight>.9f,"open courtesy lights in wait");
        if(ID==9){
            var liner=GameObject.Find("PG86_Door_F_R trim");
            Check(liner&&liner.transform.IsChildOf(hall.Arrival.Door.Hinge),"door trim linked");
        }
        var from=sample.rotation;
        var basePos=cam.transform.position;
        for(int k=1;k<=44;k++){
            float ease=Mathf.Sin(k*Mathf.PI/44);
            sample.rotation=from*Quaternion.Euler(10*ease,13*ease,0);sample.position+=Vector3.up*(k<23?-.004f:.004f);
            yield return Wait(1);
            if(k==22){Shot("Inspect");Check(Mathf.Abs(cam.transform.position.y-basePos.y+.088f)<.002f,"physical lean");}
        }
        sample.confirm=true;yield return Wait(2);sample.confirm=false;yield return Phase203(Stage.Seated,.29f);
        var calibratedHead=sample.position;
        var door=hall.Arrival.Door;
        Check(vr.Phase==Stage.Seated&&Vector3.Distance(cam.transform.position,door.Seat)<.002f,"seat centre");
        Shot("Seat");Eyes("SeatPair");
        for(int j=1;j<=64;j++){
            sample.rotation=from*Quaternion.Euler(0,door.Side*56*Mathf.SmoothStep(0,1,j/31f),0);
            yield return Wait(1);
            while(vr&&vr.Phase==Stage.Seated&&hall.Arrival.ActionTime<1.35f+j/30f)yield return Wait(1);
            if(j==34)Shot("Open");
            if(j==59)Shot("Close");
        }
        Check(door.Angle<1,"door shut");
        Check(hall.Arrival.SillLight<.01f&&hall.Arrival.DoorLight<.01f,"door lamp cutoff");
        for(int j=1;j<=16;j++){sample.rotation=from*Quaternion.Euler(0,door.Side*56*(1-Mathf.SmoothStep(0,1,j/16f)),0);yield return Wait(1);}
        while(vr&&vr.Phase!=Stage.Depart)yield return null;
        for(int j=0;j<9&&vr;j++){yield return null;if(vr)Capture();}
        Debug.Log("EXPO cut frame="+frame);
        while(!FindObjectOfType<R10Fleet>())yield return null;
        yield return null;yield return null;
        var director=FindObjectOfType<XrViewDirector>();cam=director.ActiveCamera;
        var driver=FindObjectOfType<PlayerVehicleSwitcher>();
        var radio=FindObjectOfType<R09Soundscape>();
        var fitted=driver.CurrentCar.GetComponent<R155Wheels>();
        var pigment=driver.CurrentCar.GetComponent<R155Paint>();
        Check(driver.CurrentIndex==ID&&pigment.Index==config.paint&&fitted.Style==config.rim&&fitted.Finish==config.finish&&fitted.Brake==config.brake,"configuration carried to grid "+config);
        if(ID==5)Check(driver.CurrentIndex==5&&R154Rally.Current&&R154Rally.Current.Pod.Mounted&&R154Rally.Mode==R154Rally.Choice.Mounted,"rack selection persists");
        Debug.Log("XRTEST race "+radio.Timbre);CheckSeat(calibratedHead,from);
        while(R148Drive.Starting&&R148Drive.Clock==0)yield return null;
        Vector3 grid=Vector3.zero;
        for(int j=0;j<153;j++){
            if(j==14){while(R148Drive.Starting&&R148Drive.Clock<.45f)yield return null;grid=driver.CurrentCar.transform.position;Check(R148Drive.Starting&&AudioListener.pause,"startup lock");}
            if(j==65){while(R148Drive.Starting&&R148Drive.Clock<2.16f)yield return null;Shot("Sweep");Check(R148Drive.Sweep>.87f,"dash");}
            if(j==146){while(R148Drive.Starting)yield return null;
                Vector3 change=driver.CurrentCar.transform.position-grid;change.y=0;
                Check(!R148Drive.Starting&&!AudioListener.pause&&driver.CurrentCar.EngineIsOn,"drive ready");
                Debug.Log("XRTEST grid drift="+change.magnitude);
                Check(change.magnitude<.25f,"no late reset");
                var ride=driver.CurrentCar.GetComponent<R157Ride>();
                var motor=FindObjectOfType<R146Motor>();
                Check(ride&&ride.enabled&&ride.Slot==ID,"suspension");
                Check(motor&&motor.Model==ID&&motor.Sources==1&&motor.Recorded,"single powertrain");
                var cabin=R10Fleet.Instance.GetComponent<R13Cockpit>();
                Check(cabin&&cabin.ChannelMask!=0,"cabin channels");
                var adaptive=driver.CurrentCar.GetComponent<R159RoadLight>();
                Check(adaptive&&adaptive.enabled&&adaptive.Model==ID&&adaptive.Mode==0,"road lighting");
                var kit=R10Fleet.Instance.GetComponent<R12Coach>();
                Check(kit&&kit.Count==2,"shared cabin batches");
                Debug.Log(motor.Describe());
                Shot("Ready");ShopLens("Day");
            }
            Capture();yield return null;
        }
        if(recording){AudioRenderer.Stop();audio.Dispose();}
        var contest=R164Race.Current;
        var gridCars=R162Rivals.Current;
        Check(contest&&R164Race.Isolated&&R164Course.Ready&&gridCars&&gridCars.Count==7&&
            gridCars.ThroughRace&&!contest.Started&&contest.Elapsed==0,"full race grid idle");
        if(contest){
            int initial=R164Race.Difficulty;
            var tier=R10Fleet.Instance.GetComponent<R160Quality>();
            Check(tier&&R172Quality.Current&&R172Quality.Current.Selection==0,"native initial");
            int old=R160Quality.Tier;
            tier.Set(3,false);yield return null;yield return null;
            Check(R172Quality.Ultra&&R160Quality.Tier==3,"desktop ultra");
            tier.Set(old,false);yield return null;
            Check(R160Quality.Tier==old,"quality restored");
            contest.SimulateVR(true);
            yield return null;yield return null;
            Check(contest.VRHUD,"stereo score layout");
            bool firstHold164=contest.HoldDifficulty(true,.5f);
            bool held164=contest.HoldDifficulty(true,.55f);
            bool twice164=contest.HoldDifficulty(true,1.5f);
            contest.HoldDifficulty(false,0);
            Check(!firstHold164&&held164&&!twice164&&R164Race.Difficulty==(initial+1)%3,"difficulty long press exactly once");
            R164Race.TrySetDifficulty(initial,false);
            Shot("StereoGrid");
            Check(R170Weather.Mode==0,"race starts dry in isolation");
            for(int k=0;k<5;k++){
                int n=(k+1)%5;
                contest.HoldWeather(true,true,.57f);
                Check(R170Weather.Mode==k,"wait for weather chord");
                contest.HoldWeather(true,true,.47f);
                contest.HoldWeather(true,true,1.1f);
                contest.HoldWeather(false,true,.2f);
                contest.HoldWeather(false,false,0);
                Check(R170Weather.Mode==n&&R164Race.Difficulty==initial&&R164Race.FieldSize==8,"weather chord once "+n);
                for(int f=0;f<18;f++)yield return null;
                Check(R170Weather.Mode==n&&contest.ContactProtected,"weather protected "+n);
                if(n==2){Check(R170Glass.Water>.25f&&R170Weather.Wet>.9f,"glass and film");Shot("Rain");}
                if(n==4){
                    var lamps=R171Night.Current;var blades=R171Wipers.Current;
                    Check(R171Event.Active&&lamps&&lamps.Strength>.99f&&lamps.Lamps>0,"rain night lit");
                    Check(blades!=null&&blades.Triangles>0&&blades.Blades>0,"wiper rig");
                    Check(R172City.Upper==486&&R172City.Shops==216,"night windows ready");
                    Shot("Night");ShopLens("Night");
                }
            }
            Check(SceneManager.GetSceneByName("Bridge_Standalone").isLoaded&&SceneManager.GetSceneByName("Ocean_Tunnel_Track").isLoaded,"bridge and ocean loaded before launch");
            bool tap=contest.HoldFieldSize(true,.56f),commit=contest.HoldFieldSize(true,.49f),repeat=contest.HoldFieldSize(true,1.1f);
            contest.HoldFieldSize(false,0);
            yield return null;yield return null;yield return null;
            Check(!tap&&commit&&!repeat&&R164Race.FieldSize==4&&gridCars.Count==3,"four cars switch once");
            Shot("Four");Check(R164Race.TrySetFieldSize(6,false),"return to six");
            yield return null;yield return null;
            Check(R164Race.FieldSize==6&&gridCars.Count==5,"six cars after reselect");
            Check(R164Race.TrySetFieldSize(8,false),"return to eight");
            yield return null;yield return null;
            Check(gridCars.Count==7&&gridCars.ModelSlot(5)==9&&gridCars.ModelSlot(6)==10,"eight grid with PG86 S34 ready");
            Check(contest.ContactProtected&&R164Race.ContactLevel==1,"VR protected on grid");
            for(int k=0;k<3;k++){
                bool before=contest.HoldContactLevel(true,.6f),on=contest.HoldContactLevel(true,.45f),again=contest.HoldContactLevel(true,1.1f);
                contest.HoldContactLevel(false,0);yield return null;yield return null;
                Check(!before&&on&&!again&&R164Race.ContactLevel==(k+2)%3&&contest.ContactProtected,"VR single toggle and protected "+k);
                if(k==0)Shot("Wild");
            }
            contest.SimulateVR(false);
            yield return null;yield return null;
            Check(!contest.VRHUD&&contest.HUDVisible,"desktop layout restored");
        }
        if(ID==5){
            for(int q=0;q<12;q++){driver.SwitchToNext();yield return null;yield return null;}
            fitted=driver.CurrentCar.GetComponent<R155Wheels>();
            pigment=driver.CurrentCar.GetComponent<R155Paint>();
            Check(FindObjectsOfType<R157Ride>().Length==1&&FindObjectsOfType<R157Powertrain>().Length==1,"one active rig and sound after twelve switches");
            Check(driver.CurrentIndex==ID&&pigment.Index==config.paint&&fitted.Style==config.rim&&fitted.Finish==config.finish&&fitted.Brake==config.brake,"configuration retained after 12 switches");
        }
        Debug.Log($"XRTEST DONE errors={failures} frames={frame}");
        EditorApplication.Exit(failures==0?0:3);
    }
}
#endif
