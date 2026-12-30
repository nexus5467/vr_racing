using UnityEngine;
using UnityEngine.InputSystem;
using Profiles199=VRRacing.Desktop.R199Profiles;
using S=VRRacing.Desktop.R195Session;

namespace VRRacing.Desktop
{
    // NEW R14.59. All commands use the same focus, ray and button routes as
    // the home screen. No text entry device is required to name a driver.
    public sealed partial class R195Menu
    {
        enum ProfileOp199 { First,Second,Third,Rename,BackUp,Restore,Undo,Confirm,Group,Letter,Append,Erase,Clear,Paste,Accept }
        ProfileOp199 profileConfirm199;
        string draft199="";
        static readonly string[] picks199={"ABCDEFGHIJKLMNOPQRSTUVWXYZ","0123456789-_.","风云星火辰海浪雷影夜峰岚光速雪林月阳川远航蓝白赤黑银飞流沙叶翼晨暮"};
        static readonly string[] sets199={"英文字母","数字与符号","常用汉字"};
        int group199,letter199;

        bool ProfileBack199(){
            if(page==Page.Profiles){Switch(Page.Home);return true;}
            if(page==Page.DriverName){Switch(Page.Profiles,3);return true;}
            if(page==Page.BackupConfirm){Switch(Page.Profiles,(int)profileConfirm199);return true;}
            return false;
        }
        void TickProfiles199(){
            if(page!=Page.DriverName)return;
            var kb=Keyboard.current;
            if(kb==null)return;
            if(kb.ctrlKey.isPressed){
                if(kb.vKey.wasPressedThisFrame)Paste199();
                return;
            }
            if(kb.backspaceKey.wasPressedThisFrame){Erase199();return;}
            if(kb.deleteKey.wasPressedThisFrame){draft199="";Paint();return;}
            if(draft199.Length>=Profiles199.NameLimit)return;
            for(int i=0;i<26;i++){
                if(!kb[(Key)((int)Key.A+i)].wasPressedThisFrame)continue;
                draft199+=(char)((kb.shiftKey.isPressed?'a':'A')+i);
                Paint();return;
            }
            for(int i=0;i<10;i++){
                if(!kb[(Key)((int)Key.Digit1+i)].wasPressedThisFrame)continue;
                draft199+="1234567890"[i];
                Paint();return;
            }
            if(kb.spaceKey.wasPressedThisFrame&&draft199.Length>0){draft199+=" ";Paint();}
        }
        void Erase199(){
            if(draft199.Length>0)draft199=draft199.Substring(0,draft199.Length-1);
            Paint();
        }
        void Paste199(){
            var label=Profiles199.Clean(GUIUtility.systemCopyBuffer);
            if(label.Length>0){draft199=label;Paint();}
            else Message("请复制包含文字或数字的车手名");
        }
        bool ProfileAction199(ActionId what,int key,int delta){
            if(what==ActionId.Profiles){
                if(hall)Switch(Page.Profiles,Profiles199.Slot);
                return true;
            }
            if(what!=ActionId.ProfileOp)return false;
            if(!hall)return true;
            var op=(ProfileOp199)key;
            switch(op){
                case ProfileOp199.First:case ProfileOp199.Second:case ProfileOp199.Third:
                    if(key==Profiles199.Slot){Message("当前正在使用这份档案");return true;}
                    if(!S.Failed)S.Save();
                    if(S.Failed||!Profiles199.Select(key)){Message("切换未完成，请检查存档目录");return true;}
                    ProfileChanged199();Message("正在使用    "+Profiles199.Name);return true;
                case ProfileOp199.Rename:
                    draft199=Profiles199.Name;group199=letter199=0;
                    Switch(Page.DriverName);return true;
                case ProfileOp199.BackUp:case ProfileOp199.Restore:case ProfileOp199.Undo:
                    if(op!=ProfileOp199.BackUp&&!Profiles199.HasBackup(op==ProfileOp199.Undo)){
                        Message("当前档案没有这份备份");return true;
                    }
                    profileConfirm199=op;Switch(Page.BackupConfirm,1);return true;
                case ProfileOp199.Confirm:
                    if(profileConfirm199==ProfileOp199.BackUp){
                        if(!S.Failed)S.Save();
                        bool ok=!S.Failed&&Profiles199.Backup();
                        Switch(Page.Profiles,4);Message(ok?"手动备份已校验并保存":"备份未完成，请检查可用空间");
                    }else if(Profiles199.Restore(profileConfirm199==ProfileOp199.Undo)){
                        ProfileChanged199();Message("档案已恢复，原进度已另存");
                    }else{
                        Switch(Page.Profiles,(int)profileConfirm199);
                        Message("未能恢复，请检查备份和磁盘空间");
                    }
                    return true;
                case ProfileOp199.Group:
                    group199=(group199+sets199.Length+delta)%sets199.Length;
                    letter199=0;break;
                case ProfileOp199.Letter:
                    int n=picks199[group199].Length;
                    letter199=(letter199+n+delta)%n;break;
                case ProfileOp199.Append:
                    if(draft199.Length>=Profiles199.NameLimit){Message("车手名最多 12 个字");return true;}
                    draft199+=picks199[group199][letter199];break;
                case ProfileOp199.Erase:Erase199();return true;
                case ProfileOp199.Clear:draft199="";break;
                case ProfileOp199.Paste:Paste199();return true;
                case ProfileOp199.Accept:
                    if(Profiles199.Clean(draft199)==""){Message("请先填写车手名");return true;}
                    if(!Profiles199.Rename(draft199)){Message("姓名未保存，请检查存档目录");return true;}
                    Switch(Page.Profiles,3);Message("车手名已保存");return true;
            }
            Paint();return true;
        }

