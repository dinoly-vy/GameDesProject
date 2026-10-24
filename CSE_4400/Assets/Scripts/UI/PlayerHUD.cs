using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Top-left HUD: a level circle that fills bottom-up with XP, and the health bar beside it.
public class PlayerHUD : MonoBehaviour
{
    // Found on the Player-tagged object if left empty
    [SerializeField] private Health playerHealth;
    [SerializeField] private PlayerExperience playerExperience;

    // Blue circle over the dark one, filled bottom-up by XP progress
    [SerializeField] private Image xpFill;
    [SerializeField] private TMP_Text levelText;

    // Silver fill inside the bar frame; its right edge tracks health
    [SerializeField] private RectTransform healthFill;

    // The whole bar grows longer as max health goes up, so getting stronger is visible
    [SerializeField] private RectTransform healthBar;
    [SerializeField] private int baseMaxHealth = 3;
    [SerializeField] private float baseBarLength = 210f;
    [SerializeField] private float lengthPerHealth = 35f;
    [SerializeField] private float maxBarLength = 900f;

    // How fast the bar stretches to its new length (pixels per second)
    [SerializeField] private float barGrowSpeed = 250f;

    // The bar starts under the middle of the level circle; this much of it (the circle's radius) is hidden,
    // so the fill is scaled over the visible part only
    [SerializeField] private float hiddenUnderCircle = 55f;

    // How fast the displayed bars catch up (fraction of a full bar per second)
    [SerializeField] private float xpFillSpeed = 1.5f;
    [SerializeField] private float healthFillSpeed = 3f;

    private Image healthFillImage;
    private float shownXp;
    private float shownHealth = 1f;
    private int shownLevel = -1;
    private float shownBarLength = -1f;

    private void Awake()
    {
        var player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            if (playerHealth == null) playerHealth = player.GetComponent<Health>();
            if (playerExperience == null) playerExperience = player.GetComponent<PlayerExperience>();
        }
        healthFillImage = healthFill.GetComponent<Image>();
    }

    private void Update()
    {
        UpdateXp();
        UpdateHealth();
    }

    // Fill toward current progress; on a level-up, finish the ring first, then reset and keep going
    private void UpdateXp()
    {
        if (playerExperience == null) return;

        int level = playerExperience.Level;
        if (shownLevel < 0 || level < shownLevel)
        {
            shownLevel = level;
            shownXp = playerExperience.Progress;
        }

        float target = level > shownLevel ? 1f : playerExperience.Progress;
        shownXp = Mathf.MoveTowards(shownXp, target, xpFillSpeed * Time.deltaTime);

        if (level > shownLevel && shownXp >= 1f)
        {
            shownLevel++;
            shownXp = 0f;
        }

        xpFill.fillAmount = shownXp;
        levelText.text = shownLevel.ToString();
    }

    // Slide the fill's right edge toward current/max health
    private void UpdateHealth()
    {
        if (playerHealth == null || playerHealth.Max <= 0) return;

        float target = (float)playerHealth.Current / playerHealth.Max;
        shownHealth = Mathf.MoveTowards(shownHealth, target, healthFillSpeed * Time.deltaTime);

        // Stretch the bar toward the length for the current max health (snaps on the first frame)
        float targetLength = Mathf.Min(maxBarLength, baseBarLength + (playerHealth.Max - baseMaxHealth) * lengthPerHealth);
        shownBarLength = shownBarLength < 0f ? targetLength : Mathf.MoveTowards(shownBarLength, targetLength, barGrowSpeed * Time.deltaTime);
        healthBar.sizeDelta = new Vector2(shownBarLength, healthBar.sizeDelta.y);

        // Fill always covers the hidden part under the circle, then health fills the visible rest
        float hidden = Mathf.Clamp01(hiddenUnderCircle / shownBarLength);
        healthFill.anchorMax = new Vector2(hidden + shownHealth * (1f - hidden), 1f);
        healthFillImage.enabled = shownHealth > 0.001f;
    }
}
