using UnityEngine;
using Bank=VRRacing.Desktop.R201Bank;
using Tune=VRRacing.Desktop.R201Tune;
using S=VRRacing.Desktop.R195Session;
using League=VRRacing.Desktop.R198Campaign;

namespace VRRacing.Desktop
{
    // NEW R14.61. Same world-space focus targets as the rest of the showroom.
    // Changing focus never changes ownership, balance, or installed parts.
    public sealed partial class R195Menu
    {
        Page garageFrom201;
        int return201,part201,level201,bill201,award201;
        static string Credits201(int n)=>n.ToString("N0",System.Globalization.CultureInfo.InvariantCulture)+" CR";
        static bool Open201(int slot)=>League.UnlockLevel(slot)<=League.Level||slot==3&&R202Finale.Cleared;
        static string Stock201(int n)=>n==0?"原厂":"第 "+n+" 级";
        static bool Locked201=>R199Resume.Saved!=null&&R199Resume.Saved.car==S.Car;
        static string Kit201(int slot){
            if(!Bank.Owned(slot))return "自由试驾    /    原厂配置";
            if(Tune.StockOnly)return "计时与分段练习    /    原厂配置";
            return "动力 "+Bank.Equipped(slot,0)+"    ·    制动 "+Bank.Equipped(slot,1)+"    ·    轮胎 "+Bank.Equipped(slot,2);
        }
        void Settlement201(string summary,int y,int height){
            string paid=Bank.Failed?"奖金存档异常    /    请检查磁盘或恢复备份":Bank.Last>0?Bank.Receipt:"";
            if(summary.Length>0)T(summary,78,y,paid.Length>0?703:1430,height,20,Chalk,true);
            if(paid.Length>0)T(paid,summary.Length>0?792:78,y,summary.Length>0?725:1439,height,21,Sand,true,R);
        }
        void Garage201(){
            Head("GARAGE    /    "+R199Profiles.Name+"     ·     Lv. "+League.Level,"我的车库");
            T("拥有 "+Bank.Count+" / 12      ·      "+Credits201(Bank.Balance),758,152,761,76,33,Mint,true,R);
            for(int i=0;i<12;i++){
                int x=76+i%3*316,y=258+i/3*106;
                bool mine=Bank.Owned(i),open=Open201(i);
                var b=new Button{action=ActionId.PickCar,value=i,rect=new Rect(x,y,302,94)};
                b.bg=Q(x,y,302,94,Plate,5);
                b.tag=T((i+1).ToString("00"),x+19,y+12,46,32,17,Steel,true);
                b.label=T(R147Showroom.Names[i],x+65,y+7,222,44,24,Chalk,true);
                b.sub=T(mine?"已拥有":open?Credits201(Bank.Price(i)):"Lv. "+League.UnlockLevel(i)+" 开售",x+65,y+48,221,39,19,Pale,true);
                Q(x+2,y+19,4,56,mine?Mint:open?Sand:Steel);
                buttons[count++]=b;
            }
            int s=focus>=0&&focus<12?focus:S.Car;
            bool owned=Bank.Owned(s);
            Q(1040,258,479,412,Plate);Q(1040,258,479,4,Mint);
            T(R147Showroom.Types[s],1070,276,420,44,20,Mint,true);
            T(R147Showroom.Names[s],1068,322,423,61,34,Chalk,true);
            T(owned?"已入库    /    可参加生涯":Open201(s)?"购车    /    "+Credits201(Bank.Price(s)):"需达到 Lv. "+League.UnlockLevel(s),1070,384,420,49,22,Sand,true);
            Q(1070,447,410,1,Line);
            for(int p=0;p<3;p++){
                int y=466+p*54,lv=Bank.Equipped(s,p);
                T(Tune.Name(s,p),1070,y,230,46,21,Pale,true);
                T(Stock201(lv),1306,y,176,46,22,lv>0?Mint:Steel,true,R);
            }
            ButtonAt("奖金规则",ActionId.Prize,76,709,485,73);
            T("选择车型，查看实车和改装项目",580,709,474,73,21,Pale,true,C);
            ButtonAt("返回",ActionId.Back,1076,709,443,73);
        }
        void Workshop201(){
            int s=S.Car;
            bool owned=Bank.Owned(s);
            Head("WORKSHOP    /    "+R147Showroom.Types[s],R147Showroom.Names[s],656);
            T(Credits201(Bank.Balance),982,124,534,69,32,Mint,true,R);
            if(owned){
                T("性能改装    /    当前装配",76,246,597,53,23,Mint,true);
                for(int p=0;p<3;p++)
                    ButtonAt(Tune.Name(s,p),ActionId.Parts,76,308+78*p,554,70,Stock201(Bank.Equipped(s,p)),false,p);
                ButtonAt("外观改装",ActionId.Appearance,76,542,554,68);
                T(Locked201?"待续赛用车已锁定性能，完赛或放弃后可改。":"计时、限时穿越和分段练习使用原厂性能。",78,618,563,69,20,Sand);
            }else{
                T(R195Cars.Brief(s),78,260,563,106,26,Chalk,true);
                T("车价    "+Credits201(Bank.Price(s)),78,391,555,53,26,Sand,true);
                T(Open201(s)?"购入后可用于生涯竞速和性能改装。":"生涯 Lv. "+League.UnlockLevel(s)+" 开售，可先试驾。",78,451,550,76,22,Pale);
                ButtonAt(Open201(s)?"购买车辆":"查看解锁条件",ActionId.Shop,76,553,554,73);
            }
            ButtonAt(owned?"选择这辆车":"原厂试驾",ActionId.Select,76,707,547,75,null,false,s);
            ButtonAt("返回车库",ActionId.Back,1111,707,405,75);
        }
        void Parts201(){
            int s=S.Car,p=part201,top=Bank.Tier(s,p),fit=Bank.Equipped(s,p);
            Head(R147Showroom.Names[s]+"    /    性能套件",Tune.Name(s,p));
            T(Credits201(Bank.Balance),902,146,612,82,32,Mint,true,R);
            for(int lv=0;lv<=3;lv++){
                int y=264+lv*101;
                bool paid=lv<=top;
                ButtonAt(Stock201(lv),ActionId.Fit,76,y,530,86,lv==fit?"当前装配":paid?"免费换装":Credits201(Bank.Cost(s,p,lv)),false,lv);
                Q(620,y,897,86,Plate);
                T(lv==0?"原厂基准":Tune.Effect(s,p,lv),653,y,422,84,27,paid?Mint:Chalk,true);
                for(int n=0;n<3;n++)Q(1060+52*n,y+38,45,9,n<lv?Mint:Line);
                T(paid?"已拥有":lv==top+1?"购买并安装":"需先购上一级",1237,y,247,84,21,paid?Pale:Sand,true,R);
            }
            ButtonAt("返回改装",ActionId.Back,76,711,530,73);
            T("增益相对原厂计算，各级不叠加。已购等级可免费换装。",648,711,842,73,21,Pale,true);
        }
        void Invoice201(){
            bool car=part201<0;
            Head("CONFIRM    /    "+R147Showroom.Names[S.Car],car?"确认购车":"确认购买并安装");
            Q(76,261,1442,405,Plate);Q(76,261,1442,4,Sand);
            T(car?R147Showroom.Names[S.Car]:Tune.Name(S.Car,part201)+"    ·    "+Stock201(level201),119,293,1317,83,41,Chalk,true);
            T(car?"购买后归当前车手所有，可参加生涯赛事。":Tune.Effect(S.Car,part201,level201),121,383,1301,54,25,Mint,true);
            string[] title={"当前余额","本次支出","购买后余额"};
            int[] amounts={Bank.Balance,bill201,Bank.Balance-bill201};
            for(int i=0;i<3;i++){
                int x=120+i*458;
                T(title[i],x,469,420,51,22,Pale,true);
                T(Credits201(amounts[i]),x,525,420,87,37,i==1?Sand:Chalk,true);
            }
            ButtonAt("确认支付",ActionId.Pay,76,710,658,75,Credits201(bill201));
            ButtonAt("取消",ActionId.Back,860,710,658,75);
        }
        void Prize201(){
            Head("REWARDS    /    "+R199Profiles.Name,"奖金规则");
            T("累计获得    "+Credits201(Bank.Earned),853,157,663,67,27,Mint,true,R);
            string[] captions={"完赛奖金","升级奖励","锦标赛奖励"};
            string[] desc={
                "全程    4,000 CR\n沙海    1,400 CR\n双圈 / 三圈    900 / 1,300 CR\n\n前三名、天气和难度可追加。\n生涯另加 400 CR。\n追击成功再加 500 CR。\n淘汰按名次得 180–480 CR。",
                "生涯升级时自动发放。\n新等级开放更多车型。\n",
                "每两站完成一章。\n第一章    "+Credits201(Bank.ChapterReward(1))+"\n第二章    "+Credits201(Bank.ChapterReward(2))+"\n第三章    "+Credits201(Bank.ChapterReward(3))+"\n\n赛季冠军    "+Credits201(Bank.SeasonReward(1))+"\n亚军或季军    "+Credits201(Bank.SeasonReward(2))+"\n其他名次    "+Credits201(Bank.SeasonReward(4))};
            for(int i=2;i<=6;i++)desc[1]+="\nLv. "+i+"        "+Credits201(Bank.LevelReward(i));
            for(int k=0;k<3;k++){
                int x=76+k*488;
                Q(x,261,468,408,Plate);Q(x,261,468,4,k==2?Sand:Mint);
                T(captions[k],x+29,279,402,57,29,k==2?Sand:Mint,true);
                T(desc[k],x+30,347,406,288,22,Chalk);
            }
            ButtonAt("返回车库",ActionId.Back,76,710,446,73);
            T("复位、超时、中退、分段练习与自由驾驶不发放奖金。",554,710,964,73,22,Pale,true,R);
        }
        bool Back201(){
            switch(page){
                case Page.Garage:Switch(garageFrom201,return201);break;
                case Page.Prize:Switch(Page.Garage,12);break;
                case Page.Workshop:Switch(Page.Garage,S.Car);break;
                case Page.Parts:Switch(Page.Workshop,part201);break;
                case Page.Invoice:Switch(part201<0?Page.Workshop:Page.Parts,part201<0?0:level201);break;
                default:return false;
            }
            return true;
        }
        void Buy201(int amount){
            if(amount<=0||Bank.Failed){Message("无法交易，请先检查车手存档");return;}
            if(Bank.Balance<amount){Message("还需 "+Credits201(amount-Bank.Balance));return;}
            bill201=amount;
            Switch(Page.Invoice,1);
        }
        bool Use201(ActionId id,int value){
            int s=S.Car;
            switch(id){
                case ActionId.Garage:
                    garageFrom201=page;return201=focus;
                    Switch(Page.Garage,s);break;
                case ActionId.PickCar:
                    if((uint)value>=12)break;
                    S.Car=value;Switch(Page.Workshop);break;
                case ActionId.Prize:Switch(Page.Prize);break;
                case ActionId.Parts:
                    part201=value;
                    Switch(Page.Parts,Bank.Equipped(s,part201));break;
                case ActionId.Shop:
                    if(!Open201(s)){Message("需达到生涯 Lv. "+League.UnlockLevel(s)+" 才能购入");break;}
                    part201=-1;Buy201(Bank.Price(s));break;
                case ActionId.Fit:
                    if(Locked201){Message("待续赛用车的性能配置已锁定");break;}
                    level201=value;
                    if(value>Bank.Tier(s,part201)+1){Message("请按顺序购买上一级");break;}
                    if(value<=Bank.Tier(s,part201)){
                        Bank.Equip(s,part201,value);Message(Bank.Notice);break;
                    }
                    Buy201(Bank.Cost(s,part201,value));break;
                case ActionId.Pay:
                    bool car=part201<0;
                    if(!car&&Locked201){Back201();Message("待续赛用车的性能配置已锁定");break;}
                    if(bill201!=(car?Bank.Price(s):Bank.Cost(s,part201,level201))){Back201();Message("价格已更新，请重新确认");break;}
                    bool ok=car?Bank.Buy(s):Bank.Equip(s,part201,level201);
                    bill201=0;
                    if(ok&&car)Save();
                    Back201();Message(Bank.Notice);break;
                case ActionId.Select:
                    if(page!=Page.Workshop)return false;
                    S.EndPractice();
                    League.Active=garageFrom201==Page.Campaign&&Bank.Owned(s)&&Open201(s);
                    if(League.Active)S.Mode=0;
                    Save();Switch(Page.Cars);break;
                case ActionId.Appearance:
                    if(!CanBrowse){Message("请等待展车准备就绪");break;}
                    Save();Close();
                    if(hall.Workshop197(s))workshopReturn=Page.Workshop;
                    else {Switch(Page.Workshop,3);Message("请靠近展车后打开改装台");}
                    break;
                default:return false;
            }
            return true;
        }
    }
}