        void ProfileButton199(string text,ProfileOp199 action,int x,int y,int w,int h,string value=null,bool step=false){
            ButtonAt(text,ActionId.ProfileOp,x,y,w,h,value,step,(int)action);
        }
        void ProfilesPage199(){
            if(page==Page.DriverName){EditDriver199();return;}
            if(page==Page.BackupConfirm){ConfirmDriver199();return;}
            Head("DRIVER    /    LOCAL","车手档案");
            T("当前车手    /    "+Profiles199.Name,770,150,744,64,26,Mint,true,R);
            for(int i=0;i<3;i++){
                int y=260+i*106;
                ProfileButton199(Profiles199.DriverAt(i),(ProfileOp199)i,76,y,736,94,i==Profiles199.Slot?"驾驶中":"切换档案");
                Q(832,y,689,94,Plate);
                T(Profiles199.StatsAt(i),859,y+5,638,84,24,i==Profiles199.Slot?Mint:Pale,true);
            }
            ProfileButton199("修改车手名",ProfileOp199.Rename,76,595,345,74);
            ProfileButton199("手动备份",ProfileOp199.BackUp,438,595,348,74);
            ProfileButton199("恢复手动备份",ProfileOp199.Restore,803,595,350,74);
            ProfileButton199("恢复之前进度",ProfileOp199.Undo,1170,595,351,74);
            T("手动备份    "+Profiles199.Stamp(false)+"        恢复前进度    "+Profiles199.Stamp(true),77,684,1082,50,22,Sand,true);
            T("仅操作当前车手。三份档案各自保留生涯、续赛、历史、个人最佳和影子。",77,740,1089,53,21,Pale);
            ButtonAt("返回主菜单",ActionId.Back,1170,706,351,74);
        }
        void EditDriver199(){
            Head("DRIVER    /    0"+(Profiles199.Slot+1),"修改车手名");
            Q(76,261,1444,117,Plate);Q(76,261,5,117,Mint);
            T(draft199.Length==0?"请输入姓名":draft199,117,267,1144,105,47,draft199.Length==0?Steel:Chalk,true);
            T(draft199.Length+"  /  "+Profiles199.NameLimit,1290,277,193,85,23,Pale,true,R);
            ProfileButton199("字符组",ProfileOp199.Group,76,411,616,69,sets199[group199],true);
            ProfileButton199("选择字符",ProfileOp199.Letter,76,492,616,69,picks199[group199][letter199].ToString(),true);
            ProfileButton199("添加字符",ProfileOp199.Append,76,573,616,69);
            Q(724,411,796,231,Plate);
            T("选择字符后，按「添加字符」逐字输入。",754,425,732,67,24,Mint,true);
            T("键盘可直接输入英文和数字。退格删除一字，Delete 清空。中文名也可复制后粘贴，最多 12 个字。",754,496,729,112,22,Pale);
            ProfileButton199("删除一字",ProfileOp199.Erase,76,704,270,76);
            ProfileButton199("清空",ProfileOp199.Clear,358,704,244,76);
            ProfileButton199("粘贴姓名",ProfileOp199.Paste,615,704,288,76);
            ProfileButton199("保存姓名",ProfileOp199.Accept,916,704,315,76);
            ButtonAt("取消",ActionId.Back,1244,704,276,76);
        }
        void ConfirmDriver199(){
            bool manual=profileConfirm199==ProfileOp199.BackUp;
            bool undo=profileConfirm199==ProfileOp199.Undo;
            Q(230,180,1140,526,Dark);Q(230,180,1140,5,manual?Mint:Sand);
            T("车手 0"+(Profiles199.Slot+1)+"    /    "+Profiles199.Name,299,216,1002,58,24,Mint,true);
            T(manual?"备份当前档案？":undo?"恢复上次还原前的进度？":"恢复手动备份？",297,286,1009,97,41,Chalk,true);
            T(manual?"本次备份将替换这位车手原有的手动备份。其他档案和设备设置会保留。":
               "备份时间    "+Profiles199.Stamp(undo)+"\n当前车手的档案会被替换。恢复前会自动保存当前进度，可从档案页撤销。",
                299,386,999,132,24,Pale);
            ProfileButton199(manual?"确认备份":"确认恢复",ProfileOp199.Confirm,300,554,481,78);
            ButtonAt("取消",ActionId.Back,807,554,487,78);
        }
    }
}
