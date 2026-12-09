using UnityEngine;

// Ranged ground enemy: keeps its distance, charges and throws magic orbs when it can see the player,
// and dashes away when the player gets too close. Never walks or dashes off a ledge.
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public class WizardController : MonoBehaviour
{
    private enum State { Idle, Walk, Cast, Dash, Hurt, Dead }

    [Header("Targeting")]
    // Notices the player inside this distance (needs line of sight; 8.5 = just inside the 5.5 camera's half width)
    [SerializeField] private float detectRange = 8.5f;

    // Forgets the player beyond this distance, or after this long without line of sight
    [SerializeField] private float loseRange = 11f;
    [SerializeField] private float loseSightTime = 3f;

    // Tick if the sprite is drawn facing left
    [SerializeField] private bool artFacesLeft;

    [Header("Spacing")]
    // Backs off inside this distance, closes in beyond the far one
    [SerializeField] private float tooClose = 3.5f;
    [SerializeField] private float tooFar = 8f;
    [SerializeField] private float walkSpeed = 1.6f;

    // Won't step off a drop deeper than this many times its own height unless walking toward the player
    [SerializeField] private float maxDropHeights = 3f;

    [Header("Casting")]
    [SerializeField] private MagicOrb orbPrefab;

    // Where the orb forms, relative to the feet (x flips with facing)
    [SerializeField] private Vector2 castPoint = new Vector2(0.45f, 0.75f);

    // Seconds the orb charges before it's thrown, and between casts
    [SerializeField] private float windUp = 0.6f;
    [SerializeField] private float castCooldown = 2.2f;

    [Header("Dash")]
    [SerializeField] private float dashSpeed = 9f;
    [SerializeField] private float dashDuration = 0.25f;
    [SerializeField] private float dashCooldown = 3f;

    [Header("Damage")]
    [SerializeField] private float hurtKnockback = 3.5f;
    [SerializeField] private float hurtDuration = 0.3f;

    private Rigidbody2D rb;
    private Collider2D body;
    private Animator anim;
    private Health health;
    private Transform player;
    private Collider2D playerCollider;
    private int groundMask;

    private State state = State.Idle;
    private float stateTimer, castTimer, dashTimer, noSightTimer;
    private bool aggro;
    private int facing = 1, dashDir;
    private MagicOrb chargingOrb;
    private string currentAnim;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        body = GetComponent<Collider2D>();
        anim = GetComponent<Animator>();
        rb.freezeRotation = true;
        groundMask = LayerMask.GetMask("Ground");
        castTimer = castCooldown * 0.5f;

        health = GetComponent<Health>();
        health.Damaged += OnDamaged;
        health.Died += OnDied;

        var go = GameObject.FindWithTag("Player");
        if (go != null) { player = go.transform; playerCollider = go.GetComponent<Collider2D>(); }
    }

    private void FixedUpdate()
    {
        stateTimer += Time.fixedDeltaTime;
        castTimer -= Time.fixedDeltaTime;
        dashTimer -= Time.fixedDeltaTime;

        switch (state)
        {
            case State.Idle:
            case State.Walk: TickMove(); break;
            case State.Cast: TickCast(); break;
            case State.Dash: TickDash(); break;
            case State.Hurt: if (stateTimer >= hurtDuration) Enter(State.Idle); break;
            case State.Dead: rb.linearVelocity = Vector2.zero; break;
        }
        UpdateAnimation();
    }

    private void Enter(State next)
    {
        state = next;
        stateTimer = 0f;
    }

    // Decide whether to back off, close in, hold position or start a cast
    private void TickMove()
    {
        UpdateAggro();
        if (!aggro) { Stop(); state = State.Idle; return; }

        float dx = PlayerPoint().x - rb.position.x;
        float dist = Vector2.Distance(rb.position, PlayerPoint());
        Face(dx > 0f ? 1 : -1);

        if (dist < tooClose && dashTimer <= 0f && CanStep(-facing, false))
        {
            dashDir = -facing;
            dashTimer = dashCooldown;
            Enter(State.Dash);
            return;
        }

        if (castTimer <= 0f && HasLineOfSight())
        {
            StartCast();
            return;
        }

        int moveDir = dist < tooClose ? -facing : dist > tooFar ? facing : 0;
        if (moveDir != 0 && CanStep(moveDir, moveDir == facing))
        {
            rb.linearVelocity = new Vector2(moveDir * walkSpeed, rb.linearVelocity.y);
            state = State.Walk;
        }
        else
        {
            Stop();
            state = State.Idle;
        }
    }

    private void StartCast()
    {
        Stop();
        Enter(State.Cast);
        if (orbPrefab == null) return;
        chargingOrb = Instantiate(orbPrefab, CastWorldPoint(), Quaternion.identity, transform);
        chargingOrb.SetCaster(transform);
        chargingOrb.SetCharge(0f);
    }

    // Stand still while the orb grows, then throw it at the player
    private void TickCast()
    {
        Stop();
        Face(PlayerPoint().x > rb.position.x ? 1 : -1);
        if (chargingOrb != null)
        {
            chargingOrb.transform.position = CastWorldPoint();
            chargingOrb.SetCharge(stateTimer / windUp);
        }

        if (stateTimer < windUp) return;
        if (chargingOrb != null)
        {
            chargingOrb.Fire(PlayerPoint() - (Vector2)chargingOrb.transform.position);
            chargingOrb = null;
        }
        castTimer = castCooldown;
        Enter(State.Idle);
    }

    // Quick slide away, stopping short of ledges and walls
    private void TickDash()
    {
        if (stateTimer >= dashDuration || !CanStep(dashDir, false))
        {
            Stop();
            Enter(State.Idle);
            return;
        }
        rb.linearVelocity = new Vector2(dashDir * dashSpeed, rb.linearVelocity.y);
    }

    // Notice the player in range with line of sight; forget them when far or hidden for a while
    private void UpdateAggro()
    {
        if (player == null) { aggro = false; return; }
        float dist = Vector2.Distance(rb.position, PlayerPoint());
        bool sight = HasLineOfSight();

        if (!aggro)
        {
            aggro = dist <= detectRange && sight;
            noSightTimer = 0f;
            return;
        }
        noSightTimer = sight ? 0f : noSightTimer + Time.fixedDeltaTime;
        if (dist > loseRange || noSightTimer >= loseSightTime) aggro = false;
    }

    private Vector2 PlayerPoint()
    {
        return playerCollider != null ? (Vector2)playerCollider.bounds.center : (Vector2)player.position;
    }

    private bool HasLineOfSight()
    {
        return !Physics2D.Linecast(CastWorldPoint(), PlayerPoint(), groundMask);
    }

    private Vector2 CastWorldPoint()
    {
        return rb.position + new Vector2(castPoint.x * facing, castPoint.y);
    }

    // No wall in the way, and any drop ahead is shallow enough (or we're closing in on the player)
    private bool CanStep(int dir, bool chasing)
    {
        return GroundSense.CanStep(body.bounds, dir, 0.4f, groundMask, maxDropHeights, chasing);
    }

    private void Stop()
    {
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    private void Face(int dir)
    {
        facing = dir;
        Vector3 s = transform.localScale;
        s.x = Mathf.Abs(s.x) * dir * (artFacesLeft ? -1f : 1f);
        transform.localScale = s;
    }

    private void CancelCast()
    {
        if (chargingOrb != null) Destroy(chargingOrb.gameObject);
        chargingOrb = null;
    }

    private void OnDamaged(int amount, Vector2 pushDir)
    {
        CancelCast();
        aggro = true;
        Enter(State.Hurt);
        rb.linearVelocity = new Vector2(Mathf.Sign(pushDir.x) * hurtKnockback, hurtKnockback * 0.5f);
    }

    // Freeze in place; EnemyDeath handles XP and the evaporate effect
    private void OnDied()
    {
        CancelCast();
        Enter(State.Dead);
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;
        body.enabled = false;
    }

    private void UpdateAnimation()
    {
        if (anim == null) return;
        string next = state switch
        {
            State.Walk => "Walk",
            State.Dash => "Dash",
            _ => "Idle",
        };
        if (next == currentAnim) return;
        currentAnim = next;
        anim.Play(next, 0, 0f);
    }
}
