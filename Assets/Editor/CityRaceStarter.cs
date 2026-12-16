// 城市段 AI 比赛编辑器菜单入口（核心运行时逻辑已迁移至 Assets/_Game/Scripts/Race/CityRaceManager.cs）
// 这样无论是 Unity Editor Play 模式，还是打成 Standalone PCVR .exe，3 辆 AI 车都能正常发车。
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace VRRacing.EditorTools
{
    public static class CityRaceStarter
    {
        [MenuItem("VR Racing/Race/城市段发车（开）")]
        static void EnableMenu()
        {
            CityRaceManager.AutoStartEnabled = true;
            Debug.Log("[CityRace] 已开启：下次进 Play（及独立打包构建）自动发车。");
        }

        [MenuItem("VR Racing/Race/城市段发车（关）")]
        static void DisableMenu()
        {
            CityRaceManager.AutoStartEnabled = false;
            Debug.Log("[CityRace] 已关闭：下次进 Play 不自动发车。");
        }

        [MenuItem("VR Racing/Race/立即发车（Play 中）")]
        static void NowMenu()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[CityRace] 需先进入 Play。");
                return;
            }

            CityRaceManager.TriggerStartNow();
        }
    }
}
#endif
