using UnityEngine;

// Walking monster for the rigged Dungeon Characters: patrols, chases the player, walks up and down
// slopes, and hits with a timed attack animation; bumping into its body hurts too. Plays its clips by state name.
[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D), typeof(Health))]
public class MonsterController : MonoBehaviour
{
    private enum State { Patrol, Chase, Attack, Hurt, Dead }

    [Header("Movement")]
    [SerializeField] private float patrolSpeed = 1.2f;
    [SerializeField] private float chaseSpeed = 3f;
    // How far from where it started it patrols, and how long it stands at each end
    [SerializeField] private float patrolRange = 3f;
    [SerializeField] private float patrolPause = 1f;
    // Won't step off a drop deeper than this many times its own height unless chasing the player
    [SerializeField] private float maxDropHeights = 3f;
    // 1 if the art faces right at positive scale, -1 if it faces left
    [SerializeField] private int artFacing = -1;

    [Header("Chase")]
    // Starts chasing inside this distance, if the player is reachable
    [SerializeField] private float detectRange = 7f;
    // Player can be at most this far above to count as reachable
    [SerializeField] private float reachableHeight = 3.5f;
    // Seconds the player can stay unreachable or out of range before it gives up
    [SerializeField] private float giveUpTime = 1.5f;

    [Header("Attack")]
    [SerializeField] private int attackDamage = 1;
    // Starts an attack when the player is this close (from the front of the body)
    [SerializeField] private float attackRange = 0.5f;
    // Size of the hit area in front of the body
    [SerializeField] private Vector2 attackBox = new Vector2(0.9f, 1f);
    // Seconds into the attack clip when the hit lands, and total length of the attack
    [SerializeField] private float attackHitTime = 0.35f;
    [SerializeField] private float attackDuration = 0.8f;
    // Seconds after an attack before the next one
    [SerializeField] private float attackCooldown = 1f;
    // Damage for touching its body (0 = none)
    [SerializeField] private int touchDamage = 1;

    [Range(0f, 1f)]
    [SerializeField] private float swingMoveFraction = 0.7f;
    // Seconds to slow to a stop after the hit lands
    [SerializeField] private float swingStopTime = 0.25f;
    // Stops this far short of the player, so touching them doesn't land before the swing does
    [SerializeField] private float swingStopGap = 0.12f;

    [Header("Ranged (leave empty for melee)")]
    // Fired at the player instead of a swing, attackHitTime into the clip
    [SerializeField] private MagicOrb projectile;
    // Where the shot leaves, from the body's centre (x = forward)
    [SerializeField] private Vector2 muzzle = new Vector2(0.4f, 0.1f);
    // Stops and shoots when the player is this close with a clear line
    [SerializeField] private float shootRange = 9f;

    [Header("Getting hit")]
    // Off for heavy monsters: they take the hit and keep going
    [SerializeField] private bool staggers = true;
    [SerializeField] private float hurtKnockback = 4f;
    [SerializeField] private float hurtDuration = 0.35f;

    [Header("Animator states")]
    [SerializeField] private string idleState = "Idle";
    [SerializeField] private string moveState = "Move";
    [SerializeField] private string attackState = "Attack";
    [SerializeField] private string hurtState = "Stuned";
    // Move clip speed while patrolling / chasing
    [SerializeField] private float patrolAnimSpeed = 1f;
    [SerializeField] private float chaseAnimSpeed = 1.5f;

    // Look only, fixed in code: the red flash when hit, and how long it shows
    private const float hitFlashTime = 0.12f;
    private static readonly Color hitFlash = new Color(1f, 0.45f, 0.45f);

    // Steepest ground it walks on (matches the player's maxSlopeAngle), and how far it pulls down over a crest
    private const float MinGroundNormalY = 0.64f;
    private const float SnapDistance = 0.4f;
    // How far ahead and below the feet it looks for thorns
    private const float HazardLook = 0.5f, HazardDepth = 1.5f;
    // Gap between the bodies that still counts as touching (same as the slimes)
    private const float TouchDistance = 0.05f;
    // Seconds to blend the upper body in and out of a swing, and the legs between clips
    private const float UpperBlendTime = 0.08f, LegBlendTime = 0.1f;

