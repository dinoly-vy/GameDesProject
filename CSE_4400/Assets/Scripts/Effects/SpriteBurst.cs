using UnityEngine;

// Plays a row of sprites once (a spell burst, an explosion, a pop) and removes itself.
// Can hurt the player while chosen frames are showing.
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteBurst : MonoBehaviour
{
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float fps = 14f;

    // Plays this many times faster (e.g. 2.5 makes a slow effect pop like an explosion)
    public float speed = 1f;

    // Direction the art points, in degrees (0 = right, 90 = up); Aim() turns the effect to face a direction
    [SerializeField] private float artAngle;

    [Header("Damage (0 = harmless)")]
    [SerializeField] private int damage;
    [SerializeField] private float radius = 1f;

    // Hit circle centre in the art's own space (turns, flips and scales with the effect)
    [SerializeField] private Vector2 hitOffset;

    // Frames (counting from 0, inclusive) during which the circle hurts
    [SerializeField] private int hitFrom, hitTo;

    private SpriteRenderer sr;
    private Collider2D playerCollider;
    private float time;
    private bool hasHit;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (frames.Length > 0) sr.sprite = frames[0];
        var player = GameObject.FindWithTag("Player");
        if (player != null) playerCollider = player.GetComponent<Collider2D>();
    }

    // Just the visual: the spawner deals the damage itself (e.g. the boss grab's explosion)
    public void MakeHarmless() => damage = 0;

    // Point the effect along dir; mirrors instead of turning upside down when that's the closer fit
    public void Aim(Vector2 dir)
    {
        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        float mirroredArt = 180f - artAngle;
        bool mirror = Mathf.Abs(Mathf.DeltaAngle(angle, mirroredArt)) < Mathf.Abs(Mathf.DeltaAngle(angle, artAngle));

        Vector3 s = transform.localScale;
        s.x = Mathf.Abs(s.x) * (mirror ? -1f : 1f);
        transform.localScale = s;
        transform.rotation = Quaternion.Euler(0f, 0f, angle - (mirror ? mirroredArt : artAngle));
    }

    private void Update()
    {
        time += Time.deltaTime * speed;
        int frame = (int)(time * fps);
        if (frame >= frames.Length) { Destroy(gameObject); return; }
        sr.sprite = frames[frame];

        if (damage > 0 && !hasHit && frame >= hitFrom && frame <= hitTo) TryHit();
    }

    // One hit per burst, on the player only
    private void TryHit()
    {
        if (playerCollider == null || !playerCollider.enabled) return;
        Vector2 centre = transform.TransformPoint(hitOffset);
        float r = radius * Mathf.Abs(transform.lossyScale.y);
        if (Vector2.Distance(playerCollider.ClosestPoint(centre), centre) > r) return;

        var health = playerCollider.GetComponentInParent<Health>();
        if (health != null && health.TakeDamage(damage, centre)) hasHit = true;
    }

    // Show the hit circle in the Scene view when selected
    private void OnDrawGizmosSelected()
    {
        if (damage <= 0) return;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.TransformPoint(hitOffset), radius * Mathf.Abs(transform.lossyScale.y));
    }
}
