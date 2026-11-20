using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Boss health bar along the bottom of the screen: the same Back / Fill / Frame parts as the player's bar,
// plus a light "chip" that trails behind the fill so big hits read clearly. PlayIntro() fades it in empty
// and fills it up before the fight; it fades out when the boss dies.
public class BossHealthBar : MonoBehaviour
{
    // Found in the scene if left empty: the Arch Demon, or any other boss with an IBossBar component
    [SerializeField] private ArchDemonBoss boss;
    private IBossBar target;

    // Fill and chip: their right edge (anchorMax.x) tracks health
    [SerializeField] private RectTransform fill;
    [SerializeField] private RectTransform chip;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private CanvasGroup group;

    // Intro: seconds for the empty bar to fill up once it has faded in
    [SerializeField] private float introFillTime = 1.2f;

    // Look only, fixed in code: how fast the fill catches up (bar fractions per second; refilling into a new phase
    // is slower), how long the light chip waits after a hit and how fast it then slides, fade in/out speed (alpha/s)
    private const float fillSpeed = 2f, refillSpeed = 0.8f, chipDelay = 0.5f, chipSpeed = 0.7f, fadeSpeed = 2f;

    private Image fillImage, chipImage;
    private float shown, shownChip, chipWait;

    // Shown from the intro (or the fight starting) until the boss dies; the intro drives the fill itself
    private bool active, introPlaying;

    private void Awake()
    {
        if (boss == null) boss = FindFirstObjectByType<ArchDemonBoss>();
        target = boss != null ? boss : FindBossBarTarget();
        fillImage = fill.GetComponent<Image>();
        chipImage = chip.GetComponent<Image>();
        group.alpha = 0f;
    }

    // Fade in empty, then fill up to full; the arena intro waits for this before the fight starts
    public IEnumerator PlayIntro()
    {
        active = introPlaying = true;
        shown = shownChip = 0f;
        while (group.alpha < 1f) yield return null;

        for (float t = 0f; t < introFillTime; t += Time.deltaTime)
        {
            shown = shownChip = Mathf.SmoothStep(0f, HealthFraction(), t / introFillTime);
            yield return null;
        }
        shown = shownChip = HealthFraction();
        introPlaying = false;
    }

    private void Update()
    {
        bool exists = TargetExists();
        if (exists && target.FightStarted) active = true;
        bool show = active && exists && !target.IsDead;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, fadeSpeed * Time.deltaTime);
        if (!exists || target.Health == null || target.Health.Max <= 0) return;

        if (nameText != null) nameText.text = target.DisplayName;

        if (!introPlaying)
        {
            float target = HealthFraction();

            // Losing health: fill drops fast, chip waits then follows. Gaining: both rise together.
            if (target < shown)
            {
                shown = Mathf.MoveTowards(shown, target, fillSpeed * Time.deltaTime);
                chipWait = chipDelay;
            }
            else
            {
                shown = Mathf.MoveTowards(shown, target, refillSpeed * Time.deltaTime);
            }

            if (shownChip < shown) shownChip = shown;
            else if ((chipWait -= Time.deltaTime) <= 0f) shownChip = Mathf.MoveTowards(shownChip, shown, chipSpeed * Time.deltaTime);
        }

        SetEdge(fill, fillImage, shown);
        SetEdge(chip, chipImage, shownChip);
    }

    private float HealthFraction() => TargetExists() && target.Health != null && target.Health.Max > 0
        ? (float)target.Health.Current / target.Health.Max : 0f;

    // False once the boss object is destroyed (an interface reference doesn't see Unity's "destroyed" null)
    private bool TargetExists() => target is Object o && o != null;

    private static IBossBar FindBossBarTarget()
    {
        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (mb is IBossBar b) return b;
        return null;
    }

    private static void SetEdge(RectTransform rt, Image img, float amount)
    {
        rt.anchorMax = new Vector2(amount, 1f);
        img.enabled = amount > 0.001f;
    }
}
