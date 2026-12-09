using System;
using UnityEngine;

// Hit points for anything that can be damaged. Announces hits and death; owners decide what to do.
public class Health : MonoBehaviour
{
    // Starting hit points
    [SerializeField] private int maxHealth = 3;

    // Seconds of invulnerability after a hit
    [SerializeField] private float invulnerableTime = 0.6f;

    // How fast the sprite blinks while invulnerable
    [SerializeField] private float flashInterval = 0.08f;

    // Current hit points (read-only from outside)
    public int Current { get; private set; }
    public int Max => maxHealth;
    public bool IsDead => Current <= 0;
    public bool IsInvulnerable => invulnerableTimer > 0f;

    // Set by the owner to ignore all damage for a while (boss phase changes, teleporting), no blinking
    public bool Immune { get; set; }

    // Dodge i-frames (the player's roll): blocks hits like the post-hit invulnerability, but no blinking
    public bool Dodging { get; set; }

    // Every hit is multiplied by this (set by the owner, e.g. while a boss's posture is broken)
    public float DamageTakenMultiplier { get; set; } = 1f;

    // Fired on a hit that didn't kill: (damage, direction the hit pushes)
    public event Action<int, Vector2> Damaged;

    // Fired once when hit points reach zero
    public event Action Died;

    private float invulnerableTimer;
    private SpriteRenderer sr;

    // Start at full health
    private void Awake()
    {
        Current = maxHealth;
        sr = GetComponent<SpriteRenderer>();
    }

    // Change the hit points before a fight (the demo build's weaker bosses); starts full
    public void ScaleMax(float scale)
    {
        maxHealth = Mathf.Max(1, Mathf.RoundToInt(maxHealth * scale));
        Current = maxHealth;
    }

    // Count down invulnerability and blink while it lasts
    private void Update()
    {
        if (invulnerableTimer <= 0f) return;

        invulnerableTimer -= Time.deltaTime;
        if (sr == null) return;

        // Toggle visibility every flashInterval; make sure we end visible
        bool visible = invulnerableTimer <= 0f || Mathf.FloorToInt(invulnerableTimer / flashInterval) % 2 == 0;
        sr.enabled = visible;
    }

    // Apply damage coming from a position; returns false if it was ignored.
    // ignoreInvulnerable lets scripted multi-hit attacks (the boss grab) land every hit
    public bool TakeDamage(int amount, Vector2 fromPosition, bool ignoreInvulnerable = false)
    {
        if (IsDead || ((IsInvulnerable || Dodging) && !ignoreInvulnerable) || Immune) return false;

        // A boss with a broken posture takes extra damage (1 = normal)
        if (amount > 0 && DamageTakenMultiplier != 1f) amount = Mathf.Max(1, Mathf.RoundToInt(amount * DamageTakenMultiplier));
        Current = Mathf.Max(0, Current - amount);

        // Push away from whatever hit us
        Vector2 pushDir = ((Vector2)transform.position - fromPosition).normalized;
        if (pushDir == Vector2.zero) pushDir = Vector2.up;

        if (IsDead)
        {
            Died?.Invoke();
        }
        else
        {
            invulnerableTimer = invulnerableTime;
            Damaged?.Invoke(amount, pushDir);
        }
        return true;
    }

    // Raise max health (level-ups); heals by the same amount so the new points arrive full
    public void AddMaxHealth(int amount)
    {
        maxHealth += amount;
        if (!IsDead) Current += amount;
    }

    // Restore hit points, never past max and never for the dead; returns how many it really gave back
    public int Heal(int amount)
    {
        if (IsDead || amount <= 0) return 0;
        int before = Current;
        Current = Mathf.Min(maxHealth, Current + amount);
        return Current - before;
    }

    // Arriving in a new scene hurt (PlayerCarry): this many points below max, never dead
    public void SetMissing(int missing)
    {
        Current = Mathf.Clamp(maxHealth - missing, 1, maxHealth);
    }

    // Back to full health, visible, no invulnerability
    public void ResetHealth()
    {
        Current = maxHealth;
        invulnerableTimer = 0f;
        if (sr != null) sr.enabled = true;
    }
}
