using System.Collections;
using UnityEngine;

// Enemy death: award XP, freeze and turn black, then evaporate into rising black particles and fade out.
[RequireComponent(typeof(Health))]
public class EnemyDeath : MonoBehaviour
{
    // XP given to the player on death
    [SerializeField] private int xpReward = 5;

    // Particles that rise off the body while it fades (spawned per death, cleans itself up)
    [SerializeField] private ParticleSystem evaporatePrefab;

    // Seconds to go from normal colour to black
    [SerializeField] private float darkenTime = 0.25f;

    // Seconds to fade out while evaporating
    [SerializeField] private float fadeTime = 0.9f;

    private SpriteRenderer sr;
    private Animator anim;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        anim = GetComponent<Animator>();
        GetComponent<Health>().Died += OnDied;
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

        Color start = sr.color;
        for (float t = 0f; t < darkenTime; t += Time.deltaTime)
        {
            sr.color = Color.Lerp(start, Color.black, t / darkenTime);
            yield return null;
        }
        sr.color = Color.black;

        if (evaporatePrefab != null)
        {
            // Emit from a box covering the body, for as long as the fade lasts
            Bounds body = sr.bounds;
            var fx = Instantiate(evaporatePrefab, body.center, Quaternion.identity);
            var main = fx.main;
            main.duration = fadeTime;
            var shape = fx.shape;
            shape.scale = new Vector3(body.size.x * 0.8f, body.size.y * 0.6f, 0.01f);
            fx.Play();
        }

        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            sr.color = new Color(0f, 0f, 0f, 1f - t / fadeTime);
            yield return null;
        }
        Destroy(gameObject);
    }
}
