using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using S=VRRacing.Desktop.R195Session;
using M=VRRacing.Desktop.R198Music;

namespace VRRacing.Desktop
{
    // NEW R14.58. Only local filenames are persisted. Never import media into Assets.
    internal static class R198Music
    {
        [Serializable] sealed class State
        {
            public string folder="",song="";
            public List<string> skip=new List<string>();
            public bool local;
            public int gain=80,mode;
        }
        static State st;
        static readonly List<string> files=new List<string>(),queue=new List<string>();
        static string Root=>S.Testing?S.TestDirectory:Path.Combine(Application.persistentDataPath,"Career");
        static string FileName=>Path.Combine(Root,"radio198.json");
        public static string Default=>Path.Combine(S.Testing?(Root??""):Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),"VR Racing");
        public static string Folder=>st.folder;
        public static int Gain=>st.gain;
        public static int Mode=>st.mode;
        public static bool Active=>st!=null&&st.local&&queue.Count!=0;
        public static string Song=>Active?st.song:"";
        public static int Index=>queue.IndexOf(Song);
        public static int Count=>queue.Count;
        public static int Files=>files.Count;
        public static string At(int i)=>i>=0&&i<Files?files[i]:"";
        public static bool Included(int i)=>queue.Contains(At(i));
        public static string Label=>Mode==0?"列表循环":Mode==1?"单曲循环":"随机播放";
        public static string Note{get;private set;}
        public static int Version{get;private set;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){st=null;queue.Clear();files.Clear();Version=0;}
        public static void Load(){
            if(st!=null)return;
            st=new State();
            if(string.IsNullOrEmpty(Root)){st.folder="";return;}
            try{
                if(File.Exists(FileName)&&new FileInfo(FileName).Length<524288)
                    st=JsonUtility.FromJson<State>(File.ReadAllText(FileName))??new State();
            }catch(Exception){st=new State();}
            if(st.skip==null)st.skip=new List<string>();
            st.gain=Mathf.Clamp(st.gain,0,100);st.mode=Mathf.Clamp(st.mode,0,2);
            if(!Local(st.folder))st.folder=Default;
            if(st.local)Scan();
        }
        static bool Local(string path){
            try{
                if(string.IsNullOrEmpty(path)||path.Length<3||path[1]!=':'||!char.IsLetter(path[0])||
                    (path[2]!='\\'&&path[2]!='/')||path.IndexOf(':',2)>=0)return false;
                var drive=new DriveInfo(Path.GetPathRoot(path));
                return drive.DriveType==DriveType.Fixed||drive.DriveType==DriveType.Removable;
            }catch(Exception){return false;}
        }
        static void Save(){
            if(string.IsNullOrEmpty(Root))return;
            try{
                Directory.CreateDirectory(Root);
                string p=FileName;
                File.WriteAllText(p+".tmp",JsonUtility.ToJson(st));
                if(File.Exists(p))File.Replace(p+".tmp",p,null);else File.Move(p+".tmp",p);
            }catch(Exception){Note="无法保存歌单，本次设置仍可用";}
        }
        public static void Scan(){
            Load();files.Clear();Note="";
            try{
                if(st.folder==Default&&Local(st.folder))Directory.CreateDirectory(st.folder);
                if(!Local(st.folder)||!Directory.Exists(st.folder))throw new IOException();
                int seen=0;
                foreach(var path in Directory.EnumerateFiles(st.folder)){
                    if(++seen>4096||files.Count>=256){Note="目录较大，已达到检索上限";break;}
                    var ext=Path.GetExtension(path).ToLowerInvariant();
                    if(ext!=".ogg"&&ext!=".wav"&&ext!=".mp3")continue;
                    var f=new FileInfo(path);
                    if(f.Length>0&&f.Length<=67108864&&(f.Attributes&FileAttributes.ReparsePoint)==0)files.Add(f.Name);
                }
                files.Sort(StringComparer.OrdinalIgnoreCase);
                if(files.Count==0)Note="未找到可播放的文件，使用内置音响";
            }catch(Exception){Note="目录不可用，已回到内置音响";}
            Rebuild();Version++;
        }
        static void Rebuild(){
            queue.Clear();
            foreach(var file in files)if(!st.skip.Contains(file))queue.Add(file);
            if(queue.Count>0&&!queue.Contains(st.song))st.song=queue[0];
        }
        public static bool ChangeFolder(string value){
            value=(value??"").Trim().Trim('"');
            if(!Local(value))return false;
            try{
                value=Path.GetFullPath(value);
                if(!Directory.Exists(value)&&value!=Default)return false;
                if(!string.Equals(st.folder,value,StringComparison.OrdinalIgnoreCase)){
                    st.folder=value;st.skip.Clear();st.song="";
                }
                Scan();st.local=Count>0;Save();return true;
            }catch(Exception){return false;}
        }
        public static void Edit(int op,int dir,int pos){
            string file=At(pos);
            if(op==0){if(Count>0)st.local=!Active;else Note="请先添加本地曲目";}
            if(op==2&&file!=""){st.skip.Remove(file);Rebuild();st.song=file;st.local=true;}
            if(op==3&&file!=""){if(!st.skip.Remove(file))st.skip.Add(file);Rebuild();}
            if(op==4)st.mode=(st.mode+3+dir)%3;
            if(op==5)st.gain=Mathf.Clamp(st.gain+dir*5,0,100);
            if(op<=3)Version++;
            Save();
        }
        public static void Advance(int dir,bool natural=false){
            if(!Active)return;
            if(natural&&Mode==2&&Count>1)dir=UnityEngine.Random.Range(1,Count);
            st.song=queue[(Index+Count+dir)%Count];Version++;
            if(!natural)Save();
        }
        public static void Fallback(){Note="解码失败，已切回内置音响";st.local=false;Version++;}
    }

    internal sealed class R198MusicPlayer:MonoBehaviour
    {
        AudioSource speaker;
        AudioLowPassFilter filter;
        UnityWebRequest request;
        int token=-1;
        bool playing;
        public float Seconds=>speaker&&speaker.clip?speaker.time:0;
        public float Duration=>speaker&&speaker.clip?speaker.clip.length:0;
        void Awake(){
            speaker=gameObject.AddComponent<AudioSource>();
            speaker.volume=0;speaker.playOnAwake=false;speaker.priority=40;
            filter=gameObject.AddComponent<AudioLowPassFilter>();filter.enabled=false;
        }
        void Clear(){
            if(request!=null){request.Abort();request.Dispose();request=null;}
            if(speaker&&speaker.clip){speaker.Stop();Destroy(speaker.clip);speaker.clip=null;}
            playing=false;
        }
        void OnDestroy(){Clear();}
        public void Mix(bool on,float level,float outside,float dt){
            if(token!=M.Version){Clear();token=M.Version;}
            if(!M.Active||AudioListener.pause)return;
            if(!on){if(playing){speaker.Pause();playing=false;}return;}
            if(!speaker.clip){
                try{
                    if(request==null){
                        var file=Path.Combine(M.Folder,M.Song);
                        string ext=Path.GetExtension(file).ToLowerInvariant();
                        var kind=ext==".wav"?AudioType.WAV:ext==".ogg"?AudioType.OGGVORBIS:AudioType.MPEG;
                        request=UnityWebRequestMultimedia.GetAudioClip(new Uri(file).AbsoluteUri,kind);
                        ((DownloadHandlerAudioClip)request.downloadHandler).streamAudio=true;
                        request.SendWebRequest();return;
                    }
                    if(!request.isDone)return;
                    if(request.result==UnityWebRequest.Result.Success)speaker.clip=DownloadHandlerAudioClip.GetContent(request);
                    request.Dispose();request=null;
                    if(!speaker.clip||speaker.clip.length<=0){Clear();M.Fallback();return;}
                    speaker.volume=0;speaker.Play();playing=true;
                }catch(Exception){Clear();M.Fallback();return;}
            }
            if(!playing){speaker.UnPause();playing=true;}
            else if(!speaker.isPlaying&&speaker.clip.loadState==AudioDataLoadState.Loaded){M.Advance(1,true);return;}
            speaker.loop=M.Mode==1;
            filter.enabled=outside>.001f;
            if(filter.enabled)filter.cutoffFrequency=Mathf.Lerp(19000,3150,outside);
            speaker.volume=Mathf.MoveTowards(speaker.volume,level*(.01f*M.Gain),dt*2);
        }
    }
}
