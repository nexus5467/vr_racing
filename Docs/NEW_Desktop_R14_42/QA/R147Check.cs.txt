using UnityEditor;
using UnityEditor.SceneManagement;
public static class R147Check {
    public static void Walk(){
        EditorSceneManager.OpenScene("Assets/Scenes/NEW_R147_Showroom.unity");
        SessionState.SetBool("R147QA",true);
        EditorApplication.EnterPlaymode();
    }
}
