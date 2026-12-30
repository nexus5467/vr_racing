using UnityEngine;
using M=VRRacing.Desktop.R198Music;

namespace VRRacing.Desktop
{
    public sealed partial class R195Menu
    {
        int song198;
        static string Short198(string s,int n)=>s.Length<=n?s:s.Substring(0,n-1)+"…";
        void Library198(){
            Head("STEREO    /    LOCAL","车载音乐库");
            song198=Mathf.Clamp(song198,0,Mathf.Max(0,M.Files-1));
            ButtonAt("音乐来源",ActionId.MusicStep,76,251,611,58,M.Active?"本地歌单":"内置音响",true,0);
            ButtonAt("浏览文件",ActionId.MusicStep,76,315,611,58,M.Files==0?"空":(song198+1)+" / "+M.Files,true,1);
            ButtonAt("选为当前曲目",ActionId.MusicStep,76,379,611,58,null,false,2);
            ButtonAt(M.Included(song198)?"从歌单移除":"加入歌单",ActionId.MusicStep,76,443,611,58,M.Count+" 首",false,3);
            ButtonAt("播放模式",ActionId.MusicStep,76,507,611,58,M.Label,true,4);
            ButtonAt("本地音量",ActionId.MusicStep,76,571,611,58,M.Gain+"%",true,5);
            ButtonAt("刷新目录",ActionId.MusicStep,76,635,611,58,null,false,6);
            ButtonAt("粘贴目录",ActionId.MusicStep,76,710,352,75,null,false,7);
            ButtonAt("默认目录",ActionId.MusicStep,440,710,352,75,null,false,8);
            ButtonAt("打开目录",ActionId.MusicStep,804,710,352,75,null,false,9);
            ButtonAt("返回",ActionId.Back,1168,710,352,75);
            Q(722,251,798,442,Plate);
            T("本地文件    /    "+Short198(M.Folder,49),756,258,735,57,20,Mint,true);
            for(int i=0;i<5;i++){
                int id=Mathf.Max(0,Mathf.Min(M.Files-5,song198-2))+i;
                if(id>=M.Files)break;
                int y=323+i*47;
                bool selected=id==song198;
                if(selected)Q(744,y,750,46,Sub);
                T(!M.Included(id)?"略过":M.At(id)==M.Song?"当前":"入列",760,y,82,46,19,selected?Mint:Steel,true);
                T(Short198(M.At(id),35),850,y,629,46,21,selected?Mint:Pale,selected);
            }
            T(string.IsNullOrEmpty(M.Note)?"仅扫描本层，最多 256 首。设置即时保存。":M.Note,754,563,738,45,21,Sand,true);
            T("复制本机文件夹路径，选择「粘贴目录」。支持 MP3、OGG 和 WAV，每首上限 64 MB。点火后播放。",754,605,729,80,19,Pale);
        }
        void MusicUse198(int key,int dir){
            if(key==1){if(M.Files>0)song198=(song198+M.Files+dir)%M.Files;}
            else if(key==6)M.Scan();
            else if(key==7||key==8){
                if(!M.ChangeFolder(key==7?GUIUtility.systemCopyBuffer:M.Default)){Message("请复制有效的本地文件夹路径");return;}
                song198=0;
            }else if(key==9){
                try{
                    if(!System.IO.Directory.Exists(M.Folder))throw new System.IO.DirectoryNotFoundException();
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(M.Folder){UseShellExecute=true});
                }catch(System.Exception){Message("无法打开，请检查本地路径");return;}
            }else{
                M.Edit(key,dir,song198);
                if(key==2&&M.Active&&radio)radio.SetMusic(true);
            }
            Paint();
        }
    }
}
