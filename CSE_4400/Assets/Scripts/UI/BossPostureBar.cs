using UnityEngine;
using UnityEngine.UI;

// Thin posture bar under the boss health bar (a child of it, so it fades in and out with it). Drains as parries,
// reflected shots and sword hits wear the boss down; while broken it flashes and refills over the break.
// Hides itself when the boss in the scene has no posture (the Arch Demon).
public class BossPostureBar : MonoBehaviour
{
    // Its right edge (anchorMax.x) tracks the posture left
    [SerializeField] private RectTransform fill;

    // Look only, fixed in code: the bar's colour, its gold pulse while broken, how fast it drains (bar fractions/s)
    private const float drainSpeed = 2.5f;
    private static readonly Color normalColor = new Color(0.86f, 0.86f, 0.9f), brokenColor = new Color(1f, 0.82f, 0.35f);

    private IPostureTarget target;
    private Image fillImage;
    private float shown = 1f;

    private void Awake()
    {
        fillImage = fill.GetComponent<Image>();
        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (mb is IPostureTarget t) { target = t; break; }
        if (target == null) gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!(target is Object o) || o == null) return;

        float want = Mathf.Clamp01(target.PostureFraction);
        if (target.PostureBroken)
        {
            // Recovering: follows the refill directly, pulsing gold
            shown = want;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f);
            fillImage.color = Color.Lerp(brokenColor, Color.white, pulse * 0.5f);
        }
        else
        {
            shown = Mathf.MoveTowards(shown, want, drainSpeed * Time.unscaledDeltaTime);
            fillImage.color = normalColor;
        }

        fill.anchorMax = new Vector2(shown, 1f);
        fillImage.enabled = shown > 0.001f;
    }
}
