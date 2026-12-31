using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.59. No player-generated text is used as a path. Slot 0 owns the
    // existing files directly under Career. The others own isolated subfolders.
    public static class R199Profiles
    {
        const int Slots=3;
        const string DriverFile="driver199.json",RecordsFile="records199.json";
        static string origin,root,driver;
        static int slot;
        static bool loaded,dirty,recordsRepaired,locked;
        static readonly Dictionary<string,float> values=new Dictionary<string,float>(StringComparer.Ordinal);
        static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        [Serializable] sealed class Identity { public int version; public string name; }
        [Serializable] sealed class Row { public string key; public float value; }
        [Serializable] sealed class Scores { public int version; public List<Row> items; public string end; }
        [Serializable] sealed class Progress { public int campaignXP=0; }
        [Serializable] sealed class Stats { public int finishes=0,wins=0; }
        static string RealBase=>S.Testing?S.TestDirectory:Path.Combine(Application.persistentDataPath,"Career");
        static string Admin=>Path.Combine(origin,"Profiles199");
        static string Selector=>Path.Combine(Admin,"active.txt");
        static string Folder(int id)=>id==0?origin:Path.Combine(Admin,"driver"+(id+1));
        static string Store(int id,string label)=>Path.Combine(Admin,"driver"+(id+1)+"."+label+".sav");
        static string Pending(int id)=>Store(id,"rollback");
        public static string Root { get{Ensure();return locked?null:root;} }
        public static bool Persistent=>!string.IsNullOrEmpty(Root);
        public static int Slot { get{Ensure();return slot;} }
        public static string Name { get{Ensure();return driver;} }
        public static string Key(string key)=>Slot==0?key:"VRRacing.Driver"+(slot+1)+"."+key;
        public static bool Failed {get;private set;}
        public const int NameLimit=12;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){
            origin=root=null;driver="车手 01";slot=0;locked=false;ResetRecords();
        }
        static void ResetRecords(){
            R201Bank.Reset();
            values.Clear();loaded=dirty=recordsRepaired=Failed=false;
        }
        static int ReadSelector(string path){
            if(!File.Exists(path)||new FileInfo(path).Length>8)return -1;
            return int.TryParse(File.ReadAllText(path),out int id)&&(uint)id<Slots?id:-1;
        }
        static void Ensure(){
            var target=RealBase;
            if(target==origin&&driver!=null)return;
            Reset();
            if(string.IsNullOrWhiteSpace(target))return;
            origin=target;
            try{
                Guard(Admin);Guard(Selector);Guard(Selector+".bak");
                int id=ReadSelector(Selector);
                if(id<0)id=ReadSelector(Selector+".bak");
                slot=id<0?0:id;
                root=Folder(slot);
                Recover(slot);
                driver=DriverAt(slot);
            }catch(Exception e){
                locked=Failed=true;Warn("open",e);
            }
        }
        static void Warn(string action,Exception e){
            Debug.LogWarning("R199 profiles "+action+" "+e.GetType().Name);
        }
        // The OS may redirect the user's home. Everything inside the chosen
        // Career folder, including staged backups, must be a regular object.
        internal static void Guard(string path){
            string baseName=Path.GetFullPath(origin).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            string p=Path.GetFullPath(path);
            if(p!=baseName&&!p.StartsWith(baseName+Path.DirectorySeparatorChar,StringComparison.Ordinal))
                throw new IOException("outside career");
            for(;;){
                try{
                    if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("linked save data");
                }catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
                if(p==baseName)return;
                p=Path.GetDirectoryName(p);
                if(string.IsNullOrEmpty(p))throw new IOException("outside career");
            }
        }
        static T Read<T>(string file,int limit=32768) where T:class{
            try{
                Guard(file);
                if(!File.Exists(file)||new FileInfo(file).Length>limit)return null;
                return JsonUtility.FromJson<T>(File.ReadAllText(file,Utf8));
            }catch(Exception){return null;}
        }
        // NEW RC1. Slot data shares the same path checks and unique temp
        // files. Keep the last known-good backup if we opened its fallback.
        internal static void Atomic(string file,string text,bool preserveBackup=false,bool repairPair=false){
            Guard(file);Guard(file+".bak");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllText(tmp,text,Utf8);
                if(text.Length<=16384&&File.ReadAllText(tmp,Utf8)!=text)throw new IOException("incomplete save");
                if(File.Exists(file))File.Replace(tmp,file,preserveBackup?null:file+".bak");
                else File.Move(tmp,file);
                if(repairPair||!File.Exists(file+".bak"))File.Copy(file,file+".bak",repairPair);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        public static string Clean(string input){
            if(string.IsNullOrEmpty(input))return "";
            var b=new StringBuilder(NameLimit);
            foreach(var c in input){
                if(b.Length==NameLimit)break;
                if(char.IsLetterOrDigit(c)||c=='-'||c=='_'||c=='·'||c==' '||c=='.')b.Append(c);
            }
            return b.ToString().Trim();
        }
        public static string DriverAt(int id){
            Ensure();
            if((uint)id>=Slots)return "";
            if(origin!=null){
                string file=Path.Combine(Folder(id),DriverFile);
                for(int i=0;i<2;i++){
                    var a=Read<Identity>(i==0?file:file+".bak",1024);
                    string label=a!=null&&a.version==1?Clean(a.name):"";
                    if(label.Length!=0)return label;
                }
            }
            return "车手 0"+(id+1);
        }
        public static string StatsAt(int id){
            Ensure();
            if((uint)id>=Slots||origin==null)return "未连接";
            var dir=Folder(id);
            var s=Read<Stats>(Path.Combine(dir,"career-v1.json"))??Read<Stats>(Path.Combine(dir,"career-v1.json.bak"));
            var c=Read<Progress>(Path.Combine(dir,"progress-v2.json"))??Read<Progress>(Path.Combine(dir,"progress-v2.json.bak"));
            if(s==null&&c==null&&!File.Exists(Path.Combine(dir,DriverFile))&&!File.Exists(Path.Combine(dir,R201Bank.FileName)))return id==slot?"初次驾驶":"空位    /    选择后创建";
            return (s?.finishes??0)+" 次完赛    "+(s?.wins??0)+" 冠    "+(c?.campaignXP??0)+" XP";
        }
        public static bool Rename(string label){
            label=Clean(label);
            if(!Persistent||label.Length==0)return false;
            try{
                string path=Path.Combine(root,DriverFile);
                var prior=Read<Identity>(path,1024);
                Atomic(path,JsonUtility.ToJson(new Identity{version=1,name=label}),
                    prior==null||prior.version!=1||Clean(prior.name).Length==0);
                driver=label;return true;
            }catch(Exception e){Warn("rename",e);return false;}
        }
        public static bool Select(int id){
            Ensure();
            if((uint)id>=Slots||origin==null||locked||!Save())return false;
            if(id==slot)return true;
            try{
                Recover(id);
                string next=Folder(id);
                Guard(next);Directory.CreateDirectory(next);
                var name=DriverAt(id);
                if(!File.Exists(Path.Combine(next,DriverFile))&&!File.Exists(Path.Combine(next,DriverFile+".bak")))
                    Atomic(Path.Combine(next,DriverFile),JsonUtility.ToJson(new Identity{version=1,name=name}));
                Guard(Selector);
                Atomic(Selector,id.ToString(),ReadSelector(Selector)<0);
                slot=id;root=next;driver=name;
                ResetRecords();return true;
            }catch(Exception e){Warn("switch",e);return false;}
        }

        // Personal records and archived groups use the old keys but new
        // per-driver files. Only the original driver can see legacy values.
        // Never mutate PlayerPrefs: these legacy keys remain a read-only base.
        static bool Valid(string key,float value){
            return !string.IsNullOrEmpty(key)&&key.Length<=190&&!float.IsNaN(value)&&!float.IsInfinity(value);
        }
        static bool ReadScores(string file){
            var rec=Read<Scores>(file,8388608);
            if(rec==null||rec.version!=1||rec.end!="ok"||rec.items==null)return false;
            foreach(var row in rec.items){
                if(row==null||!Valid(row.key,row.value)||values.ContainsKey(row.key)){values.Clear();return false;}
                values.Add(row.key,row.value);
            }
            return true;
        }
        static void LoadScores(){
            Ensure();if(loaded)return;
            loaded=true;
            if(root==null||locked)return;
            string path=Path.Combine(root,RecordsFile);
            if(!ReadScores(path)){
                recordsRepaired=ReadScores(path+".bak");
                if(!recordsRepaired&&(File.Exists(path)||File.Exists(path+".bak")))Failed=true;
            }
        }
        public static float GetFloat(string key,float fallback=0){
            LoadScores();
            if(values.TryGetValue(key,out var value))return value;
            return S.Testing||slot!=0||locked?fallback:PlayerPrefs.GetFloat(key,fallback);
        }
        public static int GetInt(string key,int fallback=0){
            LoadScores();
            if(values.TryGetValue(key,out var value))return (int)value;
            return S.Testing||slot!=0||locked?fallback:PlayerPrefs.GetInt(key,fallback);
        }
        public static void SetFloat(string key,float value){
            LoadScores();
            if(!Valid(key,value))throw new ArgumentException("invalid score");
            values[key]=value;dirty=true;
        }
        public static void SetInt(string key,int value)=>SetFloat(key,value);
        public static bool Save(){
            Ensure();
            if(locked||!R201Bank.Flush())return false;
            if(!dirty)return true;
            if(root==null)return false;
            try{
                var rows=new List<Row>(values.Count);
                foreach(var item in values)rows.Add(new Row{key=item.Key,value=item.Value});
                Atomic(Path.Combine(root,RecordsFile),JsonUtility.ToJson(new Scores{version=1,items=rows,end="ok"}),recordsRepaired);
                dirty=recordsRepaired=Failed=false;return true;
            }catch(Exception e){Warn("record",e);Failed=true;return false;}
        }

        // A snapshot has a digest of its bounded header and every byte of
        // driver-owned data. Never walk the Career tree or follow junctions.
        const int Magic=0x39445352,Limit=8*1024*1024;
        static readonly string[] Groups={"Ghosts","Splits","History"};
        static readonly string[] Profiles={"career-v1.json","progress-v1.json","progress-v2.json",DriverFile,RecordsFile,
            "resume199.json","season199.json",R201Bank.FileName,"race202.bin","pending202.bin"};
        static bool Owned(string name){
            if(name.EndsWith(".bak",StringComparison.Ordinal))name=name.Substring(0,name.Length-4);
            if(Array.IndexOf(Profiles,name)>=0)return true;
            if(name.Length>110)return false;
            if(!(name.StartsWith("Ghosts/slot_",StringComparison.Ordinal)&&name.EndsWith(".bin",StringComparison.Ordinal))&&
               !(name.StartsWith("Splits/last_",StringComparison.Ordinal)&&name.EndsWith(".json",StringComparison.Ordinal))&&
               !(name.StartsWith("History/",StringComparison.Ordinal)&&name.EndsWith(".json",StringComparison.Ordinal)))return false;
            int start=name.IndexOf('/')+1,end=name.LastIndexOf('.');
            if(start>=end)return false;
            for(int i=start;i<end;i++){
                char c=name[i];
                if(c!='_'&&!(c>='0'&&c<='9')&&!(c>='a'&&c<='z')&&!(c>='A'&&c<='Z'))return false;
            }
            return true;
        }
        static List<string> Files(int id){
            string dir=Folder(id);
            Guard(dir);
            var list=new List<string>();
            foreach(string n in Profiles){
                if(File.Exists(Path.Combine(dir,n)))list.Add(n);
                if(File.Exists(Path.Combine(dir,n+".bak")))list.Add(n+".bak");
            }
            foreach(var group in Groups){
                string path=Path.Combine(dir,group);
                Guard(path);
                if(Directory.Exists(path))foreach(string f in Directory.EnumerateFiles(path)){
                    string n=group+"/"+Path.GetFileName(f);
                    if(Owned(n))list.Add(n);
                }
            }
            foreach(string n in list)Guard(Path.Combine(dir,n));
            return list;
        }
        static void Install(string temp,string dest){
            Guard(temp);Guard(dest);
            if(File.Exists(dest))File.Replace(temp,dest,null);
            else File.Move(temp,dest);
        }
        static void Capture(int id,string dest){
            var files=Files(id);
            Guard(dest);Directory.CreateDirectory(Admin);
            string temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None))
                using(var writer=new BinaryWriter(stream,Utf8,true)){
                    writer.Write(new byte[32]);writer.Write(Magic);writer.Write(id);writer.Write(files.Count);
                    foreach(string name in files){
                        using(var src=File.OpenRead(Path.Combine(Folder(id),name))){
                            if(src.Length>Limit)throw new IOException("oversize entry");
                            var file=Utf8.GetBytes(name);
                            writer.Write((byte)file.Length);writer.Write(file);writer.Write((int)src.Length);
                            src.CopyTo(stream);
                        }
                    }
                    writer.Flush();
                    stream.Position=32;
                    byte[] digest;
                    using(var hash=SHA256.Create())digest=hash.ComputeHash(stream);
                    stream.Position=0;writer.Write(digest);writer.Flush();stream.Flush(true);
                }
                using(var stream=File.OpenRead(temp))ReadArchive(stream,id,false);
                Install(temp,dest);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        static void ReadArchive(FileStream stream,int id,bool apply){
            stream.Position=0;
            string target=Folder(id);
            var contents=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using(var reader=new BinaryReader(stream,Utf8,true)){
                if(!apply){
                    if(stream.Length<44)throw new InvalidDataException();
                    var stored=reader.ReadBytes(32);
                    using(var hash=SHA256.Create()){
                        var digest=hash.ComputeHash(stream);
                        for(int i=0;i<32;i++)if(digest[i]!=stored[i])throw new InvalidDataException();
                    }
                }
                stream.Position=32;
                if(reader.ReadInt32()!=Magic||reader.ReadInt32()!=id)throw new InvalidDataException();
                int count=reader.ReadInt32();
                if(count<0||count>100000)throw new InvalidDataException();
                for(int i=0;i<count;i++){
                    string name=Utf8.GetString(reader.ReadBytes(reader.ReadByte()));
                    int length=reader.ReadInt32();
                    if(!Owned(name)||!contents.Add(name)||(uint)length>Limit||stream.Length-stream.Position<length)
                        throw new InvalidDataException();
                    string dest=Path.Combine(target,name);
                    Guard(dest);
                    if(!apply){stream.Position+=length;continue;}
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    string tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try{
                        File.WriteAllBytes(tmp,reader.ReadBytes(length));
                        Install(tmp,dest);
                    }finally{if(File.Exists(tmp))File.Delete(tmp);}
                }
                if(stream.Position!=stream.Length)throw new InvalidDataException();
            }
            // Only remove entries inside this slot which were covered by the
            // rollback copy. Leave every non-game file and global setting alone.
            if(apply)foreach(var name in Files(id)){
                if(contents.Contains(name))continue;
                string dest=Path.Combine(target,name);Guard(dest);File.Delete(dest);
            }
        }
        static void Recover(int id){
            string pending=Pending(id);Guard(pending);
            if(!File.Exists(pending))return;
            using(var stream=File.OpenRead(pending)){
                ReadArchive(stream,id,false);
                ReadArchive(stream,id,true);
            }
            File.Delete(pending);
        }
        internal static string Archive(bool safety)=>Store(Slot,safety?"before":"manual");
        internal static string Stamp(bool safety){
            if(!Persistent)return "不可用";
            try{
                string file=Archive(safety);Guard(file);
                return File.Exists(file)?File.GetLastWriteTime(file).ToString("yyyy-MM-dd  HH:mm"):"尚无备份";
            }catch(Exception){return "不可用";}
        }
        internal static bool HasBackup(bool safety)=>Persistent&&File.Exists(Archive(safety));
        internal static bool Backup(){
            if(!Persistent||!Save())return false;
            try{
                Capture(slot,Archive(false));return true;
            }catch(Exception e){Warn("backup",e);return false;}
        }
        internal static bool Restore(bool safety){
            if(!Persistent||!Save())return false;
            bool wrote=false;
            try{
                var path=Archive(safety);Guard(path);
                string rollback=Pending(slot);
                using(var stream=File.OpenRead(path)){
                    ReadArchive(stream,slot,false);
                    // The rollback file is also the transaction journal. If
                    // interrupted before commit, opening the slot rolls back.
                    Capture(slot,rollback);
                    wrote=true;
                    ReadArchive(stream,slot,true);
                }
                Install(rollback,Archive(true));
                ResetRecords();driver=DriverAt(slot);return true;
            }catch(Exception e){
                Warn("restore",e);
                if(wrote)try{Recover(slot);}catch(Exception rollbackError){
                    locked=Failed=true;Warn("rollback",rollbackError);
                }
                return false;
            }
        }
    }
}
