using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// A defeated boss's power, floating in front of its body. Walk up and press F: the camera closes in, the HUD hides and the
// controls lock while the knight absorbs it (the orb turns white, then pops into small orbs that fade away).
// Then the camera eases back, the power unlocks and a popup says what was earned. Reads top to bottom in Absorb().
public class PowerOrb : MonoBehaviour
{
    public enum Power { DoubleJump }

    [SerializeField] private Power power = Power.DoubleJump;

    // Shown on the popup
    [SerializeField] private string powerName = "Double Jump";
    [SerializeField, TextArea] private string powerDescription = "Press Space again in mid-air to jump a second time.";

    [Header("Look")]
    [SerializeField] private SpriteRenderer core;
    [SerializeField] private SpriteRenderer glow;
    [SerializeField] private Color orbColor = new Color(0.95f, 0.22f, 0.5f);

    // White-hot centre (Mega Man Zero elf style), flickering a little
    [SerializeField] private SpriteRenderer heart;

    // Four-point stars that flash on and off at random spots over the orb
    [SerializeField] private SpriteRenderer[] twinkles;

    // Sparkle dust drifting down from under the orb, in the orb's colour (stops when it pops)
    [SerializeField] private ParticleSystem dust;

    // Rises this far while growing in from nothing
    [SerializeField] private float riseDistance = 0.5f;
    [SerializeField] private float appearTime = 1f;

    [Header("Interact")]
    // "Press F" shows while the player stands on the ground within this distance (sideways) of the orb
    [SerializeField] private TMP_Text prompt;
    [SerializeField] private float interactRange = 1.8f;

    [Header("Absorb")]
    // Camera closes in on the player and the orb to this orthographic size, and eases back after
    [SerializeField] private float zoomSize = 3.2f;
    [SerializeField] private float zoomTime = 0.9f;

    // While the camera zooms the orb drifts to this spot, relative to the player's feet (x mirrored by facing)
    [SerializeField] private Vector2 absorbPoint = new Vector2(0.8f, 0.75f);

    // Seconds for the orb to turn white (pulsing faster and swelling)
    [SerializeField] private float whitenTime = 2f;

    // Pops into this many small orbs that drift out, slow down and fade away over shardTime
    [SerializeField] private int shardCount = 16;

    // Pause after the small orbs are gone before the camera eases back
    [SerializeField] private float afterPop = 0.3f;

    // Look only, fixed in code (2026-11-19: visual details are hardcoded): glow and heart strength, heart flicker,
    // twinkles (size, seconds each, gap between them min/max, spread over the orb), bob, glow pulse, how fast "Press F"
    // fades, how much it swells while whitening, and the small orbs it pops into (speed, size, seconds)
    private const float glowAlpha = 0.6f, heartAlpha = 0.75f, heartFlicker = 0.25f;
    private const float twinkleSize = 1f, twinkleTime = 0.35f, twinkleRadius = 0.22f;
    private const float bobHeight = 0.12f, bobSpeed = 2f, pulseAmount = 0.12f, pulseSpeed = 3f, promptFadeSpeed = 4f;
    private const float whitenGrow = 0.3f, shardSpeed = 2.2f, shardSize = 0.3f, shardTime = 1.8f;
    private static readonly Vector2 twinkleGap = new Vector2(0.2f, 0.9f);

    private Transform player;
    private PlayerController controller;
    private Health playerHealth;
    private Vector2 home;
    private Vector3 glowScale;
    private float time, promptAlpha;
    private float[] twinkleClock;
    private bool ready, absorbing, popped;

    private void Awake()
    {
        var go = GameObject.FindWithTag("Player");
        if (go != null)
        {
            player = go.transform;
            controller = go.GetComponent<PlayerController>();
            playerHealth = go.GetComponent<Health>();
        }
        if (glow != null) glowScale = glow.transform.localScale;
        SetColor(orbColor);
        if (glow != null) SetAlpha(glow, glowAlpha);
        if (prompt != null) prompt.alpha = 0f;

        // Each twinkle starts hidden, waiting a random moment
        twinkleClock = new float[twinkles != null ? twinkles.Length : 0];
        for (int i = 0; i < twinkleClock.Length; i++)
        {
            twinkleClock[i] = -Random.Range(0f, twinkleGap.y);
            twinkles[i].transform.localScale = Vector3.zero;
        }
    }