    private Rigidbody2D rb;
    private Collider2D body;
    private Animator anim;
    private Health health;
    private SpriteRenderer[] parts;
    private Transform player;
    private Collider2D playerCollider;
    private Health playerHealth;
    private int groundMask;
    private float defaultGravity;

    private State state = State.Patrol;
    private float stateTimer, cooldownTimer, unreachableTimer, flashTimer, pauseTimer;
    private bool grounded, groundedLastTick, hitLanded;
    private Vector2 groundNormal = Vector2.up;
    private float groundGap;
    private Vector2 home;
    private int patrolDir = 1, facing = 1;

    // The swing plays on this Animator layer over the walking legs (-1 = no such layer)
    private int upperLayer = -1;
    private float upperWeight;
    // The current attack started on the move, and how fast it's still walking
    private bool walkingSwing;
    private float swingSpeedNow;
    // Clip the legs are on (base layer)
    private string legClip;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        body = GetComponent<Collider2D>();
        anim = GetComponent<Animator>();
        upperLayer = anim.GetLayerIndex("Upper Body");
        parts = GetComponentsInChildren<SpriteRenderer>();
        rb.freezeRotation = true;
        defaultGravity = rb.gravityScale;
        groundMask = LayerMask.GetMask("Ground");
        home = rb.position;
        patrolDir = Random.value < 0.5f ? -1 : 1;
        facing = 0;
        Face(patrolDir);

        health = GetComponent<Health>();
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
        cooldownTimer -= Time.fixedDeltaTime;

        grounded = CheckGround();
        // Gravity is off while grounded, so settle the last small gap by hand
        if (grounded && state != State.Hurt) rb.position += Vector2.down * groundGap;
        // Just walked over a crest: stay on the ground instead of stepping off into the air
        if (!grounded && groundedLastTick && state != State.Hurt) grounded = SnapToGround();
        groundedLastTick = grounded;
        TouchPlayer();

        // Blend the upper body in for a walking swing, and back out after it
        if (upperLayer >= 0)
        {
            upperWeight = Mathf.MoveTowards(upperWeight, walkingSwing ? 1f : 0f, Time.fixedDeltaTime / UpperBlendTime);
            anim.SetLayerWeight(upperLayer, upperWeight);
        }

