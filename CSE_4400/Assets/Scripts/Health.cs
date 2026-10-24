using System;
using UnityEngine;

// Hit points for anything that can be damaged. Announces hits and death; owners decide what to do.
public class Health : MonoBehaviour
{
    // Starting hit points
    [SerializeField] private int maxHealth = 3;

    [SerializeField] private float invulnerableTime = 0.6f;

    [SerializeField] private float flashInterval = 0.08f;

    public int Current { get; private set; }
    public int Max => maxHealth;
    public bool IsDead => Current <= 0;
    public bool IsInvulnerable => invulnerableTimer > 0f;

    public event Action<int, Vector2> Damaged;

    public event Action Died;

    private float invulnerableTimer;
    private SpriteRenderer sr;

    private void Awake()
    {
        Current = maxHealth;
        sr = GetComponent<SpriteRenderer>();
    }

    private void Update()
    {
        if (invulnerableTimer <= 0f) return;

        invulnerableTimer -= Time.deltaTime;
        if (sr == null) return;

        bool visible = invulnerableTimer <= 0f || Mathf.FloorToInt(invulnerableTimer / flashInterval) % 2 == 0;
        sr.enabled = visible;
    }

    public bool TakeDamage(int amount, Vector2 fromPosition)
    {
        if (IsDead || IsInvulnerable) return false;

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

    public void AddMaxHealth(int amount)
    {
        maxHealth += amount;
        if (!IsDead) Current += amount;
    }

    public void ResetHealth()
    {
        Current = maxHealth;
        invulnerableTimer = 0f;
        if (sr != null) sr.enabled = true;
    }
}