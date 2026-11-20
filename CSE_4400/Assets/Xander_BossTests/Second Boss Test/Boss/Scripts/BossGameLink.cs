using System.Collections;
using UnityEngine;

// Plugs Xander's scythe boss into Albert's game: its life is the game's Health (so the knight's sword, parry hits,
// i-frames and EnemyDeath's XP + evaporate all work as for any enemy), the bottom boss bar shows it (IBossBar),
// and when it dies BossAttack stops so it can't keep swinging while it fades away.
// Sits on the Boss object next to Health, EnemyDeath and BossAttack.
[RequireComponent(typeof(Health))]
public class BossGameLink : MonoBehaviour, IBossBar
{
    // Name under the boss bar
    [SerializeField] private string displayName = "Second Boss";

    // Seconds after the scene starts before the boss bar fades in and fills up
    [SerializeField] private float barDelay = 0.5f;

    private Health health;

    public Health Health => health;
    public bool FightStarted { get; private set; }
    public bool IsDead => health == null || health.IsDead;
    public string DisplayName => displayName;

    private void Awake()
    {
        health = GetComponent<Health>();
        health.Died += OnDied;
    }

    private IEnumerator Start()
    {
        yield return new WaitForSeconds(barDelay);

        // Start the bar's fade-in + fill first, so it doesn't jump straight to full
        var bar = FindFirstObjectByType<BossHealthBar>();
        if (bar != null) bar.StartCoroutine(bar.PlayIntro());
        FightStarted = true;
    }

    private void OnDied()
    {
        // No more dashes, swings or slashes
        var attack = GetComponent<BossAttack>();
        if (attack != null)
        {
            attack.StopAllCoroutines();
            attack.enabled = false;
        }

        // Hold still and stop touching anything while EnemyDeath darkens and fades it
        var rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.bodyType = RigidbodyType2D.Kinematic;
        }
        foreach (var col in GetComponentsInChildren<Collider2D>()) col.enabled = false;
        foreach (var anim in GetComponentsInChildren<Animator>()) anim.speed = 0f;

        // A slash already in the air disappears with its caster
        foreach (var slash in FindObjectsByType<BossProjectileDamage>(FindObjectsSortMode.None))
            slash.gameObject.SetActive(false);
    }
}
