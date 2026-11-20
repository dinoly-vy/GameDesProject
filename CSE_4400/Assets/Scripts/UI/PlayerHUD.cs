using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Top-left HUD: the level icon (the knight's helmet) that fills bottom-up with XP, and the health bar beside it.
public class PlayerHUD : MonoBehaviour
{
    // Found on the Player-tagged object if left empty
    [SerializeField] private Health playerHealth;
    [SerializeField] private PlayerExperience playerExperience;
    [SerializeField] private PlayerController playerController;

    // Red helmet shape over the dark one, filled bottom-up by XP progress. Its material (UI/BloodFill) draws the
    // moving surface, so the script hands it the level through "_Fill"; a plain Filled image works too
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

    // The bar starts under the middle of the level icon; this much of it (from there to the icon's edge) is hidden,
    // so the fill is scaled over the visible part only
    [SerializeField] private float hiddenUnderCircle = 55f;

    // Health coming back (a heal, a level-up) refills the bar over this many seconds, however much it is
    [SerializeField] private float healFillTime = 0.3f;

    // Heal charges: this star is the first of a row under the health bar (its siblings in the prefab are the rest)
    [SerializeField] private Image chargeIcon;

    // Distance between stars (pixels)
    [SerializeField] private float chargeSpacing = 40f;

    // The level circle + health bar, faded out during cutscenes (SetShown)
    [SerializeField] private CanvasGroup statusGroup;

    // Look only, fixed in code (2026-11-19: visual details are hardcoded): how fast the bar stretches (px/s), how fast
    // the XP and health fills catch up (bars/s; for health that's the drop after a hit), a spent star's colour and
    // size, the size a star jumps to when its charge changes and how fast it settles, the cutscene fade speed
    private const float barGrowSpeed = 250f, xpFillSpeed = 1.5f, healthFillSpeed = 3f;
    private const float chargeSpentScale = 0.8f, chargePopScale = 1.4f, chargeSettleSpeed = 9f, statusFadeSpeed = 3f;
    private static readonly Color chargeSpentColor = new Color(1f, 1f, 1f, 0.22f);

    private bool statusShown = true;
    private Image healthFillImage;
    private float shownXp;
    private float shownHealth = 1f;
    private int shownLevel = -1;
    private float shownBarLength = -1f;

    // One star per charge (chargeIcon and its siblings), their ready colour, and the charges shown last frame
    private readonly List<Image> chargeIcons = new List<Image>();
    private Color chargeReadyColor;
    private int shownCharges = -1;

    // Where health was heading last frame, and the refill speed picked when it last went up
    private float healthTarget = 1f;
    private float refillSpeed;

    // This HUD's own copy of the XP fill material, so setting its level doesn't edit the asset
    private Material xpMaterial;
    private static readonly int FillId = Shader.PropertyToID("_Fill");

    private void Awake()
    {
        var player = GameObject.FindWithTag("Player");
        if (player != null)
        {
            if (playerHealth == null) playerHealth = player.GetComponent<Health>();
            if (playerExperience == null) playerExperience = player.GetComponent<PlayerExperience>();
            if (playerController == null) playerController = player.GetComponent<PlayerController>();
        }
        if (chargeIcon != null) chargeReadyColor = chargeIcon.color;
        healthFillImage = healthFill.GetComponent<Image>();

        if (xpFill.material != null && xpFill.material.HasProperty(FillId))
        {
            xpMaterial = new Material(xpFill.material);
            xpFill.material = xpMaterial;
        }
    }

    private void OnDestroy()
    {
        if (xpMaterial != null) Destroy(xpMaterial);
    }

    // Fade the status UI out (false) or back in (true)
    public void SetShown(bool shown) => statusShown = shown;

    private void Update()
    {
        UpdateXp();
        UpdateHealth();
        UpdateCharges();
        if (statusGroup != null)
            statusGroup.alpha = Mathf.MoveTowards(statusGroup.alpha, statusShown ? 1f : 0f, statusFadeSpeed * Time.unscaledDeltaTime);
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
        if (xpMaterial != null) xpMaterial.SetFloat(FillId, shownXp);
        levelText.text = shownLevel.ToString();
    }

    // One star per heal charge: bright while ready, dim and smaller once spent, with a small pop when it changes
    private void UpdateCharges()
    {
        if (chargeIcon == null) return;
        int max = playerController != null ? playerController.MaxHealCharges : 0;
        int left = playerController != null ? playerController.HealCharges : 0;

        // The row starts with the stars already placed in the prefab (so the Editor shows them too); more are
        // copied from the first if the player has more charges, and any extras are hidden
        if (chargeIcons.Count == 0)
            foreach (Transform child in chargeIcon.transform.parent)
                if (child.TryGetComponent(out Image star)) chargeIcons.Add(star);
        while (chargeIcons.Count < max) chargeIcons.Add(Instantiate(chargeIcon, chargeIcon.transform.parent));
        for (int i = 0; i < chargeIcons.Count; i++)
        {
            chargeIcons[i].rectTransform.anchoredPosition = chargeIcon.rectTransform.anchoredPosition + Vector2.right * chargeSpacing * i;
            chargeIcons[i].gameObject.SetActive(i < max);
        }

        // First frame snaps into place; after that a star whose charge changed pops, then everything eases to its look
        bool snap = shownCharges < 0;
        float ease = snap ? 1f : 1f - Mathf.Exp(-chargeSettleSpeed * Time.unscaledDeltaTime);
        for (int i = 0; i < max; i++)
        {
            bool ready = i < left;
            Transform t = chargeIcons[i].transform;
            if (!snap && ready != (i < shownCharges)) t.localScale = Vector3.one * chargePopScale;
            chargeIcons[i].color = Color.Lerp(chargeIcons[i].color, ready ? chargeReadyColor : chargeSpentColor, ease);
            t.localScale = Vector3.Lerp(t.localScale, Vector3.one * (ready ? 1f : chargeSpentScale), ease);
        }
        shownCharges = left;
    }

    // Slide the fill's right edge toward current/max health: quickly down after a hit, over healFillTime up after a heal
    private void UpdateHealth()
    {
        if (playerHealth == null || playerHealth.Max <= 0) return;

        float target = (float)playerHealth.Current / playerHealth.Max;

        // Health just went up: pace the refill so the whole gain takes healFillTime
        if (target > healthTarget + 0.0001f) refillSpeed = (target - shownHealth) / Mathf.Max(0.01f, healFillTime);
        healthTarget = target;

        float speed = target > shownHealth ? refillSpeed : healthFillSpeed;
        shownHealth = Mathf.MoveTowards(shownHealth, target, speed * Time.deltaTime);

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
