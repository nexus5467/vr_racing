using UnityEditor;
using UnityEditor.SceneManagement;
public static class R155Check{
 public static void Walk(){
    EditorSceneManager.OpenScene("Assets/Scenes/RaceTest_NewTrack_2500.unity");
    SessionState.SetBool("R147QA",true);
    EditorApplication.EnterPlaymode();
 }
}
