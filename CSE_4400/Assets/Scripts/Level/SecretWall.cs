using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Hidden area: a fake wall (drawn only, no hitbox) over an opening. When the player reaches it, the wall lights up and
// dissolves, and the area behind it lights up with it. It stays open for the rest of the run, also after a respawn.
[RequireComponent(typeof(Collider2D))]
public class SecretWall : MonoBehaviour
{
    // Everything that hides the area: the fake wall's stones plus the black cover over the passage
    [SerializeField] private Transform cover;

    // The fake wall's own stones: they light up before dissolving
    [SerializeField] private SpriteRenderer[] wallStones;

    // Things that only show once it's open (the doorway's edge)
    [SerializeField] private Transform appear;

    // Light on the wall while it opens
    [SerializeField] private Light2D wallLight;

    // Every 2D light inside this box (world space) stays off until the area is revealed
    [SerializeField] private Rect hiddenArea;

    // Seconds the wall takes to light up, then to dissolve
    [SerializeField] private float lightUpTime = 0.45f;
    [SerializeField] private float dissolveTime = 1.1f;

    // Look only, fixed in code
    private const float wallLightPeak = 2.2f, wallLightRest = 0.5f;
    private static readonly Color litStone = new Color(0.75f, 0.9f, 1f, 1f);

    private readonly List<Light2D> lights = new List<Light2D>();
    private readonly List<float> lightLevels = new List<float>();
    private SpriteRenderer[] coverParts, appearParts;
    private Color[] coverColors, appearColors;
    private bool open;

    // Walls already found this run (scene + name)
    private static readonly HashSet<string> found = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Forget() => found.Clear();

    private string Key => SceneManager.GetActiveScene().name + "/" + name;

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        coverParts = cover.GetComponentsInChildren<SpriteRenderer>(true);
        coverColors = System.Array.ConvertAll(coverParts, r => r.color);
        appearParts = appear != null ? appear.GetComponentsInChildren<SpriteRenderer>(true) : new SpriteRenderer[0];
        appearColors = System.Array.ConvertAll(appearParts, r => r.color);

        // The hidden area's lights start off
        foreach (var l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
        {
            if (l == wallLight || l.lightType == Light2D.LightType.Global || !hiddenArea.Contains((Vector2)l.transform.position)) continue;
            lights.Add(l);
            lightLevels.Add(l.intensity);
        }
        cover.gameObject.SetActive(true);
        if (wallLight != null) wallLight.intensity = 0f;
        Show(found.Contains(Key) ? 1f : 0f);
        if (found.Contains(Key)) Finish();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (open || !other.CompareTag("Player")) return;
        open = true;
        found.Add(Key);
        StartCoroutine(Reveal());
    }

    // Light up the stones, then dissolve the cover while the area behind lights up
    private IEnumerator Reveal()
    {
        var dark = System.Array.ConvertAll(wallStones, r => r.color);
        for (float t = 0f; t < lightUpTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / lightUpTime);
            for (int i = 0; i < wallStones.Length; i++) wallStones[i].color = Color.Lerp(dark[i], litStone, k);
            if (wallLight != null) wallLight.intensity = wallLightPeak * k;
            yield return null;
        }
        // The lit colour is what dissolves
        for (int i = 0; i < coverParts.Length; i++) coverColors[i] = coverParts[i].color;
        for (float t = 0f; t < dissolveTime; t += Time.deltaTime)
        {
            Show(Mathf.SmoothStep(0f, 1f, t / dissolveTime));
            if (wallLight != null) wallLight.intensity = Mathf.Lerp(wallLightPeak, wallLightRest, t / dissolveTime);
            yield return null;
        }
        Finish();
    }

    // 0 = hidden, 1 = revealed
    private void Show(float k)
    {
        for (int i = 0; i < coverParts.Length; i++) { var c = coverColors[i]; c.a *= 1f - k; coverParts[i].color = c; }
        for (int i = 0; i < appearParts.Length; i++) { var c = appearColors[i]; c.a *= k; appearParts[i].color = c; }
        for (int i = 0; i < lights.Count; i++) lights[i].intensity = lightLevels[i] * k;
    }

    private void Finish()
    {
        open = true;
        Show(1f);
        cover.gameObject.SetActive(false);
        if (wallLight != null) wallLight.intensity = wallLightRest;
    }
}
