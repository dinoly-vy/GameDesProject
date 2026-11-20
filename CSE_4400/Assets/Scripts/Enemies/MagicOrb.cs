using System.Collections.Generic;
using UnityEngine;

// Wizard spell: grows in the caster's hand while charging, then flies straight.
// Hurts the player on contact and pops against Ground geometry. A parried orb flies back and hurts enemies instead.
public class MagicOrb : MonoBehaviour
{
    // Every orb in the scene, so the player's parry can find them (orbs have no colliders)
    public static readonly List<MagicOrb> Active = new List<MagicOrb>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearActive() => Active.Clear();

    // Flight speed in units per second
    [SerializeField] private float speed = 7f;

    // Hit radius
    [SerializeField] private float radius = 0.22f;

    [SerializeField] private int damage = 1;

    // Seconds before it fizzles on its own
    [SerializeField] private float lifetime = 4f;

    // Small burst spawned where it pops
    [SerializeField] private ParticleSystem popPrefab;

    // Optional sprite effect spawned where it pops, turned the way the orb was flying
    [SerializeField] private GameObject popEffect;

    // Turn the sprite to point where it flies (for drawn bolts; art must point right)
    [SerializeField] private bool faceVelocity;

    // 0 = a round hit area. Above 0: the hit area is this long across the flight direction (a capsule of radius
    // `radius`), for tall shapes like the Reaper's crescent
    [SerializeField] private float hitLength;

    private Vector2 velocity;
    private bool flying;
    private float age;
    private Collider2D playerCollider;
    private int groundMask;
    private int enemyMask;

    // Who cast it; a parried orb flies back at this caster
    private Transform caster;

    // Parried: now flies at enemies and ignores the player
    public bool Reflected { get; private set; }

    public Transform Caster => caster;

    // Only orbs already thrown can be parried, not ones still charging in the hand
    public bool IsFlying => flying;
    public float Radius => radius;

    private void Awake()
    {
        groundMask = LayerMask.GetMask("Ground");
        enemyMask = LayerMask.GetMask("Enemy");
        var player = GameObject.FindWithTag("Player");
        if (player != null) playerCollider = player.GetComponent<Collider2D>();
    }

    private void OnEnable() => Active.Add(this);
    private void OnDisable() => Active.Remove(this);

    public void SetCaster(Transform who)
    {
        caster = who;
    }

    // Parried: aim at where the caster is right now (no tracking after this), or straight back if it's gone
    public void Reflect(int newDamage, float speedMultiplier)
    {
        Vector2 dir = -velocity;
        if (caster != null && caster.TryGetComponent(out Health casterHealth) && !casterHealth.IsDead)
        {
            var col = caster.GetComponent<Collider2D>();
            Vector2 target = col != null ? (Vector2)col.bounds.center : (Vector2)caster.position;
            dir = target - (Vector2)transform.position;
        }

        velocity = dir.normalized * speed * speedMultiplier;
        FaceVelocity();
        damage = newDamage;
        age = 0f;
        Reflected = true;
    }

    // 0..1 charge progress while still in the caster's hand
    public void SetCharge(float t)
    {
        transform.localScale = Vector3.one * Mathf.Lerp(0.15f, 1f, t);
    }

    // Throw it; speedMultiplier lets a caster fire faster orbs without a separate prefab
    public void Fire(Vector2 direction, float speedMultiplier = 1f)
    {
        transform.SetParent(null, true);
        transform.localScale = Vector3.one;
        velocity = direction.normalized * speed * speedMultiplier;
        FaceVelocity();
        flying = true;
    }

    private void FaceVelocity()
    {
        if (faceVelocity && velocity != Vector2.zero)
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(velocity.y, velocity.x) * Mathf.Rad2Deg);
    }

    private void Update()
    {
        if (!flying) return;

        age += Time.deltaTime;
        if (age >= lifetime) { Pop(); return; }

        Vector2 pos = transform.position;
        Vector2 step = velocity * Time.deltaTime;
        if (Physics2D.CircleCast(pos, radius * 0.5f, velocity, step.magnitude, groundMask)) { Pop(); return; }
        transform.position = pos + step;

        // Reflected: the first living enemy it touches takes the hit
        if (Reflected)
        {
            var hit = Physics2D.OverlapCircle(transform.position, radius, enemyMask);
            var enemy = hit != null ? hit.GetComponentInParent<Health>() : null;
            if (enemy != null && !enemy.IsDead)
            {
                if (enemy.TakeDamage(damage, transform.position) && enemy.TryGetComponent(out IPostureTarget posture))
                    posture.TakePosture(PostureHit.Reflect);
                Pop();
            }
            return;
        }

        if (playerCollider != null && playerCollider.enabled && TouchesPlayer())
        {
            var health = playerCollider.GetComponentInParent<Health>();
            if (health != null) health.TakeDamage(damage, transform.position);
            Pop();
        }
    }

    // Round hit area, or a capsule across the flight direction (checked as circles along its length)
    private bool TouchesPlayer()
    {
        Vector2 pos = transform.position;
        if (hitLength <= 0f || velocity == Vector2.zero)
            return Vector2.Distance(playerCollider.ClosestPoint(pos), pos) <= radius;

        Vector2 across = new Vector2(-velocity.y, velocity.x).normalized;
        int samples = Mathf.Max(2, Mathf.CeilToInt(hitLength / radius) + 1);
        for (int i = 0; i < samples; i++)
        {
            Vector2 p = pos + across * Mathf.Lerp(-hitLength * 0.5f, hitLength * 0.5f, i / (samples - 1f));
            if (Vector2.Distance(playerCollider.ClosestPoint(p), p) <= radius) return true;
        }
        return false;
    }

    public void Pop()
    {
        if (popPrefab != null) Instantiate(popPrefab, transform.position, Quaternion.identity).Play();
        if (popEffect != null) Instantiate(popEffect, transform.position, transform.rotation);
        Destroy(gameObject);
    }
}
