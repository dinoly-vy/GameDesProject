using UnityEngine;

// Ground enemy: hops back and forth on its platform, hops after the player when they're reachable
// on roughly the same level, and hurts on contact. Never hops off a ledge.
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class SlimeController : MonoBehaviour
{
    private enum State { Patrol, Chase, Hurt, Dead }

    [Header("Movement")]
    // Seconds between hops (patrolling / chasing)
    [SerializeField] private float patrolHopInterval = 1.1f;
    [SerializeField] private float chaseHopInterval = 0.55f;

    // Hop velocity (sideways, up)
    [SerializeField] private Vector2 hopVelocity = new Vector2(2.2f, 4.5f);

    // How far from where it settled it patrols before turning back
    [SerializeField] private float patrolRange = 3f;

    // Won't hop off a drop deeper than this many times its own height unless chasing the player
    [SerializeField] private float maxDropHeights = 3f;

    [Header("Chase")]
    // Starts chasing inside this distance, if the player is reachable
    [SerializeField] private float detectRange = 7f;

    // Player can be at most this far above to count as reachable (slimes can't climb, but can drop down)
    [SerializeField] private float reachableHeight = 1.5f;

    // Seconds the player can stay unreachable or out of range before the slime gives up
    [SerializeField] private float giveUpTime = 1.5f;

    [Header("Damage")]
    // Damage dealt by touching the slime
    [SerializeField] private int contactDamage = 1;

    // Push speed and stun when hit
    [SerializeField] private float hurtKnockback = 4f;
    [SerializeField] private float hurtDuration = 0.35f;

    [Header("Animation")]
    // Squish speed while patrolling / chasing
    [SerializeField] private float patrolAnimFps = 15f;
    [SerializeField] private float chaseAnimFps = 30f;

    private Rigidbody2D rb;
    private Collider2D body;
    private SpriteLoop spriteLoop;
    private Health health;
    private Transform player;
    private Collider2D playerCollider;
    private int groundMask;

    private State state = State.Patrol;
    private float stateTimer, hopTimer, unreachableTimer;
    private Vector2 home;
    private int patrolDir = 1;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        body = GetComponent<Collider2D>();
        spriteLoop = GetComponent<SpriteLoop>();
        rb.freezeRotation = true;
        groundMask = LayerMask.GetMask("Ground");
        home = rb.position;
        patrolDir = Random.value < 0.5f ? -1 : 1;
        hopTimer = Random.Range(0f, patrolHopInterval);

        health = GetComponent<Health>();
        health.Damaged += OnDamaged;
        health.Died += OnDied;

        var go = GameObject.FindWithTag("Player");
        if (go != null) { player = go.transform; playerCollider = go.GetComponent<Collider2D>(); }
    }

    private void FixedUpdate()
    {
        stateTimer += Time.fixedDeltaTime;
        switch (state)
        {
            case State.Patrol: TickPatrol(); break;
            case State.Chase: TickChase(); break;
            case State.Hurt: if (stateTimer >= hurtDuration) Enter(State.Chase); break;
            case State.Dead: rb.linearVelocity = Vector2.zero; return;
        }
        TouchDamage();
    }

    private void Enter(State next)
    {
        state = next;
        stateTimer = 0f;
        unreachableTimer = 0f;
        if (next == State.Patrol) home = rb.position;
        if (spriteLoop != null) spriteLoop.fps = next == State.Chase ? chaseAnimFps : patrolAnimFps;
    }

    // Hop to and fro around home; turn at ledges, walls and the edge of the patrol range
    private void TickPatrol()
    {
        if (CanReachPlayer() && PlayerDistance() <= detectRange) { Enter(State.Chase); return; }

        if (!Grounded()) return;
        Brake();
        if (Mathf.Abs(rb.position.x - home.x) > patrolRange && Mathf.Sign(rb.position.x - home.x) == patrolDir)
            patrolDir = -patrolDir;
        if (!CanHop(patrolDir, false)) patrolDir = -patrolDir;

        hopTimer -= Time.fixedDeltaTime;
        if (hopTimer <= 0f && CanHop(patrolDir, false))
        {
            Hop(patrolDir);
            hopTimer = patrolHopInterval;
        }
    }

    // Hop toward the player; give up if they stay unreachable
    private void TickChase()
    {
        bool reachable = CanReachPlayer() && PlayerDistance() <= detectRange * 1.5f;
        unreachableTimer = reachable ? 0f : unreachableTimer + Time.fixedDeltaTime;
        if (unreachableTimer >= giveUpTime) { Enter(State.Patrol); return; }

        if (!Grounded()) return;
        Brake();
        int dir = player.position.x > rb.position.x ? 1 : -1;
        hopTimer -= Time.fixedDeltaTime;
        if (hopTimer <= 0f && CanHop(dir, true))
        {
            Hop(dir);
            hopTimer = chaseHopInterval;
        }
    }

    private void Hop(int dir)
    {
        rb.linearVelocity = new Vector2(dir * hopVelocity.x, hopVelocity.y);
    }

    // Kill sideways sliding between hops
    private void Brake()
    {
        rb.linearVelocity = new Vector2(Mathf.MoveTowards(rb.linearVelocity.x, 0f, 20f * Time.fixedDeltaTime), rb.linearVelocity.y);
    }

    // No wall in the way, and the drop at the landing spot is shallow enough (or we're chasing the player)
    private bool CanHop(int dir, bool chasing)
    {
        float hopDistance = hopVelocity.x * (2f * hopVelocity.y / (-Physics2D.gravity.y * rb.gravityScale));
        return GroundSense.CanStep(body.bounds, dir, hopDistance * 0.6f, groundMask, maxDropHeights, chasing);
    }

    private bool Grounded()
    {
        Bounds b = body.bounds;
        return Physics2D.BoxCast(b.center, new Vector2(b.size.x * 0.8f, 0.05f), 0f, Vector2.down, b.extents.y + 0.05f, groundMask);
    }

    // Slimes can't climb, so only chase players who aren't far above, with nothing solid between
    private bool CanReachPlayer()
    {
        if (player == null) return false;
        Vector2 target = playerCollider != null ? (Vector2)playerCollider.bounds.center : (Vector2)player.position;
        if (target.y - body.bounds.center.y > reachableHeight) return false;
        return !Physics2D.Linecast(body.bounds.center, target, groundMask);
    }

    private float PlayerDistance()
    {
        return player == null ? float.MaxValue : Vector2.Distance(rb.position, player.position);
    }

    private void TouchDamage()
    {
        if (playerCollider == null || !playerCollider.enabled) return;
        if (Physics2D.Distance(body, playerCollider).distance > 0.05f) return;
        var target = playerCollider.GetComponentInParent<Health>();
        if (target != null) target.TakeDamage(contactDamage, rb.position);
    }

    private void OnDamaged(int amount, Vector2 pushDir)
    {
        Enter(State.Hurt);
        rb.linearVelocity = new Vector2(Mathf.Sign(pushDir.x) * hurtKnockback, hurtKnockback * 0.6f);
    }

    // Freeze in place; EnemyDeath handles XP and the evaporate effect
    private void OnDied()
    {
        Enter(State.Dead);
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;
        body.enabled = false;
    }
}
