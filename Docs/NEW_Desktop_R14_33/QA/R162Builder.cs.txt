using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using System.IO;
public static class R162Builder {
 public static void Make(){
    var scenes=new[]{"Assets/Scenes/NEW_R147_Showroom.unity","Assets/Scenes/RaceTest_NewTrack_2500.unity","Assets/Scenes/Bridge_Standalone.unity","Assets/Scenes/Ocean_Tunnel_Track.unity"};
    var output=Path.Combine(System.Environment.GetEnvironmentVariable("VR168_DIR"),"Bench","Perf.exe");
    Directory.CreateDirectory(Path.GetDirectoryName(output));
    var b=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=scenes,locationPathName=output,target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
    Debug.Log($"ROUND BENCH BUILD {b.summary.result} errors={b.summary.totalErrors}");
    if(b.summary.result!=BuildResult.Succeeded)EditorApplication.Exit(8);
 }
}
