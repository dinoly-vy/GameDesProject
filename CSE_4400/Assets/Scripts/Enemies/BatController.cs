using System.Collections.Generic;
using UnityEngine;

// Flying enemy: hovers, chases the player when close, bites on contact.
[RequireComponent(typeof(Rigidbody2D))]
public class BatController : MonoBehaviour
{
    // The modes the bat can be in
    private enum State { Fly, Chase, Attack, Recover, Hurt, Dead }

    [Header("Targeting")]
    // The player to chase and bite
    [SerializeField] private Transform player;

    // Bat's aggro range
    [SerializeField] private float detectRange = 12f;

    // Stop chasing once the bat is this far past the edge of the camera's view
    // (viewport space: 0 = exactly at the edge, 0.1 = 10% of the screen past it)
    [SerializeField] private float offscreenMargin = 0.1f;

    [Header("Movement")]
    // Tick if the sprite is drawn facing left (this pack is)
    [SerializeField] private bool artFacesLeft = true;

    // Speed while chasing
    [SerializeField] private float chaseSpeed = 4f;

    // How quickly the bat turns toward its target (higher = snappier)
    [SerializeField] private float steering = 6f;

    [Header("Wander")]
    // How far the bat drifts from its current spot while idle
    [SerializeField] private float wanderRadius = 1.5f;

    // How long it holds each wander destination before picking a new one
    [SerializeField] private float wanderIntervalMin = 1.5f;
    [SerializeField] private float wanderIntervalMax = 3f;

    // Speed while wandering
    [SerializeField] private float wanderSpeed = 1.2f;

    [Header("Attack")]
    // Bite when the bat's centre is within this distance of the player's collider edge
    [SerializeField] private float attackRange = 0.55f;

    // How long the bite animation locks the bat
    [SerializeField] private float attackDuration = 0.5f;

    // Window (seconds into the bite) when it can hit
    [SerializeField] private float attackHitStart = 0.2f;
    [SerializeField] private float attackHitEnd = 0.35f;

    // Radius of the bite hit check, centred on the bat
    [SerializeField] private float attackRadius = 0.7f;

    // Which layers the bite can hit (the player)
    [SerializeField] private LayerMask targetLayer;

    // Pause after a bite before chasing again
    [SerializeField] private float recoverTime = 0.6f;

    // Damage dealt per bite
    [SerializeField] private int biteDamage = 1;

    [Header("Pathfinding")]
    // How often to recompute the route around obstacles while chasing blind
    [SerializeField] private float pathRecomputeInterval = 0.3f;

    // How close to a waypoint counts as "reached" before moving to the next one
    [SerializeField] private float waypointReachedDistance = 0.4f;

    [Header("Damage")]
    // Push speed when hit
    [SerializeField] private float hurtKnockback = 5f;

    // Seconds stunned after a hit
    [SerializeField] private float hurtDuration = 0.3f;

    // Cached components
    private Rigidbody2D rb;
    private Animator anim;
    private Health health;
    private string currentAnim;
    private Collider2D playerCollider;
    private Camera mainCamera;

    // State
    private State state = State.Fly;
    private float stateTimer;
    private Vector2 homePosition;
    private bool hasHitThisBite;

    // Pathfinding around obstacles when the player isn't in direct line of sight
    private int groundMask;
    private List<Vector2> currentPath;
    private int pathIndex;
    private float pathRecomputeTimer;

    // Wandering while idle
    private Vector2 wanderTarget;
    private float wanderTimer;

    // Grab components, remember where we started, find the player
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        homePosition = rb.position;
        wanderTarget = homePosition;
        groundMask = LayerMask.GetMask("Ground");
        mainCamera = Camera.main;

