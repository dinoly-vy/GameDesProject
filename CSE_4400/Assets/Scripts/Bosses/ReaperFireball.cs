using System.Collections.Generic;
using UnityEngine;

// The Reaper's lobbed fireball: flies in an arc to a point on the floor in a set time, hurts the player it touches
// on the way, and bursts there (the burst effect deals the area damage).
[RequireComponent(typeof(SpriteRenderer))]
public class ReaperFireball : MonoBehaviour
{
    // Every fireball in flight, so the boss can clear them when it dies
    public static readonly List<ReaperFireball> Active = new List<ReaperFireball>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearActive() => Active.Clear();

    [SerializeField] private Sprite[] frames;

    [SerializeField] private int damage = 2;
    [SerializeField] private float radius = 0.28f;

    // Spawned where it lands, raised by landOffset (the burst art's base sits below its centre)
    [SerializeField] private GameObject landEffect;

    // Look only, fixed in code: animation speed, the way the flame points in the art (90 = up), and how far above the
    // landing point the burst is centred (its art's base sits below its middle)
    private const float fps = 12f, artAngle = 90f, landOffset = 0.72f;

    private SpriteRenderer sr;
    private Collider2D playerCollider;
    private Vector2 start, target;
    private float flightTime, arc, time;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        var player = GameObject.FindWithTag("Player");
        if (player != null) playerCollider = player.GetComponent<Collider2D>();
    }

    private void OnEnable() => Active.Add(this);
    private void OnDisable() => Active.Remove(this);

    // Fly from `from` to `to` in `seconds`, peaking `arcHeight` above the straight line between them
    public void Throw(Vector2 from, Vector2 to, float seconds, float arcHeight)
    {
        start = from;
        target = to;
        flightTime = Mathf.Max(0.05f, seconds);
        arc = arcHeight;
        time = 0f;
        transform.position = from;
    }

    private Vector2 PointAt(float k) => Vector2.Lerp(start, target, k) + Vector2.up * (arc * 4f * k * (1f - k));

    private void Update()
    {
        time += Time.deltaTime;
        float k = Mathf.Clamp01(time / flightTime);
        Vector2 prev = transform.position;
        Vector2 pos = PointAt(k);
        transform.position = pos;

        // Point along the flight, animate
        Vector2 vel = pos - prev;
        if (vel.sqrMagnitude > 1e-6f)
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg - artAngle);
        if (frames.Length > 0) sr.sprite = frames[(int)(time * fps) % frames.Length];

        // Direct hit on the way down
        if (playerCollider != null && playerCollider.enabled &&
            Vector2.Distance(playerCollider.ClosestPoint(pos), pos) <= radius)
        {
            var health = playerCollider.GetComponentInParent<Health>();
            if (health != null && health.TakeDamage(damage, pos)) { Land(); return; }
        }

        if (k >= 1f) Land();
    }

    // Burst on the floor (same sorting as the fireball) and go
    private void Land()
    {
        if (landEffect != null)
        {
            var fx = Instantiate(landEffect, target + Vector2.up * landOffset * Mathf.Abs(landEffect.transform.localScale.y),
                Quaternion.identity);
            foreach (var r in fx.GetComponentsInChildren<SpriteRenderer>())
            {
                r.sortingLayerID = sr.sortingLayerID;
                r.sortingOrder = sr.sortingOrder;
            }
        }
        Destroy(gameObject);
    }

    // Removed without bursting (the boss died)
    public void Fizzle() => Destroy(gameObject);
}
