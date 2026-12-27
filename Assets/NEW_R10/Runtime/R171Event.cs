using UnityEngine;

namespace VRRacing.Desktop
{
    // NEW R14.31. Append one independent PB namespace. The night envelope is
    // a function of course distance, never time spent in the showroom.
    public static class R171Event
    {
        public const int Night=4, WeatherCount=5;
        public static bool Active=>R170Weather.Mode==Night;
        public static float City {
            get{
                if(!Active||R164Course.PlayerStage!=0)return 0;
                float remaining=R164Course.End(0)-R164Course.PlayerMetres;
                return Mathf.SmoothStep(0,1,Mathf.Clamp01(remaining/180f));
            }
        }
        public static bool ChooseEight(bool save){
            var race=R164Race.Current;
            if(!race||race.Finished||race.DifficultyLocked||R148Drive.Starting||
               R164Course.PlayerStage!=0||AudioListener.pause||!R164Race.TrySetFieldSize(8,save))return false;
            R170Weather.SetMode(Night,save);
            R164Race.Toast("城市雨夜    八车竞速    I 切换雨刮");
            return true;
        }
    }
}
