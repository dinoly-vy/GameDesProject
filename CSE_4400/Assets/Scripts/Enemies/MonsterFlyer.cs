using UnityEngine;

// Flying rigged monster: drifts near home, then floats after the player straight through terrain.
// Hovers above them between strikes and dives in for a timed hit, so it has to be met in the air.
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(Health))]
public class MonsterFlyer : MonoBehaviour
{
    private enum State { Drift, Hover, Dive, Strike, Hurt, Dead }

    [Header("Movement")]
    [SerializeField] private float driftSpeed = 0.8f;
    [SerializeField] private float hoverSpeed = 3f;
    [SerializeField] private float diveSpeed = 7f;
    // How far from home it drifts
    [SerializeField] private float driftRange = 2.5f;
    // Height above the player while waiting to dive
    [SerializeField] private float hoverHeight = 2.4f;
    // 1 if the art faces right at positive scale, -1 if it faces left
    [SerializeField] private int artFacing = -1;

    [Header("Chase")]
    [SerializeField] private float detectRange = 9f;
    // Goes back home if the player gets this far away
    [SerializeField] private float leashRange = 16f;

    [Header("Attack")]
    [SerializeField] private int attackDamage = 1;
    // Starts the strike when this close to the player
    [SerializeField] private float strikeRange = 1f;
    [SerializeField] private float hitRadius = 0.9f;
    // Seconds into the clip when the hit lands, and total length of the strike
    [SerializeField] private float hitTime = 0.4f;
    [SerializeField] private float strikeDuration = 0.8f;
    // Seconds spent hovering between dives
    [SerializeField] private float hoverTime = 1.6f;
    // Gives up a dive after this long
    [SerializeField] private float maxDiveTime = 1.2f;
    // Damage for touching its body (0 = none)
    [SerializeField] private int touchDamage = 1;

    [Header("Getting hit")]
    [SerializeField] private float hurtKnockback = 5f;
    [SerializeField] private float hurtDuration = 0.3f;

    [Header("Animator states")]
    [SerializeField] private string idleState = "Idle";
    [SerializeField] private string moveState = "Move";
    [SerializeField] private string attackState = "Attack";
    [SerializeField] private string hurtState = "Stuned";

    // Look only, fixed in code: the red flash when hit, and how long it shows
    private const float hitFlashTime = 0.12f;
    private static readonly Color hitFlash = new Color(1f, 0.45f, 0.45f);

    // Gap between the bodies that still counts as touching (same as the slimes)
    private const float TouchDistance = 0.05f;

    private Rigidbody2D rb;
    private Collider2D body;
    private Animator anim;
    private SpriteRenderer[] parts;
    private Transform player;
    private Collider2D playerCollider;
    private Health playerHealth;

    private State state = State.Drift;
    private float stateTimer, flashTimer;
    private bool hitLanded;
    private Vector2 home, driftTarget;
    private int facing;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        body = GetComponent<Collider2D>();
        anim = GetComponent<Animator>();
        parts = GetComponentsInChildren<SpriteRenderer>();
        home = driftTarget = rb.position;
        Face(1);

        var health = GetComponent<Health>();
        health.Damaged += OnDamaged;
        health.Died += OnDied;

