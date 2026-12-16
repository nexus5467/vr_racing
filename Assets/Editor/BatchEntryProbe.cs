using UnityEditor;
using UnityEngine;

public static class BatchEntryProbe
{
    public static void Run()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("=== BATCH PROBE ===");
        sb.AppendLine("scene=" + UnityEngine.SceneManagement.SceneManager.GetActiveScene().path);
        var pillars = GameObject.Find("StoneForest_Pillars");
        sb.AppendLine("pillars_root=" + (pillars != null));
        if (pillars != null)
        {
            int i = 0;
            foreach (Transform ch in pillars.transform)
            {
                if (i == 10 || i == 93 || i == 119 || i == 211)
                {
                    var mf = ch.GetComponent<MeshFilter>();
                    var b = mf.sharedMesh.bounds;
                    var c = ch.TransformPoint(b.center);
                    sb.AppendLine(string.Format("P#{0} name={1} localPos={2} center={3} r={4:F1}",
                        i, ch.name, ch.localPosition, c, 0.5f * Mathf.Max(b.size.x, b.size.z)));
                }
                i++;
            }
            sb.AppendLine("pillar_count=" + i);
        }
        string fbx = "Assets/_Game/Environment/NewTrack/StoneForest/entry_h550w.fbx";
        sb.AppendLine("fbx_exists=" + System.IO.File.Exists(fbx));
        Debug.Log(sb.ToString());
        System.IO.File.WriteAllText("D:/Unity/vr_racing/Tools/tmp/batch_probe_out.txt", sb.ToString());
    }
}
