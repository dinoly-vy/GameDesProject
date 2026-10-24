using System.Collections;
using UnityEngine;
using UnityEngine.UI;

// "You Died" panel: dims the screen after the player dies. Respawn fades to black and reloads the level
// (through SceneFader), which brings every enemy back; the player's level and XP carry over.
public class DeathScreen : MonoBehaviour
{
    // Whole death screen (dim + panel), faded in together
    [SerializeField] private CanvasGroup group;

    // Panel pops in slightly as it appears
    [SerializeField] private RectTransform panel;

    [SerializeField] private Button respawnButton;

    // Seconds to let the death animation play before the screen dims
    [SerializeField] private float showDelay = 1f;

    [SerializeField] private float showTime = 0.5f;

    private PlayerExperience playerExperience;

    private void Awake()
    {
        SetVisible(group, 0f, false);
        respawnButton.onClick.AddListener(Respawn);

        var player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            player.GetComponent<Health>().Died += OnPlayerDied;
            playerExperience = player.GetComponent<PlayerExperience>();
        }
    }

    private void OnPlayerDied()
    {
        StartCoroutine(Show());
    }

    private IEnumerator Show()
    {
        yield return new WaitForSecondsRealtime(showDelay);
        for (float t = 0f; t < showTime; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / showTime);
            group.alpha = k;
            panel.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, k);
            yield return null;
        }
        panel.localScale = Vector3.one;
        SetVisible(group, 1f, true);
    }

    private void Respawn()
    {
        respawnButton.interactable = false;
        if (playerExperience != null) playerExperience.SaveProgress();
        SceneFader.ReloadScene();
    }

    private static void SetVisible(CanvasGroup g, float alpha, bool interactive)
    {
        g.alpha = alpha;
        g.interactable = interactive;
        g.blocksRaycasts = interactive;
    }
}
