using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenu : MonoBehaviour
{
    // Scene the Start button opens (it must be in File > Build Settings)
    [SerializeField] private string firstScene = "MossyLevel";

    // Continue loads the save from a rest spot; with no save it's hidden and Quit moves up into its place
    [SerializeField] private GameObject continueButton;
    [SerializeField] private RectTransform quitButton;

    private void Start()
    {
        if (continueButton == null || SaveGame.Exists) return;
        if (quitButton != null) quitButton.anchoredPosition = ((RectTransform)continueButton.transform).anchoredPosition;
        continueButton.SetActive(false);
    }

    public void ContinueGame()
    {
        if (!SaveGame.Load()) PlayGame();
    }

    public void PlayGame()
    {
        Time.timeScale = 1f;
        PlayerCarry.Clear();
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
