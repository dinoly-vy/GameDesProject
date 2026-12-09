using System.Collections;
using UnityEngine;

// Enemy death: award XP, freeze and turn black, then evaporate into rising black particles and fade out.
// Works for one sprite or a character built from many parts.
[RequireComponent(typeof(Health))]
public class EnemyDeath : MonoBehaviour
{
    // XP given to the player on death
    [SerializeField] private int xpReward = 5;

    // Particles that rise off the body while it fades (spawned per death, cleans itself up)
    [SerializeField] private ParticleSystem evaporatePrefab;

    // Look only, fixed in code: seconds to turn black, then seconds to fade out while evaporating
    private const float darkenTime = 0.25f, fadeTime = 0.9f;

    private SpriteRenderer[] parts;
    private Animator anim;

    private void Awake()
    {
        anim = GetComponent<Animator>();
        GetComponent<Health>().Died += OnDied;
        // A health bar over its head while it's being hit (bosses have their own bar at the bottom)
        if (GetComponent<IBossBar>() == null && GetComponent<EnemyHealthBar>() == null) gameObject.AddComponent<EnemyHealthBar>();
    }

    private void OnDied()
    {
        var player = GameObject.FindWithTag("Player");
        if (player != null && player.TryGetComponent(out PlayerExperience experience))
            experience.AddXp(xpReward);

        StartCoroutine(Evaporate());
    }

    private IEnumerator Evaporate()
    {
        // Hold whatever pose it died in
        if (anim != null) anim.speed = 0f;

        // Everything that draws (an empty root renderer on a rigged character doesn't count).
        // A part can vanish mid-fade (a wizard killed while charging: its half-made orb is destroyed a frame later),
        // so every loop below skips parts that are gone
        var found = new System.Collections.Generic.List<SpriteRenderer>();
        foreach (var part in GetComponentsInChildren<SpriteRenderer>())
            if (part.sprite != null) found.Add(part);
        parts = found.ToArray();
        if (parts.Length == 0)
        {
            Destroy(gameObject);
            yield break;
        }

        var start = new Color[parts.Length];
        for (int i = 0; i < parts.Length; i++) start[i] = parts[i].color;
        for (float t = 0f; t < darkenTime; t += Time.deltaTime)
        {
            for (int i = 0; i < parts.Length; i++)
                if (parts[i] != null) parts[i].color = Color.Lerp(start[i], Color.black, t / darkenTime);
            yield return null;
        }
        SetColor(Color.black);

        // Box covering the parts that are still there
        Bounds body = default;
        bool any = false;
        foreach (var part in parts)
        {
            if (part == null) continue;
            if (any) body.Encapsulate(part.bounds);
            else body = part.bounds;
            any = true;
        }

        if (evaporatePrefab != null && any)
        {
            // Emit from that box for as long as the fade lasts
            var fx = Instantiate(evaporatePrefab, body.center, Quaternion.identity);
            var main = fx.main;
            main.duration = fadeTime;
            var shape = fx.shape;
            shape.scale = new Vector3(body.size.x * 0.8f, body.size.y * 0.6f, 0.01f);
            fx.Play();
        }

        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            SetColor(new Color(0f, 0f, 0f, 1f - t / fadeTime));
            yield return null;
        }
        Destroy(gameObject);
    }

    private void SetColor(Color color)
    {
        foreach (var part in parts)
            if (part != null) part.color = color;
    }
}