    // Rise out of the body, growing from nothing (overshooting a little), then hover
    private IEnumerator Start()
    {
        home = transform.position;
        Vector2 from = home - Vector2.up * riseDistance;
        for (float t = 0f; t < appearTime; t += Time.deltaTime)
        {
            float k = t / appearTime;
            transform.position = Vector2.Lerp(from, home, Mathf.SmoothStep(0f, 1f, k));
            transform.localScale = Vector3.one * EaseOutBack(k);
            yield return null;
        }
        transform.localScale = Vector3.one;
        ready = true;
    }

    private void Update()
    {
        time += Time.deltaTime;
        if (!absorbing)
        {
            // Hover and pulse
            if (ready) transform.position = home + Vector2.up * (Mathf.Sin(time * bobSpeed) * bobHeight);
            if (glow != null) glow.transform.localScale = glowScale * (1f + Mathf.Sin(time * pulseSpeed) * pulseAmount);
        }
        if (!popped)
        {
            UpdateTwinkles();
            if (heart != null) SetAlpha(heart, heartAlpha * (1f - heartFlicker * Mathf.PerlinNoise(time * 6f, 0f)));
        }

        // "Press F" when close enough, then F starts the absorb
        bool canUse = ready && !absorbing && PlayerInRange();
        promptAlpha = Mathf.MoveTowards(promptAlpha, canUse ? 1f : 0f, promptFadeSpeed * Time.deltaTime);
        if (prompt != null) prompt.alpha = promptAlpha;
        if (canUse && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) StartCoroutine(Absorb());
    }

    private bool PlayerInRange() =>
        controller != null && !controller.InputLocked && controller.IsGrounded &&
        (playerHealth == null || !playerHealth.IsDead) &&
        Mathf.Abs(player.position.x - home.x) <= interactRange;

    private IEnumerator Absorb()
    {
        absorbing = true;
        promptAlpha = 0f;
        if (prompt != null) prompt.alpha = 0f;

        // Controls off, turn toward the orb, hide the HUD
        controller.InputLocked = true;
        int dir = transform.position.x >= player.position.x ? 1 : -1;
        controller.Face(dir);
        var hud = FindFirstObjectByType<PlayerHUD>();
        if (hud != null) hud.SetShown(false);

        // Camera closes in on the knight and the orb while the orb drifts down in front of his chest
        var cam = Camera.main;
        var follow = cam != null ? cam.GetComponent<CameraFollow>() : null;
        if (follow != null) follow.enabled = false;
        Vector3 camHome = cam != null ? cam.transform.position : Vector3.zero;
        float sizeHome = cam != null ? cam.orthographicSize : zoomSize;
        Vector2 orbFrom = transform.position;
        Vector2 orbTo = (Vector2)player.position + new Vector2(absorbPoint.x * dir, absorbPoint.y);
        Vector2 focus = ((Vector2)player.position + Vector2.up * 0.6f + orbTo) * 0.5f;
        var camFocus = new Vector3(focus.x, focus.y, camHome.z);
        for (float t = 0f; t < zoomTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / zoomTime);
            transform.position = Vector2.Lerp(orbFrom, orbTo, k);
            SetCamera(cam, Vector3.Lerp(camHome, camFocus, k), Mathf.Lerp(sizeHome, zoomSize, k));
            yield return null;
        }
        transform.position = orbTo;
        SetCamera(cam, camFocus, zoomSize);

        // The orb turns white over whitenTime, swelling and pulsing faster as it goes
        float pulse = 0f;
        for (float t = 0f; t < whitenTime; t += Time.deltaTime)
        {
            float k = t / whitenTime;
            SetColor(Color.Lerp(orbColor, Color.white, Mathf.SmoothStep(0f, 1f, k)));
            pulse += Time.deltaTime * pulseSpeed * (1f + 3f * k);
            transform.localScale = Vector3.one * (1f + whitenGrow * k);
            if (glow != null)
            {
                glow.transform.localScale = glowScale * (1f + Mathf.Sin(pulse) * pulseAmount * (1f + k));
                SetAlpha(glow, Mathf.Lerp(glowAlpha, 1f, k));
            }
            yield return null;
        }
        SetColor(Color.white);

        // Pop: the core is gone, the glow flares out, and small orbs scatter and fade (dust already falling fades out)
        popped = true;
        if (core != null) core.enabled = false;
        if (heart != null) heart.enabled = false;
        if (twinkles != null) foreach (var tw in twinkles) tw.enabled = false;
        if (dust != null) dust.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        yield return Shatter();
        yield return new WaitForSeconds(afterPop);