        switch (state)
        {
            case State.Patrol: TickPatrol(); break;
            case State.Chase: TickChase(); break;
            case State.Attack: TickAttack(); break;
            case State.Hurt: if (stateTimer >= hurtDuration) Enter(State.Chase); break;
        }
    }

    private void Enter(State next)
    {
        state = next;
        stateTimer = 0f;
        unreachableTimer = 0f;
        pauseTimer = 0f;
        if (next != State.Attack) walkingSwing = false;
        if (next == State.Patrol) home = rb.position;
        if (next == State.Attack)
        {
            hitLanded = false;
            anim.speed = 1f;
            if (walkingSwing) anim.Play(attackState, upperLayer, 0f);
            else PlayWholeBody(attackState);
        }
        if (next == State.Hurt)
        {
            anim.speed = 1f;
            PlayWholeBody(hurtState);
        }
    }

    private void PlayWholeBody(string clip)
    {
        legClip = clip;
        anim.Play(clip, 0, 0f);
    }

    // Walk to and fro around home; stand a moment at each end, turn at ledges and walls
    private void TickPatrol()
    {
        if (CanReachPlayer() && PlayerDistance() <= detectRange) { Enter(State.Chase); return; }

        if (pauseTimer > 0f)
        {
            pauseTimer -= Time.fixedDeltaTime;
            Walk(0, 0f);
            return;
        }
        bool pastEnd = Mathf.Abs(rb.position.x - home.x) > patrolRange && Mathf.Sign(rb.position.x - home.x) == patrolDir;
        if (pastEnd || !CanWalk(patrolDir, false))
        {
            patrolDir = -patrolDir;
            pauseTimer = patrolPause;
            Walk(0, 0f);
            return;
        }
        Walk(patrolDir, patrolSpeed);
    }

    // Walk at the player; attack in range; give up if they stay unreachable
    private void TickChase()
    {
        bool reachable = CanReachPlayer() && PlayerDistance() <= detectRange * 1.5f;
        unreachableTimer = reachable ? 0f : unreachableTimer + Time.fixedDeltaTime;
        if (unreachableTimer >= giveUpTime) { Enter(State.Patrol); return; }
        if (player == null) return;

        int dir = player.position.x > rb.position.x ? 1 : -1;
        Face(dir);
        Bounds b = body.bounds, p = playerCollider.bounds;
        float gap = dir > 0 ? p.min.x - b.max.x : b.min.x - p.max.x;
        bool level = p.min.y < b.max.y + 0.3f && p.max.y > b.min.y - 0.3f;
        // Shooters hold their spot in range; only melee has to get close and level
        if (projectile != null ? gap <= shootRange : gap <= attackRange && level)
        {
            Walk(0, 0f);
            if (cooldownTimer <= 0f && grounded) Enter(State.Attack);
            return;
        }
        // Still walking in, but close enough that the hit lands as it arrives: start swinging now
        bool canWalkOn = CanWalk(dir, true);
        if (SwingsOnTheMove && canWalkOn && level && cooldownTimer <= 0f && grounded && gap <= attackRange + SwingSpeed * attackHitTime)
        {
            walkingSwing = true;
            swingSpeedNow = SwingSpeed;
            Enter(State.Attack);
            return;
        }
        if (canWalkOn) Walk(dir, chaseSpeed);
        else Walk(0, 0f);
    }

    private bool SwingsOnTheMove => projectile == null && upperLayer >= 0 && swingMoveFraction > 0f;
    private float SwingSpeed => chaseSpeed * swingMoveFraction;

    // The hit lands once, partway through the clip: standing still, or walking on through a swing started on the move
    private void TickAttack()
    {
        if (walkingSwing) WalkThroughSwing();
        else Walk(0, 0f, false);
        if (!hitLanded && stateTimer >= attackHitTime)
        {
            hitLanded = true;
            if (projectile != null) Shoot();
            else Swing();
        }
        if (stateTimer >= attackDuration)
        {
            cooldownTimer = attackCooldown;
            Enter(State.Chase);
        }
    }

    // Committed to the direction it started in; stops short of the player, and slows down once the hit has landed
    private void WalkThroughSwing()
    {
        if (hitLanded) swingSpeedNow = Mathf.MoveTowards(swingSpeedNow, 0f, SwingSpeed / swingStopTime * Time.fixedDeltaTime);
        Bounds b = body.bounds, p = playerCollider.bounds;
        float gap = facing > 0 ? p.min.x - b.max.x : b.min.x - p.max.x;
        bool stop = swingSpeedNow <= 0f || gap <= swingStopGap || !CanWalk(facing, true);
        Walk(stop ? 0 : facing, stop ? 0f : swingSpeedNow);
    }

    // Hits the player if they're in the box ahead of the body
    private void Swing()
    {
        Bounds b = body.bounds;
        var center = new Vector3(b.center.x + facing * (b.extents.x + attackBox.x * 0.5f), b.min.y + attackBox.y * 0.5f, 0f);
        var box = new Bounds(center, new Vector3(attackBox.x, attackBox.y, 10f));
        if (playerCollider != null && playerCollider.enabled && playerHealth != null && box.Intersects(playerCollider.bounds))
            playerHealth.TakeDamage(attackDamage, rb.position);
    }

    // Hurts the player while they touch the body; their i-frames stop it hitting every tick
    private void TouchPlayer()
    {
        if (touchDamage <= 0 || playerCollider == null || !playerCollider.enabled || playerHealth == null) return;
        ColliderDistance2D gap = Physics2D.Distance(body, playerCollider);
        if (gap.isValid && gap.distance <= TouchDistance) playerHealth.TakeDamage(touchDamage, body.bounds.center);
    }

    // Fires straight at where the player is now; a parry can send it back
    private void Shoot()
    {
        if (playerCollider == null) return;
        Vector2 from = (Vector2)body.bounds.center + new Vector2(muzzle.x * facing, muzzle.y);
        var shot = Instantiate(projectile, from, Quaternion.identity);
        shot.SetCaster(transform);
        shot.Fire((Vector2)playerCollider.bounds.center - from);
    }

    // Move along the ground (dir 0 = stand still without sliding); falls normally when there's no ground
    private void Walk(int dir, float speed, bool animate = true)
    {
        if (dir != 0) Face(dir);
        if (grounded)
        {
            rb.gravityScale = 0f;
            rb.linearVelocity = new Vector2(groundNormal.y, -groundNormal.x) * (dir * speed);
        }
        else
        {
            rb.gravityScale = defaultGravity;
            rb.linearVelocity = new Vector2(dir * speed, rb.linearVelocity.y);
        }
        if (!animate) return;
        string clip = dir != 0 ? moveState : idleState;
        // The Attack state stays at 1: anim.speed also drives the swing, whose hit timing is in seconds
        anim.speed = dir == 0 || state == State.Attack ? 1f : state == State.Chase ? chaseAnimSpeed : patrolAnimSpeed;
        if (clip == legClip) return;
        legClip = clip;
        anim.CrossFadeInFixedTime(clip, LegBlendTime, 0);
    }

    private void Face(int dir)
    {
        if (dir == facing) return;
        facing = dir;
        Vector3 s = transform.localScale;
        s.x = Mathf.Abs(s.x) * dir * artFacing;
        transform.localScale = s;
    }

    // How far above the feet the ledge check starts, so a rising slope ahead isn't mistaken for a drop
    private float StepRise => 0.1f + body.bounds.size.x * 0.5f;

    // The ledge rule, and it stops at thorn pits: it could walk in but never climb back out
    private bool CanWalk(int dir, bool chasing)
    {
        return GroundSense.CanStep(body.bounds, dir, 0.3f, groundMask, maxDropHeights, chasing, StepRise) && !HazardAhead(dir);
    }

    private bool HazardAhead(int dir)
    {
        Bounds b = body.bounds;
        float front = b.center.x + dir * b.extents.x;
        var hits = Physics2D.OverlapAreaAll(new Vector2(front, b.min.y + 0.2f), new Vector2(front + dir * HazardLook, b.min.y - HazardDepth));
        foreach (var hit in hits)
            if (hit.GetComponent<DamageZone>() != null) return true;
        return false;
    }

    private RaycastHit2D CastDown(float distance)
    {
        Bounds b = body.bounds;
        var origin = new Vector2(b.center.x, b.min.y);
        return Physics2D.BoxCast(origin, new Vector2(b.size.x * 0.9f, 0.05f), 0f, Vector2.down, distance, groundMask);
    }

    private bool CheckGround()
    {
        RaycastHit2D hit = CastDown(0.1f);
        groundNormal = hit && hit.normal.y >= MinGroundNormalY ? hit.normal : Vector2.up;
        groundGap = hit ? hit.distance : 0f;
        return hit;
    }

    private bool SnapToGround()
    {
        RaycastHit2D hit = CastDown(SnapDistance);
        if (!hit || hit.normal.y < MinGroundNormalY) return false;
        rb.position += Vector2.down * hit.distance;
        groundNormal = hit.normal;
        return true;
    }

    // Can't climb: only chases players who aren't far above, with nothing solid between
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

    private void Tint(Color color)
    {
        foreach (var part in parts) part.color = color;
    }

    private void OnDamaged(int amount, Vector2 pushDir)
    {
        Tint(hitFlash);
        flashTimer = hitFlashTime;
        if (state == State.Patrol) Enter(State.Chase);
        if (!staggers) return;
        Enter(State.Hurt);
        rb.gravityScale = defaultGravity;
        rb.linearVelocity = new Vector2(Mathf.Sign(pushDir.x) * hurtKnockback, hurtKnockback * 0.6f);
    }

    // Stop dead; EnemyDeath handles XP and the evaporate effect
    private void OnDied()
    {
        state = State.Dead;
        Tint(Color.white);
        rb.linearVelocity = Vector2.zero;
        rb.bodyType = RigidbodyType2D.Kinematic;
        body.enabled = false;
    }
}
