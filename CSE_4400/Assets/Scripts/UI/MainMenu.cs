using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    // Scene the Start button opens (it must be in File > Build Settings)
    [SerializeField] private string firstScene = "MossyLevel";

    public void PlayGame()
    {
        Time.timeScale = 1f;
        SceneManager.LoadSceneAsync(firstScene);
        Debug.Log("Start pressed");
    }

    public void QuitGame()
    {
        Debug.Log("Quit pressed");
#if UNITY_EDITOR
        // Application.Quit does nothing in the Editor, so stop Play mode instead
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
