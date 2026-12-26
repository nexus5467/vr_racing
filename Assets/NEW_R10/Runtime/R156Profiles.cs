using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace VRRacing.Desktop
{
    // One local profile per OS user and product. Nothing in the install directory.
    internal static class R156Profiles
    {
        [Serializable] sealed class Save {
            public int version;
            public int rack;
            public R155Garage.Spec[] cars;
            public int complete;
        }
        public static string FilePath {
            get {
#if UNITY_EDITOR
                // Batch captures must never touch a player's settings, even if
                // the editor uses the same company/product as the Windows build.
                if(Application.isBatchMode){
                    var dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../Library/R156ProfileQA"));
                    return Path.Combine(dir,"garage.json");
                }
#endif
                return Path.Combine(Application.persistentDataPath,"Garage","garage.json");
            }
        }
        static bool Valid(R155Garage.Spec s){
            return (uint)s.paint<8&&(uint)s.rim<12&&(uint)s.finish<4&&(uint)s.brake<4;
        }
        static bool primaryGood;
        public static bool WriteError {get; private set;}
        static bool Read(string path,R155Garage.Spec[] table,out int rack){
            rack=0;
            try{
                if(!File.Exists(path)||new FileInfo(path).Length>32768)return false;
                var data=JsonUtility.FromJson<Save>(File.ReadAllText(path,Encoding.UTF8));
                if(data==null||data.version!=1||data.complete!=156||data.cars==null||
                    data.cars.Length!=table.Length||(uint)data.rack>=3)return false;
                foreach(var item in data.cars)if(!Valid(item))return false;
                Array.Copy(data.cars,table,table.Length);
                rack=data.rack;
                return true;
            }catch(Exception e) when(e is IOException||e is UnauthorizedAccessException||e is ArgumentException){
                return false;
            }
        }
        public static R154Rally.Choice Restore(R155Garage.Spec[] table){
            WriteError=false;
            var path=FilePath;
            primaryGood=Read(path,table,out var rack);
            if(primaryGood)Debug.Log("R156 garage restored 12");
            else if(Read(path+".bak",table,out rack))Debug.LogWarning("R156 garage recovered from backup");
            else if(File.Exists(path))Debug.LogWarning("R156 invalid garage profile, retaining factory options");
            return (R154Rally.Choice)rack;
        }
        public static void Write(R155Garage.Spec[] table,R154Rally.Choice rack){
            try{
                var path=FilePath;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var tmp=path+".new";
                byte[] bytes=Encoding.UTF8.GetBytes(JsonUtility.ToJson(new Save{
                    version=1,rack=(int)rack,cars=table,complete=156
                },true));
                using(var f=new FileStream(tmp,FileMode.Create,FileAccess.Write,FileShare.None)){
                    f.Write(bytes,0,bytes.Length);f.Flush(true);
                }
                // Last known good copy survives a damaged primary.
                if(File.Exists(path))File.Replace(tmp,path,primaryGood?path+".bak":null);
                else File.Move(tmp,path);
                primaryGood=true;WriteError=false;
            }catch(Exception e) when(e is IOException||e is UnauthorizedAccessException||e is NotSupportedException){
                WriteError=true;
                Debug.LogWarning("R156 garage settings retained for this session only: "+e.GetType().Name);
            }
        }
    }
}
