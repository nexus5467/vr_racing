using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace VRRacing.EditorTools
{
    public static class CleanupFerrari
    {
        [MenuItem("VR Racing/Cleanup Ferrari from Scene")]
        public static void Run()
        {
            var scene = SceneManager.GetActiveScene();
            var rootObjects = scene.GetRootGameObjects();
            int deleted = 0;

            foreach (var rootObj in rootObjects)
            {
                if (rootObj.name.Contains("Ferrari"))
                {
                    Object.DestroyImmediate(rootObj);
                    deleted++;
                    Debug.Log($"[CleanupFerrari] Deleted: {rootObj.name}");
                }
                else
                {
                    foreach (Transform child in rootObj.transform)
                    {
                        if (child.name.Contains("Ferrari"))
                        {
                            Object.DestroyImmediate(child.gameObject);
                            deleted++;
                            Debug.Log($"[CleanupFerrari] Deleted: {child.name}");
                        }
                    }
                }
            }

            if (deleted > 0)
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log($"[CleanupFerrari] Removed {deleted} object(s). Save scene (Ctrl+S).");
            }
            else
            {
                Debug.Log("[CleanupFerrari] No Ferrari objects found.");
            }
        }
    }
}
