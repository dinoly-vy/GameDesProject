using System.Collections.Generic;
using UnityEngine;

// Boss aerial shot: bursts up and outward, curves round toward the player while slowing to a hover,
// keeps aiming for a moment, then locks onto where the player is right then and flies straight there (no more tracking).
public class BossHomingShot : MonoBehaviour
{
    private enum Stage { Launch, Arc, Aim, Strike }

    // Every shot in the scene, so the boss can clear them when it dies
    public static readonly List<BossHomingShot> Active = new List<BossHomingShot>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearActive() => Active.Clear();

    [Header("Art")]
    // Played once as it appears, then the fly frames loop
    [SerializeField] private Sprite[] spawnFrames;
    [SerializeField] private Sprite[] flyFrames;
    [SerializeField] private float fps = 14f;

    // Direction the comet's head points in the art, in degrees (0 = right, 90 = up)
    [SerializeField] private float artAngle = 228f;

    // Brightens to this colour just before it locks on (the "get ready to dodge" tell)
    [SerializeField] private Color lockFlash = new Color(1f, 0.75f, 1f);
    [SerializeField] private float lockFlashTime = 0.15f;

    [Header("Flight")]
    // Straight out of the hand for launchTime seconds
    [SerializeField] private float launchSpeed = 7f;
    [SerializeField] private float launchTime = 0.2f;

    // Then curves toward the player (turnRate = max degrees per second, so no sharp turns) while slowing to hoverSpeed
    [SerializeField] private float turnRate = 420f;
    [SerializeField] private float arcTime = 0.55f;
    [SerializeField] private float hoverSpeed = 0.25f;

    // Seconds hovering and aiming before it locks onto the player's position
    [SerializeField] private float aimTime = 0.5f;

    // Speed of the final straight strike
    [SerializeField] private float strikeSpeed = 16f;

    [SerializeField] private float lifetime = 6f;

    [Header("Hit")]
    [SerializeField] private int damage = 1;
    [SerializeField] private float radius = 0.25f;

    // Spawned where it pops (on the player or on Ground)
    [SerializeField] private GameObject popEffect;

    private SpriteRenderer sr;
    private Collider2D playerCollider;
    private int groundMask;

    private Stage stage;
    private float stageTime, age, speedScale = 1f;
    private Vector2 dir;
    private float speed;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        groundMask = LayerMask.GetMask("Ground");
        var player = GameObject.FindWithTag("Player");
        if (player != null) playerCollider = player.GetComponent<Collider2D>();
    }

    private void OnEnable() => Active.Add(this);
    private void OnDisable() => Active.Remove(this);

    // Called by the boss right after spawning: initial direction and a phase speed-up
    public void Launch(Vector2 direction, float speedMultiplier = 1f)
    {
        dir = direction.normalized;
        speedScale = speedMultiplier;
        speed = launchSpeed * speedScale;
        stage = Stage.Launch;
        stageTime = 0f;
        PointAlong(dir);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        age += dt;
        stageTime += dt;
        if (age >= lifetime) { Pop(); return; }

        switch (stage)
        {
            case Stage.Launch:
                if (stageTime >= launchTime) NextStage(Stage.Arc);
                break;

            case Stage.Arc:
                // Turn toward the player a little each frame and ease the speed down to a hover
                TurnToward(PlayerPoint(), turnRate * dt);
                float t = Mathf.Clamp01(stageTime / arcTime);
                speed = Mathf.Lerp(launchSpeed * speedScale, hoverSpeed, t * (2f - t));
                if (stageTime >= arcTime) NextStage(Stage.Aim);
                break;

            case Stage.Aim:
                // Nearly still, nose following the player; flash just before locking on
                TurnToward(PlayerPoint(), turnRate * 1.5f * dt);
                speed = Mathf.MoveTowards(speed, 0f, hoverSpeed * 2f * dt);
                sr.color = aimTime - stageTime <= lockFlashTime ? lockFlash : Color.white;
                if (stageTime >= aimTime)
                {
                    // Lock: aim at where the player is now and never adjust again
                    dir = (PlayerPoint() - (Vector2)transform.position).normalized;
                    speed = strikeSpeed * speedScale;
                    sr.color = Color.white;
                    NextStage(Stage.Strike);
                }
                break;
        }

        Move(dt);
        Animate();
        CheckPlayerHit();
    }

    private void NextStage(Stage next)
    {
        stage = next;
        stageTime = 0f;
    }

    // Rotate the flight direction toward a point by at most maxDegrees
    private void TurnToward(Vector2 target, float maxDegrees)
    {
        Vector2 want = target - (Vector2)transform.position;
        if (want == Vector2.zero) return;
        float current = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        float goal = Mathf.Atan2(want.y, want.x) * Mathf.Rad2Deg;
        float a = Mathf.MoveTowardsAngle(current, goal, maxDegrees) * Mathf.Deg2Rad;
        dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    // Step forward; pop on walls, floor or ceiling
    private void Move(float dt)
    {
        Vector2 pos = transform.position;
        Vector2 step = dir * speed * dt;
        if (step != Vector2.zero && Physics2D.CircleCast(pos, radius * 0.5f, dir, step.magnitude, groundMask)) { Pop(); return; }
        transform.position = pos + step;
        PointAlong(dir);
    }

    private void PointAlong(Vector2 d)
    {
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - artAngle);
    }

    private void Animate()
    {
        int frame = (int)(age * fps);
        if (frame < spawnFrames.Length) sr.sprite = spawnFrames[frame];
        else if (flyFrames.Length > 0) sr.sprite = flyFrames[(frame - spawnFrames.Length) % flyFrames.Length];
    }

    private void CheckPlayerHit()
    {
        if (!gameObject.activeSelf || playerCollider == null || !playerCollider.enabled) return;
        Vector2 p = transform.position;
        if (Vector2.Distance(playerCollider.ClosestPoint(p), p) > radius) return;
        var health = playerCollider.GetComponentInParent<Health>();
        if (health != null) health.TakeDamage(damage, p);
        Pop();
    }

    private Vector2 PlayerPoint()
    {
        return playerCollider != null ? (Vector2)playerCollider.bounds.center : (Vector2)transform.position + dir;
    }

    public void Pop()
    {
        if (!gameObject.activeSelf) return;
        if (popEffect != null) Instantiate(popEffect, transform.position, Quaternion.identity);
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
