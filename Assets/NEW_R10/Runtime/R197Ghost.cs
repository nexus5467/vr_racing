using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using P=VRRacing.Desktop.R196Practice;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.57. Adapted from nexus5467/vr_racing main bcffc112,
    // RaceGhostController. The timed trial is the sole owner of the clock.
    // Recorded poses are keyed by elapsed time; deltas use first passage at
    // the same course station, including on a run that reversed or spun.
    [DefaultExecutionOrder(2010),DisallowMultipleComponent]
    public sealed class R197Ghost:MonoBehaviour
    {
        const string SwitchKey="VRRacing.R197.ShowGhost";
        const uint Magic=0x54534847; // GHST
        const int Format=2,Course=0x1640001,Header=32,Stride=36;
        const int MaxSeconds=3600,MaxSamples=MaxSeconds*10+16;
        const float Interval=.1f;
        static R197Ghost current;
        static bool preference=true,loadedSetting;
        static string previewPath;
        static float previewTime=-1;
        static long previewStamp,backupStamp;

        // NEW R14.58. 0% is a timing-only reference. Disabling the ghost
        // also hides the map pin and delta. Neither switch discards a recording.
        const string OpacityKey="VRRacing.R198.GhostOpacity";
        static int opacity=-1;
        public static int Opacity {
            get{
                if(opacity<0)opacity=S.Testing?80:Mathf.Clamp(PlayerPrefs.GetInt(OpacityKey,80),0,100);
                return opacity;
            }
            set{
                opacity=Mathf.Clamp(value,0,100);
                if(opacity==0&&current&&current.body)current.body.SetActive(false);
                if(!S.Testing&&!R164Race.Isolated){
                    PlayerPrefs.SetInt(OpacityKey,opacity);
                    PlayerPrefs.Save();
                }
            }
        }
        public static bool Enabled {
            get{
                if(!loadedSetting){
                    preference=S.Testing||PlayerPrefs.GetInt(SwitchKey,1)!=0;
                    loadedSetting=true;
                }
                return preference;
            }
            set{
                loadedSetting=true;preference=value;
                if(!value&&current)current.Hide();
                if(!S.Testing&&!R164Race.Isolated){
                    PlayerPrefs.SetInt(SwitchKey,value?1:0);
                    PlayerPrefs.Save();
                }
            }
        }
        // The reference remains the pre-start record until the next grid.
        public static bool HasGhost=>current&&current.reference!=null;
        public static float BestTime=>HasGhost?current.best:-1;
        public static bool HasDelta=>current&&current.comparable;
        public static float Delta=>HasDelta?current.delta:0;
        public static bool Visible=>current&&current.body&&current.body.activeSelf;
        public static Vector3 Position=>current?current.position:Vector3.zero;
        public static int GhostStage=>current?current.stage:-1;
        public static bool Saved=>current&&current.saved;
        public static int SampleCount=>current?current.samples.Count:0;
        public static string Status=>current?current.status:"";

        struct Sample {
            public float time,metres;
            public Vector3 pos;
            public Quaternion rot;
        }
        readonly List<Sample> samples=new List<Sample>(8192);
        Sample[] reference;
        int[] firstPass;
        int passCount,cursor,slot=-1,weather=-1,stage=-1;
        // NEW R14.59. Desert uses an independent key, not the shared practice
        // projection index. The save header and path both guard against mixups.
        const int Sand=7;
        static int Key=>R198Desert.Active?Sand:P.Stage;
        static float From(int leg)=>leg==Sand?R198Desert.StartAt:leg==1?R164Course.Start(1)+16:P.StartFor(leg);
        static float To(int leg)=>leg==Sand?R198Desert.FinishAt:leg==1?R164Course.End(1)-8:P.EndFor(leg);
        int leg=-1;
        bool Segment=>leg>=0;
        float StartAt=>Segment?From(leg):0;
        float EndAt=>Segment?To(leg):R164Course.Finish;
        float nextSample,best=-1,delta;
        string status="",path;
        bool recording,invalid,finished,saved,comparable,restored;
        Vector3 position;
        R164Race race;
        PlayerVehicleSwitcher roster;
        PG.CarController driver;
        GameObject body;
        Material appearance;
        Mesh shell;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics(){
            current=null;loadedSetting=false;opacity=-1;previewPath=null;
        }
        public static void Bind(R164Race owner){
            if(!owner||!S.Enabled||R199SandRace.Racing||R200Event.Timed)return;
            if(P.Active?owner.EventMode!=3:owner.EventMode!=1)return;
            if(!owner.TryGetComponent<R197Ghost>(out var component))
                component=owner.gameObject.AddComponent<R197Ghost>();
            component.race=owner;
            component.leg=Key;
            current=component;
        }
        void Start(){roster=FindObjectOfType<PlayerVehicleSwitcher>();}
        void OnDisable(){
            Hide();
            if(current==this)current=null;
        }
        void OnDestroy(){
            DestroyShell();
            if(current==this)current=null;
        }
        void Hide(){
            stage=-1;
            if(body&&body.activeSelf)body.SetActive(false);
        }
        void Select(PG.CarController car,int index,int climate){
            Hide();DestroyShell();
            driver=car;slot=index;weather=climate;cursor=passCount=0;
            path=Filename(slot,weather,leg);
            reference=Load(path,slot,weather,leg,out best,out restored);
            if(reference!=null){
                // Strictly increasing record stations allow O(log n) first-passage
                // queries even when the driver has turned around several times.
                firstPass=new int[reference.Length];
                for(int i=0;i<reference.Length;i++){
                    if(passCount==0||reference[i].metres>reference[firstPass[passCount-1]].metres)
                        firstPass[passCount++]=i;
                }
                PrepareShell();
                status=restored?"已读取影子备份":"影子就绪";
            }else{
                firstPass=null;status="本组暂无影子";
            }
            if(S.Testing)Debug.Log($"R197 GHOST grid leg={leg} slot={slot} weather={weather} best={best:F3} playback={reference?.Length??0} backup={restored} shell={(shell?shell.GetIndexCount(0)/3:0)}");
        }
        void Reject(string reason){
            invalid=true;comparable=false;status=reason;Hide();
        }
        void LateUpdate(){
            if(current!=this||finished||invalid)return;
            if(!race||!race.isActiveAndEnabled||R199SandRace.Racing||Key!=leg||
               race.EventMode!=(Segment?3:1)||!roster||!roster.CurrentCar||
               !R164Course.Ready||!race.ConfiguredRace||!S.Configured){
                if(recording)Reject("驾驶状态改变，未保存影子");
                else Hide();
                return;
            }
            int id=race.Slot;
            if((uint)id>=12||roster.CurrentIndex!=id){
                if(recording)Reject("车辆已更换，未保存影子");
                return;
            }
            int climate=R170Weather.Mode;
            if(id!=slot||roster.CurrentCar!=driver||climate!=weather){
                if(recording){Reject("条件已更换，未保存影子");return;}
                Select(roster.CurrentCar,id,climate);
            }
            // The race clock is zero until the driver actually launches.
            // Never advance playback while waiting for the route or ignition.
            if(!race.Started||Segment&&!P.Ready){Hide();return;}
            // A resumed heat can compare the original clock to a saved lap,
            // but never write a truncated recording over the full reference.
            if(Segment&&R199Resume.Resumed){
                if(S.Blocked||Time.timeScale<=0||AudioListener.pause||P.Completed){Hide();return;}
                status="续赛不更新最快轨迹";
                Follow(race.Elapsed,R164Course.PlayerMetres,driver.transform.position);
                return;
            }
            if(S.Recovered||(Segment?(R164Course.Relocated||P.Failed):
                (race.Practising||!R164Course.ValidRun))){
                Reject("本次无效，保留原轨迹");return;
            }
            if(S.Blocked||Time.timeScale<=0||AudioListener.pause){Hide();return;}
            float t=race.Elapsed,m=R164Course.PlayerMetres;
            if(t>MaxSeconds||samples.Count>=MaxSamples){
                Reject("超过录制时限");return;
            }
            var tr=driver.transform;
            if(!recording){
                if(t>.5f||(Segment?Mathf.Abs(m-StartAt)>6f:m>65f)||race.Finished){Reject("缺少发车记录");return;}
                recording=true;
                Capture(0,tr,m);
                nextSample=Interval;
                status=reference==null?"首条轨迹录制中":restored?"对照影子备份":"追踪最快影子";
            }
            if(race.Finished||Segment&&P.Completed){
                Complete(t,tr);
                return;
            }
            if(t>=nextSample||R164Course.Stage(m)!=R164Course.Stage(samples[samples.Count-1].metres)){
                if(t>samples[samples.Count-1].time)Capture(t,tr,m);
                // Carry the cadence forward without generating duplicate poses
                // to catch up after a long frame or while the game was paused.
                nextSample=(Mathf.Floor(t/Interval)+1)*Interval;
            }
            Follow(t,m,tr.position);
        }
        void Follow(float t,float m,Vector3 player){
            if(reference==null||!Enabled){comparable=false;Hide();return;}
            float target=AtStation(m);
            comparable=m>StartAt+(Segment?3:12)&&target>=0;
            delta=comparable?t-target:0;
            if(t>=best){Hide();return;}
            Pose(t,player);
        }
        void Capture(float t,Transform tr,float m){
            samples.Add(new Sample{time=t,pos=tr.position,rot=tr.rotation,metres=m});
        }
        // Called synchronously on the interpolated sector crossing, before
        // the score sheet can set timeScale=0 or block player input.
        internal static void FinishPractice(float seconds){
            var g=current;
            if(!g||!g.Segment||g.finished||g.invalid)return;
            if(R199Resume.Resumed){
                g.finished=true;g.Hide();g.status="续赛不更新最快轨迹";
                g.comparable=g.reference!=null;g.delta=g.comparable?seconds-g.best:0;
                return;
            }
            if(!P.Ready||P.Failed||g.leg!=Key||R199SandRace.Racing||S.Recovered||
                R164Course.Relocated||!g.recording||!g.driver||!g.roster||
                g.driver!=g.roster.CurrentCar||g.roster.CurrentIndex!=g.slot||
                R170Weather.Mode!=g.weather||!g.race||R164Race.Current!=g.race||
                !g.race.Started||g.race.EventMode!=3||!S.Configured){
                g.Reject("本次无效，保留原轨迹");
                return;
            }
            g.Complete(seconds,g.driver.transform);
        }
        void Complete(float t,Transform tr){
            finished=true;Hide();
            if(race.CompletedStages!=(Segment?1:7)||t<=0||t>MaxSeconds||samples.Count<10){Reject("轨迹不完整");return;}
            // The race interpolates its last physics frame at the finish.
            while(samples.Count>0&&samples[samples.Count-1].time>=t)samples.RemoveAt(samples.Count-1);
            Capture(t,tr,EndAt);
            comparable=reference!=null;
            delta=comparable?t-best:0;
            if(comparable&&t>=best){status="保留原影子";return;}
            saved=Save(t);
            status=saved?(comparable?"更新最快影子":"首条影子已保存"):"影子未写入";
            if(S.Testing)Debug.Log($"R197 GHOST saved={saved} leg={leg} slot={slot} weather={weather} seconds={t:F3} count={samples.Count}");
        }
        float AtStation(float m){
            if(m<=reference[0].metres)return 0;
            if(m>=EndAt)return best;
            int left=1,right=passCount-1;
            while(left<right){
                int mid=(left+right)/2;
                if(reference[firstPass[mid]].metres<m)left=mid+1;else right=mid;
            }
            int i=firstPass[left];
            var a=reference[i-1];var b=reference[i];
            return Mathf.Lerp(a.time,b.time,Mathf.InverseLerp(a.metres,b.metres,m));
        }
        void Pose(float t,Vector3 player){
            int last=reference.Length-2;
            if(t<reference[cursor].time)cursor=0;
            while(cursor<last&&reference[cursor+1].time<t)cursor++;
            Sample a=reference[cursor],b=reference[cursor+1];
            float u=Mathf.InverseLerp(a.time,b.time,t);
            // A portal, a lost frame or a cut at a sector boundary must never
            // draw a diagonal across the city, the sea or the driver's seat.
            if((b.pos-a.pos).sqrMagnitude>35*35||R164Course.Stage(a.metres)!=R164Course.Stage(b.metres))
                u=u<.5f?0:1;
            position=Vector3.Lerp(a.pos,b.pos,u);
            stage=R164Course.Stage(Mathf.Lerp(a.metres,b.metres,u));
            if(!body)return;
            if(Opacity==0){
                if(body.activeSelf)body.SetActive(false);
                return;
            }
            float distance=(position-player).magnitude;
            bool xr=race.ContactProtected;
            float near=xr?4.3f:3.1f,far=xr?220:330;
            if(distance<=near||distance>=far||stage!=R164Course.PlayerStage){
                if(body.activeSelf)body.SetActive(false);
                return;
            }
            float alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(near,near+4,distance))*
                Mathf.InverseLerp(far,far-35,distance);
            appearance.SetFloat(Fade,alpha*(Opacity*.01f));
            body.transform.SetPositionAndRotation(position,Quaternion.Slerp(a.rot,b.rot,u));
            if(!body.activeSelf)body.SetActive(true);
        }

        // Version 1 from main is keyed only by slot and carries no weather.
        // Never treat an unlabelled run as dry, migrate or overwrite that file.
        // Full-course archives retain their original names and header. The
        // course identifier additionally guards against a renamed leg file.
        static int Route(int segment)=>Course+segment+1;
        static string Filename(int car,int climate,int segment){
            if(segment< -1||segment>Sand||(uint)car>=12||(uint)climate>=R171Event.WeatherCount)return null;
            string folder=R199Profiles.Root;
            if(string.IsNullOrWhiteSpace(folder)||(!S.Testing&&R164Race.Isolated))return null;
            return Path.Combine(folder,"Ghosts","slot_"+car.ToString("D2")+"_weather_"+climate+(segment<0?"":segment==Sand?"_sand":"_leg_"+segment)+".bin");
        }
        static long Stamp(string file){
            var info=new FileInfo(file);
            return info.Exists?info.LastWriteTimeUtc.Ticks^info.Length:0;
        }
        internal static void Refresh199(){previewPath=null;}
        public static float PreviewSand(int slot,int weather)=>Preview(slot,weather,Sand);
        public static float Preview(int slot,int weather)=>Preview(slot,weather,-1);
        public static float Preview(int slot,int weather,int segment){
            if(segment< -1||segment>Sand)return -1;
            string file=Filename(slot,weather,segment);
            if(file==null)return -1;
            try{
                long stamp=Stamp(file),backup=Stamp(file+".bak");
                if(file!=previewPath||stamp!=previewStamp||backup!=backupStamp){
                    Load(file,slot,weather,segment,out previewTime,out _);
                    previewPath=file;previewStamp=stamp;backupStamp=backup;
                }
                return previewTime;
            }catch(Exception){return -1;}
        }
        static Sample[] Load(string file,int slot,int weather,int segment,out float seconds,out bool backup){
            seconds=-1;backup=false;
            if(file==null)return null;
            var poses=Read(file,slot,weather,segment,out seconds);
            if(poses!=null)return poses;
            poses=Read(file+".bak",slot,weather,segment,out seconds);
            backup=poses!=null;
            return poses;
        }
        // Non-security checksum over the complete header and the samples.
        static uint Check(byte[] bytes){
            uint sum=2166136261;
            unchecked{
                for(int i=0;i<bytes.Length;i++){
                    if(i>=Header-4&&i<Header)continue;
                    sum=(sum^bytes[i])*16777619;
                }
            }
            return sum;
        }
        static bool Valid(Sample value,float previous){
            float q=Quaternion.Dot(value.rot,value.rot);
            return value.time>previous&&value.time<=MaxSeconds&&value.time>=0&&
                value.metres>=0&&value.metres<=R164Course.Length&&
                value.pos.sqrMagnitude<=40000f*40000f&&q>.96f&&q<1.04f;
        }
        static Sample[] Read(string file,int car,int climate,int segment,out float seconds){
            seconds=-1;
            try{
                if(!File.Exists(file))return null;
                byte[] data;
                using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
                using(var input=new BinaryReader(stream)){
                    long length=stream.Length;
                    if(length<Header+10*Stride||length>Header+MaxSamples*Stride)return null;
                    data=input.ReadBytes((int)length);
                    if(data.Length!=length)return null;
                }
                using(var r=new BinaryReader(new MemoryStream(data,false))){
                    if(r.ReadUInt32()!=Magic||r.ReadInt32()!=Format||r.ReadInt32()!=Route(segment)||
                       r.ReadInt32()!=car||r.ReadInt32()!=climate)return null;
                    float best=r.ReadSingle();
                    int count=r.ReadInt32();
                    if(!(best>0&&best<=MaxSeconds)||count<10||count>MaxSamples||
                       data.Length!=Header+count*Stride||r.ReadUInt32()!=Check(data))return null;
                    var poses=new Sample[count];
                    int stages=0;
                    bool practice=segment>=0;
                    float start=practice?From(segment):0;
                    float end=practice?To(segment):R164Course.Finish;
                    for(int i=0;i<count;i++){
                        var pose=new Sample{
                            time=r.ReadSingle(),
                            pos=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()),
                            rot=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()),
                            metres=r.ReadSingle()
                        };
                        if(!Valid(pose,i==0?-1:poses[i-1].time))return null;
                        if(practice&&(pose.metres<start-6||pose.metres>end))return null;
                        stages|=1<<R164Course.Stage(pose.metres);
                        poses[i]=pose;
                    }
                    if(poses[0].time!=0||poses[count-1].time!=best||poses[count-1].metres!=end)return null;
                    if(practice?Mathf.Abs(poses[0].metres-start)>6f:
                       (stages!=127||poses[0].metres>65))return null;
                    seconds=best;
                    return poses;
                }
            }catch(Exception){return null;}
        }
        bool Save(float seconds){
            if(path==null||path!=Filename(slot,weather,leg)||samples.Count>MaxSamples)return false;
            try{
                byte[] data=new byte[Header+Stride*samples.Count];
                using(var w=new BinaryWriter(new MemoryStream(data,true))){
                    w.Write(Magic);w.Write(Format);w.Write(Route(leg));w.Write(slot);w.Write(weather);
                    w.Write(seconds);w.Write(samples.Count);w.Write(0U);
                    foreach(var f in samples){
                        w.Write(f.time);
                        w.Write(f.pos.x);w.Write(f.pos.y);w.Write(f.pos.z);
                        w.Write(f.rot.x);w.Write(f.rot.y);w.Write(f.rot.z);w.Write(f.rot.w);
                        w.Write(f.metres);
                    }
                    w.BaseStream.Position=Header-4;
                    w.Write(Check(data));
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string temp=path+".tmp",bak=path+".bak";
                using(var f=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None)){
                    f.Write(data,0,data.Length);f.Flush(true);
                }
                // Do not replace a known-good backup with corrupted input.
                if(Read(temp,slot,weather,leg,out var check)==null||check!=seconds)return false;
                bool mainGood=Read(path,slot,weather,leg,out var previous)!=null;
                bool backupGood=!mainGood&&Read(bak,slot,weather,leg,out previous)!=null;
                if(previous>0&&previous<=seconds)return false;
                if(File.Exists(path))File.Replace(temp,path,mainGood?bak:null);
                else File.Move(temp,path);
                previewPath=null;
                if(!mainGood&&!backupGood){
                    // No prior valid version, seed the recovery file now.
                    File.Copy(path,temp,true);
                    if(File.Exists(bak))File.Replace(temp,bak,null);
                    else File.Move(temp,bak);
                }
                return true;
            }catch(Exception ex){
                Debug.LogWarning("R197 ghost write "+ex.GetType().Name);
                return false;
            }
        }

        // The closed-door proxy for every slot already exists in R177ParkedData.
        // Read only the selected mesh. No car clone, wheel physics, reflected
        // cameras, colliders, lights, speakers or extra per-frame components.
        static readonly int Fade=Shader.PropertyToID("_Opacity");
        // Undo R147Generate's Chassis-to-Exhibit translation in stand space.
        static readonly Vector3[] Stand={
            new Vector3(-.007f,.0517f,.0163f),new Vector3(0,.015f,.0748f),
            new Vector3(0,.015f,.0606f),new Vector3(0,.015f,-.0161f),
            new Vector3(0,.015f,-.0041f),new Vector3(0,.015f,-.0564f),
            new Vector3(0,.015f,.0334f),new Vector3(0,.015f,.0146f),
            new Vector3(0,.015f,.0334f),new Vector3(0,.0952f,-.0036f),
            new Vector3(0,.1372f,.0183f),new Vector3(0,.208f,.0103f)
        };
        void PrepareShell(){
            var shader=Resources.Load<Shader>("GhostCar");
            if(!shader||!shader.isSupported)return;
            var data=Resources.Load<TextAsset>("R177ParkedData");
            if(!data)return;
            try{
                using(var b=new BinaryReader(new MemoryStream(data.bytes,false))){
                    if(b.ReadInt32()!=0x37373152)return;
                    for(int i=0;i<=slot;i++){
                        int nv=b.ReadInt32(),ni=b.ReadInt32();
                        if(nv<128||nv>4096||ni<=0||ni>15000||ni%3!=0)return;
                        if(i!=slot){b.BaseStream.Position+=nv*16+ni*2;continue;}
                        var p=new Vector3[nv];var n=new Vector3[nv];var uv=new Vector2[nv];
                        for(int j=0;j<nv;j++){
                            p[j]=new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle())-Stand[slot];
                            n[j]=new Vector3(b.ReadSByte(),b.ReadSByte(),b.ReadSByte())*(1f/127);
                            uv[j]=new Vector2(b.ReadByte(),p[j].y);
                        }
                        var triangles=new int[ni];
                        for(int j=0;j<ni;j++){
                            triangles[j]=b.ReadUInt16();
                            if(triangles[j]>=nv)return;
                        }
                        shell=new Mesh{name="R197 trial silhouette "+slot,vertices=p,normals=n,uv=uv,triangles=triangles};
                        shell.UploadMeshData(true);
                    }
                }
                appearance=new Material(shader){name="R197 timed ghost"};
                body=new GameObject("R197 Ghost "+slot);
                body.SetActive(false);
                body.transform.SetParent(transform,false);
                body.AddComponent<MeshFilter>().sharedMesh=shell;
                var renderer=body.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=appearance;
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                renderer.lightProbeUsage=LightProbeUsage.Off;
                renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                renderer.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            }catch(Exception ex){
                Debug.LogWarning("R197 ghost render "+ex.GetType().Name);
                DestroyShell();
            }finally{Resources.UnloadAsset(data);}
        }
        void DestroyShell(){
            if(body)Destroy(body);
            if(shell)Destroy(shell);
            if(appearance)Destroy(appearance);
            body=null;shell=null;appearance=null;
        }
    }
}
