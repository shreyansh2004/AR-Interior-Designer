using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneChanger : MonoBehaviour
{
    public void LoadScene(string sceneName)
    {
         if (sceneName == "Quit")
        {
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
            #else
            Application.Quit();
            #endif
            return;
        }
        if (string.IsNullOrEmpty(sceneName))
        {
            Debug.LogError("[SceneChanger] Scene name is empty.");
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError($"[SceneChanger] Scene '{sceneName}' not found in Build Settings.");
            return;
        }

        SceneManager.LoadScene(sceneName);
    }
}