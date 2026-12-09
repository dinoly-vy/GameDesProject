using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Full-screen black fade on the HUD. Fades to black, loads a scene, and the new scene's fader eases the colour back in.
// Used by respawning (reload the scene) and scene transitions (the hole into the boss arena).
[RequireComponent(typeof(CanvasGroup))]
public class SceneFader : MonoBehaviour
{
    [SerializeField] private float fadeOutTime = 0.6f;

    // After the load: stay black briefly, then let the colour creep back in
    [SerializeField] private float holdBlackTime = 0.3f;
    [SerializeField] private float fadeInTime = 1.6f;

    // The fader in the current scene (every scene's HUD has one)
    private static SceneFader instance;

    // Set just before a load so the new scene starts black and fades in
    private static bool fadeInOnLoad;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearFlag() => fadeInOnLoad = false;

    // How dark the screen is right now: 0 = clear, 1 = black
    public static float Darkness => instance != null ? instance.group.alpha : 0f;

    private CanvasGroup group;
    private bool loading;

    private void Awake()
    {
        instance = this;
        group = GetComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        group.alpha = fadeInOnLoad ? 1f : 0f;
        if (fadeInOnLoad) StartCoroutine(FadeIn());
        fadeInOnLoad = false;
    }

    // Fade to black, then load the scene by name (it must be in File > Build Settings)
    public static void LoadScene(string sceneName)
    {
        // No HUD in this scene: just cut
        if (instance == null) { SceneManager.LoadScene(sceneName); return; }
        if (instance.loading) return;
        instance.loading = true;
        instance.StartCoroutine(instance.FadeOutAndLoad(sceneName));
    }

    public static void ReloadScene() => LoadScene(SceneManager.GetActiveScene().name);

    // Fade the screen to a darkness (0 clear..1 black) without loading anything, on real time (a rest spot's dip to black)
    public static IEnumerator FadeTo(float darkness, float seconds)
    {
        if (instance == null || instance.loading) yield break;
        var g = instance.group;
        float from = g.alpha;
        for (float t = 0f; t < seconds; t += FrameTime())
        {
            if (instance == null || instance.loading) yield break;
            g.alpha = Mathf.Lerp(from, darkness, Mathf.SmoothStep(0f, 1f, t / seconds));
            yield return null;
        }
        g.alpha = darkness;
    }

    private IEnumerator FadeOutAndLoad(string sceneName)
    {
        float from = group.alpha;
        for (float t = 0f; t < fadeOutTime; t += FrameTime())
        {
            group.alpha = Mathf.Lerp(from, 1f, t / fadeOutTime);
            yield return null;
        }
        group.alpha = 1f;
        fadeInOnLoad = true;
        SceneManager.LoadScene(sceneName);
    }

    // Skip the first frame after the load (its delta holds the whole load time, which used to
    // finish the fade instantly), hold on black, then ease the colour back in: slow at first
    private IEnumerator FadeIn()
    {
        yield return null;
        yield return new WaitForSecondsRealtime(holdBlackTime);
        for (float t = 0f; t < fadeInTime; t += FrameTime())
        {
            group.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / fadeInTime);
            yield return null;
        }
        group.alpha = 0f;
    }

    // Real time per frame, capped so a hitch can't skip most of a fade
    private static float FrameTime() => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
}