        var go = GameObject.FindWithTag("Player");
        if (go == null) return;
        player = go.transform;
        playerCollider = go.GetComponent<Collider2D>();
        playerHealth = go.GetComponent<Health>();
    }

    private void Update()
    {
        // Fade the hit flash back to normal
        if (flashTimer <= 0f || state == State.Dead) return;
        flashTimer -= Time.deltaTime;
        if (flashTimer <= 0f) Tint(Color.white);
    }

    private void FixedUpdate()
    {
        if (state == State.Dead) return;
        stateTimer += Time.fixedDeltaTime;
        TouchPlayer();
        switch (state)
        {
            case State.Drift: TickDrift(); break;
            case State.Hover: TickHover(); break;
            case State.Dive: TickDive(); break;
            case State.Strike: TickStrike(); break;
            case State.Hurt: if (stateTimer >= hurtDuration) Enter(State.Hover); break;
        }
    }

    private void Enter(State next)
    {
        state = next;
        stateTimer = 0f;
        if (next == State.Strike)
        {
            hitLanded = false;
            rb.linearVelocity = Vector2.zero;
            anim.Play(attackState, 0, 0f);
        }
        if (next == State.Hurt) anim.Play(hurtState, 0, 0f);
        if (next == State.Drift) home = rb.position;
    }

    // Wander slowly around home until the player comes near
    private void TickDrift()
    {
        if (PlayerDistance() <= detectRange) { Enter(State.Hover); return; }
        if (Vector2.Distance(rb.position, driftTarget) < 0.2f)
            driftTarget = home + Random.insideUnitCircle * driftRange;
        MoveTo(driftTarget, driftSpeed);
    }

    // Float over the player, then dive
    private void TickHover()
    {
        if (PlayerDistance() > leashRange) { Enter(State.Drift); return; }
        MoveTo(PlayerCentre() + Vector2.up * hoverHeight, hoverSpeed);
        if (stateTimer >= hoverTime) Enter(State.Dive);
    }

    private void TickDive()
    {
        MoveTo(PlayerCentre(), diveSpeed);
        if (Vector2.Distance(body.bounds.center, PlayerCentre()) <= strikeRange) Enter(State.Strike);
        else if (stateTimer >= maxDiveTime) Enter(State.Hover);
    }

    // Hangs in place and swings; the hit lands once, partway through the clip
    private void TickStrike()
    {
        rb.linearVelocity = Vector2.zero;
        if (!hitLanded && stateTimer >= hitTime)
        {
            hitLanded = true;
            if (playerCollider != null && playerCollider.enabled && playerHealth != null &&
                Vector2.Distance(playerCollider.ClosestPoint(body.bounds.center), body.bounds.center) <= hitRadius)
                playerHealth.TakeDamage(attackDamage, rb.position);
        }
        if (stateTimer >= strikeDuration) Enter(State.Hover);
    }

    // Hurts the player while they touch the body. Not in a dive or strike: those end right on top of
    // the player, and touch damage there would replace the timed hit that gives them time to dodge
    private void TouchPlayer()
    {
        if (touchDamage <= 0 || state == State.Dive || state == State.Strike) return;
        if (playerCollider == null || !playerCollider.enabled || playerHealth == null) return;
        ColliderDistance2D gap = Physics2D.Distance(body, playerCollider);
        if (gap.isValid && gap.distance <= TouchDistance) playerHealth.TakeDamage(touchDamage, body.bounds.center);
    }

    private void MoveTo(Vector2 target, float speed)
    {
        Vector2 offset = target - rb.position;
        rb.linearVelocity = Vector2.ClampMagnitude(offset / Time.fixedDeltaTime, speed);
        if (Mathf.Abs(offset.x) > 0.1f) Face(offset.x > 0f ? 1 : -1);
        string clip = state == State.Drift ? idleState : moveState;
        if (!anim.GetCurrentAnimatorStateInfo(0).IsName(clip)) anim.Play(clip);
    }

    private void Face(int dir)
    {
        if (dir == facing) return;
        facing = dir;
        Vector3 s = transform.localScale;
        s.x = Mathf.Abs(s.x) * dir * artFacing;
        transform.localScale = s;
    }

    private Vector2 PlayerCentre()
    {
        if (playerCollider != null) return playerCollider.bounds.center;
        return player != null ? (Vector2)player.position : rb.position;
    }

    private float PlayerDistance() => Vector2.Distance(rb.position, PlayerCentre());

    private void Tint(Color color)
    {
        foreach (var part in parts) part.color = color;
    }

    private void OnDamaged(int amount, Vector2 pushDir)
    {
        Tint(hitFlash);
        flashTimer = hitFlashTime;
        Enter(State.Hurt);
        rb.linearVelocity = (rb.position - PlayerCentre()).normalized * hurtKnockback;
    }

    // Stop dead; EnemyDeath handles XP and the evaporate effect
    private void OnDied()
    {
        state = State.Dead;
        Tint(Color.white);
        rb.linearVelocity = Vector2.zero;
        body.enabled = false;
    }
}