        // Camera eases back
        Vector3 camNow = cam != null ? cam.transform.position : camHome;
        for (float t = 0f; t < zoomTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / zoomTime);
            SetCamera(cam, Vector3.Lerp(camNow, camHome, k), Mathf.Lerp(zoomSize, sizeHome, k));
            yield return null;
        }
        SetCamera(cam, camHome, sizeHome);
        if (follow != null) follow.enabled = true;

        // The power is the player's; say what it was, then hand back the controls
        Unlock();
        var popup = FindFirstObjectByType<AbilityPopup>();
        if (popup != null) yield return popup.Show(powerName, powerDescription);
        if (hud != null) hud.SetShown(true);
        controller.InputLocked = false;
        Destroy(gameObject);
    }

    private void Unlock()
    {
        switch (power)
        {
            case Power.DoubleJump: controller.UnlockDoubleJump(); break;
        }
    }

    // Small copies of the core burst outward, slow down, drift up a little, shrink and fade from white to the orb's colour
    private IEnumerator Shatter()
    {
        var shards = new List<(Transform t, SpriteRenderer sr, Vector2 v)>();
        Vector2 centre = transform.position;
        for (int i = 0; i < shardCount; i++)
        {
            float a = (i + Random.Range(-0.3f, 0.3f)) * 2f * Mathf.PI / shardCount;
            var go = new GameObject("Shard");
            go.transform.position = centre;
            go.transform.localScale = Vector3.one * shardSize * Random.Range(0.6f, 1.2f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = core.sprite;
            sr.sharedMaterial = core.sharedMaterial;
            sr.sortingLayerID = core.sortingLayerID;
            sr.sortingOrder = core.sortingOrder;
            shards.Add((go.transform, sr, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * shardSpeed * Random.Range(0.5f, 1.2f)));
        }

        Vector3 popScale = glow != null ? glow.transform.localScale : Vector3.one;
        for (float t = 0f; t < shardTime; t += Time.deltaTime)
        {
            float k = t / shardTime;
            for (int i = 0; i < shards.Count; i++)
            {
                var s = shards[i];
                s.v = s.v * Mathf.Exp(-2.5f * Time.deltaTime) + Vector2.up * (0.6f * Time.deltaTime);
                s.t.position += (Vector3)(s.v * Time.deltaTime);
                Color c = Color.Lerp(Color.white, orbColor, k);
                c.a = 1f - Mathf.SmoothStep(0f, 1f, k);
                s.sr.color = c;
                shards[i] = s;
            }

            // The glow flares wide and fades in the first third
            if (glow != null)
            {
                float g = Mathf.Clamp01(k * 3f);
                glow.transform.localScale = popScale * (1f + 1.5f * g);
                SetAlpha(glow, 1f - g);
            }
            yield return null;
        }
        foreach (var s in shards) Destroy(s.t.gameObject);
        if (glow != null) glow.enabled = false;
    }

    private static void SetCamera(Camera cam, Vector3 position, float size)
    {
        if (cam == null) return;
        cam.transform.position = position;
        cam.orthographicSize = size;
    }

    // Each twinkle waits a random gap, then flashes at a random spot: grows and shrinks over twinkleTime
    private void UpdateTwinkles()
    {
        for (int i = 0; i < twinkleClock.Length; i++)
        {
            float before = twinkleClock[i];
            twinkleClock[i] += Time.deltaTime;
            if (twinkleClock[i] < 0f) continue;

            var tw = twinkles[i].transform;
            if (before < 0f) tw.localPosition = Random.insideUnitCircle * twinkleRadius;
            float k = twinkleClock[i] / twinkleTime;
            if (k >= 1f)
            {
                tw.localScale = Vector3.zero;
                twinkleClock[i] = -Random.Range(twinkleGap.x, twinkleGap.y);
                continue;
            }
            tw.localScale = Vector3.one * (twinkleSize * Mathf.Sin(k * Mathf.PI));
        }
    }

    // Tint the core, glow and falling dust together (the white heart and twinkles stay white)
    private void SetColor(Color c)
    {
        if (core != null) core.color = c;
        if (glow != null) glow.color = new Color(c.r, c.g, c.b, glow.color.a);
        if (dust != null)
        {
            var main = dust.main;
            main.startColor = c;
        }
    }

    private static void SetAlpha(SpriteRenderer sr, float a)
    {
        Color c = sr.color;
        c.a = a;
        sr.color = c;
    }

    // 0 -> 1 with a small overshoot at the end (a pop-in)
    private static float EaseOutBack(float t)
    {
        const float s = 1.7f;
        t -= 1f;
        return 1f + (s + 1f) * t * t * t + s * t * t;
    }

    // The interact range in the Scene view when selected
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.3f, 0.6f);
        Vector3 p = Application.isPlaying ? (Vector3)home : transform.position;
        Gizmos.DrawLine(p + Vector3.left * interactRange, p + Vector3.right * interactRange);
    }
}
