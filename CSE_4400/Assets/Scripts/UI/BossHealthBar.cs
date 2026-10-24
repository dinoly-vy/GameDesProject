using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Boss health bar along the bottom of the screen: the same Back / Fill / Frame parts as the player's bar,
// plus a light "chip" that trails behind the fill so big hits read clearly. PlayIntro() fades it in empty
// and fills it up before the fight; it fades out when the boss dies.
public class BossHealthBar : MonoBehaviour
{
    // Found in the scene if left empty
    [SerializeField] private ArchDemonBoss boss;

    // Fill and chip: their right edge (anchorMax.x) tracks health
    [SerializeField] private RectTransform fill;
    [SerializeField] private RectTransform chip;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private CanvasGroup group;

    // How fast the fill catches up (fraction of the bar per second); refilling into phase 2 uses the slower speed
    [SerializeField] private float fillSpeed = 2f;
    [SerializeField] private float refillSpeed = 0.8f;

    // The chip waits this long after a hit, then slides down to the fill
    [SerializeField] private float chipDelay = 0.5f;
    [SerializeField] private float chipSpeed = 0.7f;

    // Fade in/out speed (alpha per second)
    [SerializeField] private float fadeSpeed = 2f;

    // Intro: seconds for the empty bar to fill up once it has faded in
    [SerializeField] private float introFillTime = 1.2f;

    private Image fillImage, chipImage;
    private float shown, shownChip, chipWait;

    // Shown from the intro (or the fight starting) until the boss dies; the intro drives the fill itself
    private bool active, introPlaying;

    private void Awake()
    {
        if (boss == null) boss = FindFirstObjectByType<ArchDemonBoss>();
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
        if (boss != null && boss.FightStarted) active = true;
        bool show = active && boss != null && !boss.IsDead;
        group.alpha = Mathf.MoveTowards(group.alpha, show ? 1f : 0f, fadeSpeed * Time.deltaTime);
        if (boss == null || boss.Health == null || boss.Health.Max <= 0) return;

        if (nameText != null) nameText.text = boss.DisplayName;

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

    private float HealthFraction() => boss != null && boss.Health != null && boss.Health.Max > 0
        ? (float)boss.Health.Current / boss.Health.Max : 0f;

    private static void SetEdge(RectTransform rt, Image img, float amount)
    {
        rt.anchorMax = new Vector2(amount, 1f);
        img.enabled = amount > 0.001f;
    }
}