        // Listen for hits and death
        health = GetComponent<Health>();
        if (health != null)
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }

        if (player == null)
        {
            var go = GameObject.FindWithTag("Player");
            if (go != null) player = go.transform;
        }
        if (player != null) playerCollider = player.GetComponent<Collider2D>();
    }

    // Run the current mode on the physics tick
    private void FixedUpdate()
    {
        stateTimer += Time.fixedDeltaTime;

        switch (state)
        {
            case State.Fly:     TickFly();     break;
            case State.Chase:   TickChase();   break;
            case State.Attack:  TickAttack();  break;
            case State.Recover: TickRecover(); break;
            case State.Hurt: TickHurt(); break;
            case State.Dead: TickDead(); break;
        }

        UpdateAnimation();
    }

    // Centre of the player's body (collider centre), not their feet
    private Vector2 PlayerPoint()
    {
        if (playerCollider != null) return playerCollider.bounds.center;
        return player.position;
    }

    // Distance to the player's body, or a huge number if there is none
    private float PlayerDistance()
    {
        return player == null ? float.MaxValue : Vector2.Distance(rb.position, PlayerPoint());
    }

    // Distance to the nearest edge of the player's collider (0 when touching)
    private float PlayerEdgeDistance()
    {
        if (player == null) return float.MaxValue;
        if (playerCollider == null) return PlayerDistance();
        return Vector2.Distance(rb.position, playerCollider.ClosestPoint(rb.position));
    }

    // True once the bat itself has gone far enough past the edge of the camera's
    // view - adapts to whatever resolution/aspect ratio is running, unlike a fixed world distance
    private bool IsOffScreen()
    {
        if (mainCamera == null) return false;
        Vector3 viewport = mainCamera.WorldToViewportPoint(rb.position);
        return viewport.x < -offscreenMargin || viewport.x > 1f + offscreenMargin ||
               viewport.y < -offscreenMargin || viewport.y > 1f + offscreenMargin;
    }

    // Switch mode and reset the timer. Dropping aggro anchors wandering to
    // wherever the bat gave up, rather than snapping back to its spawn point.
    private void Enter(State next)
    {
        if (next == State.Fly) homePosition = rb.position;
        state = next;
        stateTimer = 0f;
        currentPath = null;
    }

    // Wander a little near the current spot; start chasing if the player comes close
    private void TickFly()
    {
        wanderTimer -= Time.fixedDeltaTime;
        if (wanderTimer <= 0f || Vector2.Distance(rb.position, wanderTarget) < 0.15f)
            PickNewWanderTarget();

        SteerToward(wanderTarget, wanderSpeed);

        if (PlayerDistance() <= detectRange) Enter(State.Chase);
    }

    // Pick a nearby open point to drift toward; retries a few times to dodge walls
    private void PickNewWanderTarget()
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            Vector2 candidate = homePosition + Random.insideUnitCircle * wanderRadius;
            if (!Physics2D.OverlapCircle(candidate, 0.2f, groundMask))
            {
                wanderTarget = candidate;
                wanderTimer = Random.Range(wanderIntervalMin, wanderIntervalMax);
                return;
            }
        }
        wanderTarget = homePosition;
        wanderTimer = Random.Range(wanderIntervalMin, wanderIntervalMax);
    }

    // Fly at the player; bite when close, give up when far. Steers straight at them
    // when there's a clear line of sight, otherwise pathfinds around obstacles.
    private void TickChase()
    {
        if (IsOffScreen()) { Enter(State.Fly); return; }

        // Bite when our body is nearly touching theirs, from any direction
        if (PlayerEdgeDistance() <= attackRange)
        {
            hasHitThisBite = false;
            Enter(State.Attack);
            return;
        }

        Vector2 targetPoint = PlayerPoint();

        if (HasLineOfSight(targetPoint))
        {
            currentPath = null;
            SteerToward(targetPoint, chaseSpeed);
            return;
        }

        if (!TryGetPathWaypoint(targetPoint, out Vector2 waypoint))
        {
            // No way to reach the player around the obstacles - give up the chase
            Enter(State.Fly);
            return;
        }

        SteerToward(waypoint, chaseSpeed);
    }

    // True when nothing on the Ground layer blocks a straight line to the target
    private bool HasLineOfSight(Vector2 target)
    {
        return !Physics2D.Linecast(rb.position, target, groundMask);
    }

    // Follows (and periodically refreshes) an A* route around obstacles.
    // Returns false when the target can't be reached at all.
    private bool TryGetPathWaypoint(Vector2 target, out Vector2 waypoint)
    {
        pathRecomputeTimer -= Time.fixedDeltaTime;
        bool needsPath = currentPath == null || pathIndex >= currentPath.Count || pathRecomputeTimer <= 0f;

        if (needsPath)
        {
            pathRecomputeTimer = pathRecomputeInterval;
            currentPath = PathGrid.FindPath(rb.position, target);
            pathIndex = 0;

            if (currentPath == null)
            {
                waypoint = default;
                return false;
            }
        }

        while (pathIndex < currentPath.Count - 1 &&
               Vector2.Distance(rb.position, currentPath[pathIndex]) <= waypointReachedDistance)
        {
            pathIndex++;
        }

        waypoint = currentPath[pathIndex];
        return true;
    }

    // Hold still, hit during the window, then recover
    private void TickAttack()
    {
        rb.linearVelocity = Vector2.zero;

        if (!hasHitThisBite && stateTimer >= attackHitStart && stateTimer <= attackHitEnd)
            DoBite();

        if (stateTimer >= attackDuration) Enter(State.Recover);
    }

    // Drift back briefly, then chase again
    private void TickRecover()
    {
        if (player != null)
        {
            Vector2 away = (rb.position - PlayerPoint()).normalized;
            SteerToward(rb.position + away, chaseSpeed * 0.6f);
        }

        if (stateTimer >= recoverTime) Enter(State.Chase);
    }

    // Check for the player inside the bite radius (ignoring our own body)
    private void DoBite()
    {
        foreach (var hit in Physics2D.OverlapCircleAll(rb.position, attackRadius, targetLayer))
        {
            if (hit.attachedRigidbody == rb) continue;

            var target = hit.GetComponentInParent<Health>();
            if (target == null || target == health) continue;

            hasHitThisBite = true;
            target.TakeDamage(biteDamage, rb.position);
            return;
        }
    }

    // Hit: get knocked back and stunned briefly
    private void OnDamaged(int amount, Vector2 pushDir)
    {
        Enter(State.Hurt);
        rb.linearVelocity = pushDir * hurtKnockback;
    }

    // Slow down, then go back to chasing
    private void TickHurt()
    {
        rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, Vector2.zero, 5f * Time.fixedDeltaTime);
        if (stateTimer >= hurtDuration) Enter(State.Chase);
    }

    // Dead: stop moving and colliding; EnemyDeath plays the evaporate effect and removes the bat
    private void OnDied()
    {
        Enter(State.Dead);
        rb.linearVelocity = Vector2.zero;
        foreach (var col in GetComponents<Collider2D>()) col.enabled = false;
    }

    // Hold still while evaporating
    private void TickDead()
    {
        rb.linearVelocity = Vector2.zero;
    }

    // Smoothly turn velocity toward a target point at a given speed, and face it.
    // Stops pushing once basically arrived, instead of normalizing a tiny leftover
    // offset up to full speed - that's what caused the rapid facing flicker when settled.
    private void SteerToward(Vector2 target, float speed)
    {
        const float arriveRadius = 0.05f;
        Vector2 offset = target - rb.position;
        Vector2 desired = offset.magnitude > arriveRadius ? offset.normalized * speed : Vector2.zero;
        rb.linearVelocity = Vector2.Lerp(rb.linearVelocity, desired, steering * Time.fixedDeltaTime);

        // Face the direction of travel, accounting for which way the art is drawn.
        // Only re-face on meaningful horizontal movement so it holds still once settled.
        if (Mathf.Abs(rb.linearVelocity.x) > 0.15f)
        {
            float dir = Mathf.Sign(rb.linearVelocity.x) * (artFacesLeft ? -1f : 1f);
            Vector3 s = transform.localScale;
            s.x = Mathf.Abs(s.x) * dir;
            transform.localScale = s;
        }
    }

    // Play the clip for the current mode if it changed
    private void UpdateAnimation()
    {
        if (anim == null) return;

        string next = state switch
        {
            State.Chase   => "Chase",
            State.Attack  => "Attack",
            State.Hurt    => "Hurt",
            State.Dead    => "Die",
            _             => "Fly",
        };

        if (next == currentAnim) return;
        currentAnim = next;
        anim.Play(next, 0, 0f);
    }

    // Show ranges in the Scene view when selected
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, detectRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRadius);
    }
}
