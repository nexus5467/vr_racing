using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing.EditorTools
{
    /// <summary>
    /// 编辑期的视角工具：让 Scene 视图快速回到赛道，并清掉遮挡视线的东西。
    /// 只改编辑器状态，不改场景内容（雾密度除外，见菜单说明）。
    /// </summary>
    public static class TrackViewHelper
    {
        [MenuItem("VR Racing/Preview/0. 对准赛道 (Scene 视图)", false, 0)]
        public static void FrameTrack()
        {
            var root = GameObject.Find("Track_2500_Greybox");
            if (root == null)
            {
                Debug.LogWarning("[View] 当前场景没有 Track_2500_Greybox，先打开 RaceTest_NewTrack_2500.unity");
                return;
            }

            var b = new Bounds(root.transform.position, Vector3.zero);
            bool first = true;
            foreach (Transform c in root.transform)
            {
                var mr = c.GetComponent<MeshRenderer>();
                if (mr == null) continue;
                if (first) { b = mr.bounds; first = false; }
                else b.Encapsulate(mr.bounds);
            }

            var sv = SceneView.lastActiveSceneView;
            if (sv == null) return;

            sv.pivot = b.center;
            sv.size = Mathf.Max(b.size.x, b.size.z) * 0.95f;
            sv.rotation = Quaternion.Euler(46f, -28f, 0f);
            sv.orthographic = false;
            sv.sceneViewState.showFog = false;   // 雾会把 1 公里外的赛道糊成一片灰
            sv.Repaint();

            HideHud();
            Debug.Log("[View] Scene 视图已对准赛道，并关闭视图内雾效显示");
        }

        /// <summary>玩家车 HUD 里有个调试面板被放在 780 米外，会挡住俯视视野；只在编辑器里隐藏。</summary>
        [MenuItem("VR Racing/Preview/0b. 隐藏 HUD 遮挡物 (Scene 视图)", false, 1)]
        public static void HideHud()
        {
            var overlay = GameObject.Find("Player Car/FirstPerson_CameraPos/HUD Mount/HUD/HudOverlay");
            if (overlay == null) return;
            SceneVisibilityManager.instance.Hide(overlay, true);
        }

        [MenuItem("VR Racing/Preview/0c. 恢复 HUD 可见", false, 2)]
        public static void ShowHud()
        {
            var overlay = GameObject.Find("Player Car/FirstPerson_CameraPos/HUD Mount/HUD/HudOverlay");
            if (overlay == null) return;
            SceneVisibilityManager.instance.Show(overlay, true);
        }

        /// <summary>
        /// 雾密度过高会让远景预览完全糊掉（原值 0.0012 → 1.5 km 外只剩 4% 可见）。
        /// 这个菜单把雾调到既能保留远景层次、又看得清赛道的位置。
        /// </summary>
        [MenuItem("VR Racing/Preview/0d. 调整雾密度 (0.0004)", false, 3)]
        public static void TuneFog()
        {
            float old = RenderSettings.fogDensity;
            RenderSettings.fogDensity = 0.0004f;
            var scene = SceneManager.GetActiveScene();
            if (scene.IsValid()) EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log($"[View] 雾密度 {old} -> {RenderSettings.fogDensity}");
        }
    }
}
