using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Popup after absorbing a power: dims the game and shows what was earned in white, in the death screen's font.
// Closes on F, Space, Enter or a click once it has been up for minShowTime.
public class AbilityPopup : MonoBehaviour
{
    // Whole popup (dim + text), faded in together
    [SerializeField] private CanvasGroup group;

    // Text block pops in slightly as it appears
    [SerializeField] private RectTransform panel;

    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text descriptionText;

    // "Press F to continue", faded in once the popup can be closed
    [SerializeField] private CanvasGroup continueHint;

    [SerializeField] private float fadeTime = 0.5f;
    [SerializeField] private float minShowTime = 1.2f;

    // On screen right now (the pause menu stays shut while it is)
    public bool IsOpen => group.blocksRaycasts;

    private void Awake()
    {
        group.alpha = 0f;
        group.blocksRaycasts = false;
        if (continueHint != null) continueHint.alpha = 0f;
    }

    // Fade in with the power's name and description, wait to be closed, fade out
    public IEnumerator Show(string powerName, string description)
    {
        nameText.text = powerName;
        descriptionText.text = description;
        group.blocksRaycasts = true;

        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / fadeTime);
            group.alpha = k;
            panel.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, k);
            yield return null;
        }
        group.alpha = 1f;
        panel.localScale = Vector3.one;

        yield return new WaitForSecondsRealtime(minShowTime);
        for (float t = 0f; !ClosePressed(); t += Time.unscaledDeltaTime)
        {
            if (continueHint != null) continueHint.alpha = Mathf.Clamp01(t / fadeTime);
            yield return null;
        }

        for (float t = 0f; t < fadeTime; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - Mathf.SmoothStep(0f, 1f, t / fadeTime);
            yield return null;
        }
        group.alpha = 0f;
        group.blocksRaycasts = false;
        if (continueHint != null) continueHint.alpha = 0f;
    }

    private static bool ClosePressed()
    {
        var kb = Keyboard.current;
        if (kb != null && (kb.fKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))
            return true;
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    }
}
