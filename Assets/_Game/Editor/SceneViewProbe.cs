using System.IO;
using UnityEngine;

namespace VRRacing.EditorTools
{
    /// <summary>诊断用：用 Scene 视图当前机位离屏渲染一张干净图（不含编辑器浮层）。</summary>
    public static class SceneViewProbe
    {
        public static string Render(string outPath, int w = 1600, int h = 900)
        {
            var sv = UnityEditor.SceneView.lastActiveSceneView;
            if (sv == null) return "no scene view";

            var src = sv.camera;
            var go = new GameObject("__DiagCam");
            var cam = go.AddComponent<Camera>();
            cam.CopyFrom(src);
            cam.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
            cam.nearClipPlane = 1f;
            cam.farClipPlane = 6000f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.targetTexture = null;

            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            cam.targetTexture = rt;
            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;

            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllBytes(outPath, tex.EncodeToPNG());

            Object.DestroyImmediate(tex);
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(go);

            var p = sv.pivot;
            return $"wrote {outPath} | camPos={src.transform.position:F0} pivot={p:F0} size={sv.size:F0}";
        }
    }
}
