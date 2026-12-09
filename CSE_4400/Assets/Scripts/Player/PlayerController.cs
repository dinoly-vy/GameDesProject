using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    // The modes the player can be in
    private enum State { Normal, Dashing, WallLatched, LedgeHang, LedgeClimb, Attacking, Parrying, Healing, Resting, Hurt, Dead }

    // One swing of the combo
    [System.Serializable]
    private struct ComboHit
    {
        // Animator state to play (clip name)
        public string animation;

        // How long the swing locks you in, and the window (seconds in) when it can hit
        public float duration, hitStart, hitEnd;

        // Hitbox relative to the feet, mirrored by facing
        public Vector2 boxOffset, boxSize;

        // Optional second hitbox (leave size at 0 for none)
        public Vector2 extraBoxOffset, extraBoxSize;

        // Damage per enemy hit
        public int damage;

        // Forward push on the ground at the start of the swing (units/s), easing to a stop over lungeTime seconds
        public float lungeSpeed, lungeTime;
    }

    [Header("Movement")]
    // Run speed in units per second
    [SerializeField] private float moveSpeed = 5.6f;

    // Speed multiplier while Shift is held
    [SerializeField] private float sprintMultiplier = 1.3f;

    // Run cycle playback speed while running and while sprinting (1 = the clip's 12 fps)
    [SerializeField] private float runAnimationSpeed = 1.1f;
    [SerializeField] private float sprintAnimationSpeed = 1.3f;

    // Upward velocity applied when jumping
    [SerializeField] private float jumpForce = 14f;

    [Header("Dash")]
    // Speed during a dash
    [SerializeField] private float dashSpeed = 24f;

    // How long a dash lasts
    [SerializeField] private float dashDuration = 0.14f;

    // Seconds before you can dash again
    [SerializeField] private float dashCooldown = 0.45f;

    [Header("Roll")]
    // On the ground the dash is a roll: slower and longer, and gravity stays on so you can roll off ledges
    [SerializeField] private float rollSpeed = 10f;

    // Roll length; the Roll clip is sped up or slowed down to fit it (Elden Ring light/medium roll: 13 frames at 30 fps)
    [SerializeField] private float rollDuration = 13f / 30f;

    // I-frames from the start of the roll (Elden Ring light/medium: 13 frames at 30 fps)
    [SerializeField] private float rollInvulnerableTime = 13f / 30f;

    // Vulnerable gap after the roll before another roll (Elden Ring light/medium: 8 frames at 30 fps)
    [SerializeField] private float rollRecovery = 8f / 30f;

    // Shift released within this many seconds counts as a roll tap; held longer, it's a sprint
    [SerializeField] private float rollTapTime = 0.18f;

    [Header("Double Jump")]
    // Locked in the base kit; absorbing the Arch Demon's power unlocks it (tick it to test without the boss)
    [SerializeField] private bool doubleJumpUnlocked;

    // Air moves allowed per airtime; a double jump or an air dash each spend one
    [SerializeField] private int maxAirJumps = 1;

    // Upward velocity of an air jump
    [SerializeField] private float airJumpForce = 12f;

    [Header("Wall")]
    // How far sideways to look for a wall
    [SerializeField] private float wallCheckDistance = 0.08f;

    // Sideways push when jumping off a wall
    [SerializeField] private float wallJumpHorizontal = 7f;

    // Upward push when jumping off a wall
    [SerializeField] private float wallJumpVertical = 13f;

    // Seconds to ignore horizontal input after a wall jump
    [SerializeField] private float wallJumpInputLock = 0.12f;

    // Seconds after leaving a wall before you can latch again
    [SerializeField] private float wallRelatchDelay = 0.1f;

    // Fraction of hitbox height that must touch the wall to latch
    [Range(0.1f, 1f)]
    [SerializeField] private float wallContactFraction = 0.6f;

    [Header("Ledge")]
    // How far above the hitbox top a ledge can be, as a fraction of hitbox height
    [Range(0.05f, 0.5f)]
    [SerializeField] private float ledgeGrabFraction = 0.25f;

    // Seconds to hang before pulling up
    [SerializeField] private float ledgeHangTime = 0.12f;

    // Seconds the pull-up takes
    [SerializeField] private float ledgeClimbDuration = 0.18f;

    // Seconds after leaving a ledge before you can grab again
    [SerializeField] private float ledgeRegrabDelay = 0.25f;

    [Header("Attack")]
    // The combo, in order: each press during (or just after) a swing chains the next one
    [SerializeField] private ComboHit[] combo =
    {
        // Overhead slash that comes down in front
        new ComboHit
        {
            animation = "Attack", duration = 0.24f, hitStart = 0.06f, hitEnd = 0.18f,
            boxOffset = new Vector2(0.95f, 0.65f), boxSize = new Vector2(1.25f, 1.4f),
            extraBoxOffset = new Vector2(0.1f, 1.28f), extraBoxSize = new Vector2(0.8f, 0.25f),
            damage = 1,
        },
        // Wide sweep from the front around behind
        new ComboHit
        {
            animation = "Attack2", duration = 0.35f, hitStart = 0.11f, hitEnd = 0.24f,
            boxOffset = new Vector2(0.33f, 0.65f), boxSize = new Vector2(2.45f, 1.1f),
            damage = 1,
        },
        // Finisher (groupmate's overhead slash, 4 frames at 14 fps): wind-up, blade overhead, big arc in front, low follow-through
        new ComboHit
        {
            animation = "Attack3", duration = 0.4f, hitStart = 0.15f, hitEnd = 0.28f,
            // The arc in front, from head height down to the ground (frames 3-4: 0.2 to 1.3 u ahead, up to 1.85 u)
            boxOffset = new Vector2(0.75f, 0.92f), boxSize = new Vector2(1.1f, 1.85f),
            damage = 2,
        },
    };

    // First hit when the attack starts while sprinting on the ground; it carries the sprint forward, then the combo goes on from hit 2
    [SerializeField] private ComboHit sprintOpener = new ComboHit
    {
        animation = "SprintAttack", duration = 0.3f, hitStart = 0.06f, hitEnd = 0.2f,
        boxOffset = new Vector2(0.95f, 0.65f), boxSize = new Vector2(1.25f, 1.4f),
        extraBoxOffset = new Vector2(0.1f, 1.28f), extraBoxSize = new Vector2(0.8f, 0.25f),
        damage = 1, lungeSpeed = 7.3f, lungeTime = 0.28f,
    };

    // Seconds after a swing ends that another press still continues the combo
    [SerializeField] private float comboWindow = 0.3f;

    // Speed of every sword swing (ground combo, sprint attack, air slash): swings, hit windows and animations together
    // (the times in `combo` are at speed 1); the parry is not affected
    [SerializeField] private float attackSpeed = 1.5f;

    // After the combo's last hit (real seconds, not sped up): its last frame lingers this long, then no sword swing can
    // start for this long (moving, jumping, rolling, healing and parrying are free again)
    [SerializeField] private float finisherLinger = 0.12f;
    [SerializeField] private float comboRecovery = 0.25f;
    private float comboRecoveryTimer;

    // Which layers the swing can hit
    [SerializeField] private LayerMask enemyLayer;

    [Header("Parry (hold W + attack, ground only)")]
    // Animator state to play for the upswing
    [SerializeField] private string parryAnimation = "Parry";

    // How long the upswing locks you in; the clip is 6 frames at 26 fps
    [SerializeField] private float parryDuration = 0.23f;

    // Window (seconds in) when it deflects orbs and hits enemies: frames 3-4, blade out in front and rising
    [SerializeField] private float parryWindowStart = 0.08f;
    [SerializeField] private float parryWindowEnd = 0.16f;

    // Extra seconds stuck after a parry that deflected nothing
    [SerializeField] private float parryWhiffLock = 0.3f;

    // Seconds after a parry ends (hit or miss) before another can start; presses during it are ignored
    [SerializeField] private float parryCooldown = 0.25f;

    // Deflect and hit area relative to the feet, mirrored by facing (in front, from the ground to above the head)
    [SerializeField] private Vector2 parryBoxOffset = new Vector2(0.85f, 0.95f);
    [SerializeField] private Vector2 parryBoxSize = new Vector2(1.5f, 1.9f);

    // Swing damage as a fraction of sword damage (rounded down, at least 1)
    [Range(0f, 1f)]
    [SerializeField] private float parryDamageFraction = 0.5f;

    // Deflected orbs fly back this many times faster
    [SerializeField] private float reflectSpeedMultiplier = 1.5f;

    [Header("Heal (R, ground only)")]
    // Seconds he stands still gathering light before the heal lands; a hit during them cancels the heal
    [SerializeField] private float healChannelTime = 1f;

    // Seconds the aura takes to spread and fade after the heal lands; control comes back when it's gone (a hit only cuts it short)
    [SerializeField] private float healReleaseTime = 0.35f;

    // Health given back, as a fraction of max health (rounded, at least 1)
    [Range(0f, 1f)]
    [SerializeField] private float healFraction = 0.4f;

    // Heals he starts each stage (and each respawn) with; every heal that lands spends one
    [SerializeField] private int maxHealCharges = 3;

    // The swirl, glow and aura (a child of the player)
    [SerializeField] private HealEffect healEffect;

    [Header("Damage")]
    // Push (sideways, up) when hit
    [SerializeField] private Vector2 hurtKnockback = new Vector2(6f, 8f);

    // Seconds of lost control after a hit
    [SerializeField] private float hurtDuration = 0.25f;

    [Header("Feel")]
    // Seconds after leaving a ledge you can still jump
    [SerializeField] private float coyoteTime = 0.1f;

    // Seconds a jump press is remembered before landing
    [SerializeField] private float jumpBufferTime = 0.1f;

    // Extra gravity while falling
    [SerializeField] private float fallGravityMultiplier = 2f;

    // Extra gravity when Space is released early
    [SerializeField] private float lowJumpGravityMultiplier = 3f;

    [Header("Ground Check")]
    // Which layers count as ground
    [SerializeField] private LayerMask groundLayer;

    // How far below the feet to look for ground
    [SerializeField] private float groundCheckDistance = 0.1f;

    [Header("Slopes")]
    // Steepest ground (degrees) that counts as a walkable slope
    [SerializeField] private float maxSlopeAngle = 50f;

    // After walking over a crest, pull back down onto ground this close below instead of hopping off
    [SerializeField] private float slopeSnapDistance = 0.4f;

    // Cached components
    private Rigidbody2D rb;
    private BoxCollider2D box;
    private Animator anim;
    private Health health;

    // Name of the animation currently playing
    private string currentAnim;

    // Length of the Roll clip at normal speed, to stretch it over rollDuration
    private float rollClipLength;

    // Passing through enemy bodies (from the start of a roll until he's clear of them)
    private bool phasing;
    private readonly Collider2D[] enemyOverlap = new Collider2D[1];

    // Gravity scale from the Rigidbody, so we can restore it after a dash or latch
    private float defaultGravityScale;

    // Surface under the feet; gravity is switched off while standing on a slope so he doesn't slide
    private Vector2 groundNormal = Vector2.up;
    private bool slopeHold;
    private bool groundedLastTick;
    private bool jumpedThisTick;

    // Input this frame
    private float moveInput;
    private bool jumpHeld;
    private bool sprintHeld;
    private bool dashPressed;

    // How long Shift has been held, and whether this press already fired an air dash
    private float shiftHeldTime;
    private bool shiftDashed;
    private bool downHeld;
    private bool upHeld;

    // Looking up/down: hold W or S this long while standing still on the ground, then the camera shifts (CameraFollow)
    [SerializeField] private float lookHoldTime = 0.5f;
    private float lookTimer;
    private int lookDir;

    // 1 = looking up, -1 = looking down, 0 = not looking
    public int LookDirection => CameraCanPan && lookTimer >= lookHoldTime ? lookDir : 0;

    // Set by the camera: false where it doesn't pan (locked on a boss, a fixed arena)
    public bool CameraCanPan { get; set; }

    // How long W has been held, moving or not: a parry needs a fresh press (at most lookHoldTime ago), so W can't be held
    // down in anticipation
    private float upHeldTime;
    private bool FreshUp => upHeld && upHeldTime <= lookHoldTime;
    private bool attackPressed;
    private bool healPressed;

    // Countdown timers (seconds left)
    private float coyoteCounter;
    private float jumpBufferCounter;
    private float dashTimer;
    private float dashCooldownTimer;
    private float rollCooldownTimer;
    private float rollInvulnerableTimer;
    private float wallJumpLockTimer;
    private float wallRelatchTimer;
    private float ledgeTimer;
    private float ledgeRegrabTimer;
    private float attackTimer;
    private float comboWindowTimer;
    private float parryTimer;
    private float parryCooldownTimer;
    private float hurtTimer;

    // Seconds into the current heal, whether its health has been given yet, and whether its effect is still showing
    private float healTimer;
    private bool healApplied;
    private bool healEffectOn;

    // Heals left (the HUD draws one star per charge)
    private int healCharges;
    public int HealCharges => healCharges;
    public int MaxHealCharges => maxHealCharges;

    // Whether the current parry caught an orb (no whiff penalty if so)
    private bool parryDeflected;

    // Which combo hit is swinging (or just finished), and whether the next one is queued
    private int comboIndex;
    private bool comboQueued;

    // Only ground attacks chain; an attack started in the air is a single slash
    private bool comboCanChain;

    // This combo was started while sprinting, so its first hit is the sprint opener
    private bool sprintOpening;

    // The hit swinging now (the sprint opener stands in for hit 1 when sprinting)
    private ComboHit CurrentHit => comboIndex == 0 && sprintOpening ? sprintOpener : combo[comboIndex];

    // Things already hit by the current swing, so one attack hits each target once
    private readonly HashSet<Collider2D> hitThisSwing = new HashSet<Collider2D>();

    // Current mode
    private State state = State.Normal;

    // Direction the player faces: -1 left, +1 right
    private int facing = 1;

    // Direction of the current dash, and whether it's a ground roll rather than an air dash
    private float dashDir;
    private bool rolling;

    // An attack pressed mid-dash, performed as soon as the dash ends
    private bool attackAfterDash;

    // Extra damage on every sword hit, earned by levelling up
    private int damageBonus;

    public void AddDamageBonus(int amount)
    {
        damageBonus += amount;
    }

    // Side the latched wall or ledge is on: -1 left, +1 right
    private int wallDir;

    // Ledge positions: where to hang, and where to end up after climbing
    private Vector2 ledgeHangPos;
    private Vector2 ledgeClimbPos;

    // Air jumps left before landing
    private int airJumpsLeft;

    // Whether the feet are touching ground
    private bool isGrounded;
    public bool IsGrounded => isGrounded;

    // Read by Xander's second boss (BossAttack) to tell whether a scythe swing was parried (W + attack)
    public bool IsParrying => state == State.Parrying;

    // True only during the parry's upswing itself, not the whiff lockout after it: a boss swing landing now is parried
    public bool ParryGuarding => state == State.Parrying && parryTimer <= parryDuration;

    // Seconds since the current parry was pressed (-1 when not parrying); bosses use it for their own parry windows
    public float ParryElapsed => state == State.Parrying ? parryTimer : -1f;

    // Which way he faces: 1 = right, -1 = left
    public int Facing => facing;

    // A boss counted its swing as parried: like a deflected orb, no whiff lockout for this parry
    public void ParryLanded()
    {
        if (state == State.Parrying) ParryCaught();
    }

    // This parry caught something: no whiff lockout, and the success sound plays once
    private void ParryCaught()
    {
        if (!parryDeflected && Sound != null) Sound.PlaySFX(Sound.parrySuccess);
        parryDeflected = true;
    }

    // The scene-spanning sound player (null when a scene is opened without one)
    private static SoundManager Sound => SoundManager.instance;

    // Seconds in the air, so only a real fall (not a one-tick bump) makes a landing sound
    private float airTime;
    private const float landingSoundAirTime = 0.12f;

    // Cutscenes and scene transitions switch the controls off; physics and animation keep running
    public bool InputLocked { get; set; }

    // While locked: walk this way on his own (-1..1; walking in or out of a scene)
    public float ScriptedMove { get; set; }

    // A rest spot can sit him down only when he's standing on the ground in control
    public bool CanRest => state == State.Normal && isGrounded && !InputLocked && !PauseMenu.BlocksInput && !Grabbed;
    public bool IsResting => state == State.Resting;

    // Sit down (called by a RestSpot); any move, jump, roll, attack or heal key stands him back up
    public void Rest()
    {
        if (!CanRest) return;
        state = State.Resting;
        comboWindowTimer = 0f;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    // A rest spot that restores the flask: heal charges back to full
    public void RefillHealCharges() => healCharges = maxHealCharges;
    public void SetHealCharges(int count) => healCharges = Mathf.Clamp(count, 0, maxHealCharges);

    // Held by an enemy grab (the Arch Demon's ram): shows the Hit pose the whole time
    public bool Grabbed { get; set; }

    // Double jump once earned stays for the rest of the run, through respawns and scene loads
    private static bool doubleJumpEarned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearEarned() => doubleJumpEarned = false;

    public bool HasDoubleJump => doubleJumpUnlocked || doubleJumpEarned;

    public void UnlockDoubleJump()
    {
        doubleJumpUnlocked = doubleJumpEarned = true;
    }

    // Loading a save that had it: the next scene's player has the double jump
    public static void RestoreDoubleJump() => doubleJumpEarned = true;

    // Rising from a bounce pad: skip the jump-cut gravity until the apex
    private bool launched;

    // Grab component references once
    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        box = GetComponent<BoxCollider2D>();
        anim = GetComponent<Animator>();
        health = GetComponent<Health>();
        defaultGravityScale = rb.gravityScale;

        if (anim != null && anim.runtimeAnimatorController != null)
            foreach (var clip in anim.runtimeAnimatorController.animationClips)
                if (clip.name == "Roll") rollClipLength = clip.length;

        // Listen for hits and death
        if (health != null)
        {
            health.Damaged += OnDamaged;
            health.Died += OnDied;
        }
        airJumpsLeft = maxAirJumps;
        healCharges = maxHealCharges;
    }

    // Read input every frame
    private void Update()
    {
        // Controls off (cutscene, or the pause menu is up): act as if nothing is pressed (a Shift held through it won't roll on release)
        if (InputLocked || PauseMenu.BlocksInput)
        {
            moveInput = InputLocked && !PauseMenu.BlocksInput ? ScriptedMove : 0f;
            jumpHeld = downHeld = upHeld = sprintHeld = false;
            jumpBufferCounter = 0f;
            dashPressed = attackPressed = healPressed = false;
            shiftDashed = true;
            UpdateAnimation();
            return;
        }

        var kb = Keyboard.current;
        if (kb == null) return;

        // A/D to horizontal direction
        moveInput = 0f;
        if (kb.aKey.isPressed) moveInput -= 1f;
        if (kb.dKey.isPressed) moveInput += 1f;

        // Held keys
        jumpHeld = kb.spaceKey.isPressed;
        downHeld = kb.sKey.isPressed;
        upHeld = kb.wKey.isPressed;

        // Start the jump buffer on press, otherwise let it run down
        if (kb.spaceKey.wasPressedThisFrame) jumpBufferCounter = jumpBufferTime;
        else jumpBufferCounter -= Time.deltaTime;

        // Shift: in the air a press dashes straight away; on the ground a quick tap rolls
        // (on release) and holding past rollTapTime sprints instead
        var shift = kb.leftShiftKey;
        if (shift.wasPressedThisFrame)
        {
            shiftHeldTime = 0f;
            shiftDashed = !isGrounded;
            if (shiftDashed) dashPressed = true;
        }
        if (shift.isPressed) shiftHeldTime += Time.deltaTime;
        if (shift.wasReleasedThisFrame && !shiftDashed && shiftHeldTime < rollTapTime) dashPressed = true;
        sprintHeld = shift.isPressed && shiftHeldTime >= rollTapTime;

        // Remember an attack press (J or left mouse) until physics uses it
        if (kb.jKey.wasPressedThisFrame || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame))
            attackPressed = true;

        // Remember a heal press (R) until physics uses it
        if (kb.rKey.wasPressedThisFrame) healPressed = true;

        LockWhileLooking();

        // Face the direction of travel (not while on a wall or ledge)
        if (moveInput != 0f && state == State.Normal) SetFacing((int)Mathf.Sign(moveInput));

        UpdateAnimation();
    }

    // Pick the animation for the current state and play it if it changed
    private void UpdateAnimation()
    {
        if (anim == null) return;

        string next;
        if (Grabbed) next = "Hit";
        else switch (state)
        {
            case State.Dashing:     next = rolling ? "Roll" : "Dash"; break;
            case State.WallLatched: next = "WallSlide";  break;
            case State.LedgeHang:   next = "WallHang";  break;
            case State.LedgeClimb:  next = "WallClimb"; break;
            case State.Attacking: next = CurrentHit.animation; break;
            case State.Parrying: next = parryAnimation; break;
            case State.Healing: next = "Idle"; break;
            case State.Resting: next = "Sit"; break;
            case State.Hurt: next = "Hit"; break;
            case State.Dead: next = "Death"; break;
            default:
                // Normal: airborne picks Jump/Fall by vertical speed, grounded picks Run/Idle
                if (!isGrounded) next = rb.linearVelocity.y > 0.1f ? "Jump" : "Fall";
                else next = moveInput != 0f ? "Run" : "Idle";
                break;
        }

        // Only restart when the animation actually changes
        if (next != currentAnim)
        {
            currentAnim = next;
            anim.Play(next, 0, 0f);
        }
        anim.speed = AnimationSpeed(next);
    }

    // The roll plays at whatever speed makes the clip last exactly rollDuration; the run cycle speeds up with sprinting
    private float AnimationSpeed(string clip)
    {
        if (clip == "Roll" && rollClipLength > 0f) return rollClipLength / rollDuration;
        if (state == State.Attacking && !Grabbed) return attackSpeed;
        if (clip == "Run") return sprintHeld ? sprintAnimationSpeed : runAnimationSpeed;
        return 1f;
    }

    // Run the current mode on the physics tick
    private void FixedUpdate()
    {
        LockWhileLooking();
        upHeldTime = upHeld ? upHeldTime + Time.fixedDeltaTime : 0f;

        // Tick timers
        dashCooldownTimer -= Time.fixedDeltaTime;
        wallJumpLockTimer -= Time.fixedDeltaTime;
        wallRelatchTimer -= Time.fixedDeltaTime;
        ledgeRegrabTimer -= Time.fixedDeltaTime;
        comboWindowTimer -= Time.fixedDeltaTime;
        comboRecoveryTimer -= Time.fixedDeltaTime;
        parryCooldownTimer -= Time.fixedDeltaTime;
        rollCooldownTimer -= Time.fixedDeltaTime;
        rollInvulnerableTimer -= Time.fixedDeltaTime;

        // Roll i-frames last only while still rolling (a bounce pad or death ends them early)
        if (health != null) health.Dodging = state == State.Dashing && rolling && rollInvulnerableTimer > 0f;

        // Enemy bodies turn solid again once the roll is over and he's clear of them (never for a corpse)
        if (phasing && state != State.Dead && !(state == State.Dashing && rolling) && !InsideEnemy()) SetPhasing(false);

        // Knocked out of a heal (hit, death, bounce pad): its effect stops at once
        if (healEffectOn && state != State.Healing)
        {
            healEffectOn = false;
            if (healEffect != null) healEffect.Cancel();
        }

        // Slope gravity is only for standing/running in Normal: any other mode gets normal gravity back
        if (slopeHold && state != State.Normal && state != State.Attacking && state != State.Parrying && state != State.Healing && state != State.Resting)
        {
            rb.gravityScale = defaultGravityScale;
            slopeHold = false;
        }

        // Ground check, refill coyote time and air jumps when grounded
        isGrounded = CheckGrounded();
        // Just ran over a crest (not a jump): stay on the ground instead of hopping off it
        if (!isGrounded && groundedLastTick && !jumpedThisTick && !launched && state == State.Normal)
            isGrounded = SnapToGround();
        groundedLastTick = isGrounded;
        jumpedThisTick = false;

        // Landing sound after a real drop; hanging on a wall or ledge restarts the count
        if (isGrounded)
        {
            if (airTime >= landingSoundAirTime && Sound != null) Sound.PlaySFX(Sound.landing);
            airTime = 0f;
        }
        else if (state == State.WallLatched || state == State.LedgeHang || state == State.LedgeClimb) airTime = 0f;
        else airTime += Time.fixedDeltaTime;

        if (rb.linearVelocity.y <= 0f) launched = false;
        if (isGrounded)
        {
            coyoteCounter = coyoteTime;
            airJumpsLeft = maxAirJumps;
        }
        else coyoteCounter -= Time.fixedDeltaTime;

        // Hand off to whichever mode we're in
        switch (state)
        {
            case State.Normal: TickNormal(); break;
            case State.Dashing: TickDash(); break;
            case State.WallLatched: TickWallLatched(); break;
            case State.LedgeHang: TickLedgeHang(); break;
            case State.LedgeClimb: TickLedgeClimb(); break;
            case State.Attacking: TickAttack(); break;
            case State.Parrying: TickParry(); break;
            case State.Healing: TickHeal(); break;
            case State.Resting: TickRest(); break;
            case State.Hurt: TickHurt(); break;
            case State.Dead: TickDead(); break;
        }

        TickLook();

        // Consume one-shot presses either way
        dashPressed = false;
        attackPressed = false;
        healPressed = false;
    }

    // While the camera is panned he can't do anything: no moving, jumping, rolling, attacking, parrying or healing
    private void LockWhileLooking()
    {
        if (LookDirection == 0) return;
        moveInput = 0f;
        jumpBufferCounter = 0f;
        dashPressed = attackPressed = healPressed = sprintHeld = false;
    }

    // Count how long W or S has been held while standing (or sitting) still; anything else resets it
    private void TickLook()
    {
        int dir = (upHeld ? 1 : 0) - (downHeld ? 1 : 0);
        bool still = isGrounded && moveInput == 0f && (state == State.Normal || state == State.Resting);
        if (dir == 0 || dir != lookDir || !still) lookTimer = 0f;
        else lookTimer += Time.fixedDeltaTime;
        lookDir = dir;
    }

    // Normal running and jumping
    private void TickNormal()
    {
        // Normal gravity unless the slope hold below switches it off again this tick
        if (slopeHold)
        {
            rb.gravityScale = defaultGravityScale;
            slopeHold = false;
        }

        // Dash takes priority over everything; in the air it costs your one air move
        if (dashPressed && dashCooldownTimer <= 0f && (isGrounded ? rollCooldownTimer <= 0f : airJumpsLeft > 0))
        {
            StartDash();
            return;
        }

        // Heal: standing on the ground with health missing and a charge left
        if (healPressed && isGrounded && healCharges > 0 && health != null && health.Current < health.Max)
        {
            StartHeal();
            return;
        }

        // Attack: W held on the ground parries; otherwise continue the combo inside its window, or start fresh
        if (attackPressed)
        {
            if (FreshUp && isGrounded)
            {
                // Still cooling down from the last parry: the press does nothing
                if (parryCooldownTimer <= 0f) StartParry();
                return;
            }
            // Still recovering from a full combo: the press does nothing
            if (comboRecoveryTimer <= 0f)
            {
                bool continues = comboWindowTimer > 0f && comboCanChain && isGrounded && comboIndex < combo.Length - 1;
                StartAttack(continues ? comboIndex + 1 : 0);
                return;
            }
        }

        // Grab a ledge if airborne and one is in range
        if (!isGrounded && ledgeRegrabTimer <= 0f && TryGrabLedge())
            return;

        // Latch if airborne and pushing into a wall
        if (!isGrounded && wallRelatchTimer <= 0f && moveInput != 0f)
        {
            int dir = (int)Mathf.Sign(moveInput);
            if (IsTouchingWall(dir))
            {
                EnterWallLatch(dir);
                return;
            }
        }

        // Horizontal speed (ignored briefly after a wall jump), faster if sprinting
        float speed = moveSpeed * (sprintHeld ? sprintMultiplier : 1f);
        if (wallJumpLockTimer <= 0f)
            rb.linearVelocity = new Vector2(moveInput * speed, rb.linearVelocity.y);

        // Jump from the ground (or coyote time), else spend an air jump (once the double jump is unlocked)
        if (jumpBufferCounter > 0f)
        {
            if (coyoteCounter > 0f)
            {
                DoJump(jumpForce);
            }
            else if (airJumpsLeft > 0 && HasDoubleJump)
            {
                airJumpsLeft--;
                DoJump(airJumpForce);
            }
        }

        // On a slope: run along its surface, and stand still without sliding (gravity off until the next tick)
        if (isGrounded && !jumpedThisTick && !launched && OnSlope())
        {
            Vector2 along = new Vector2(groundNormal.y, -groundNormal.x);
            rb.linearVelocity = along * (moveInput * speed);
            rb.gravityScale = 0f;
            slopeHold = true;
            return;
        }

        // Falling: extra gravity for a snappier arc
        if (rb.linearVelocity.y < 0f)
        {
            rb.linearVelocity += Vector2.up * Physics2D.gravity.y * rb.gravityScale * (fallGravityMultiplier - 1f) * Time.fixedDeltaTime;
        }
        // Rising but Space released: extra gravity to cut the jump short (not during a bounce-pad launch)
        else if (rb.linearVelocity.y > 0f && !jumpHeld && !launched)
        {
            rb.linearVelocity += Vector2.up * Physics2D.gravity.y * rb.gravityScale * (lowJumpGravityMultiplier - 1f) * Time.fixedDeltaTime;
        }
    }

    // Fling the player upward (bounce pads); the full height happens even without holding Space
    public void Launch(float upSpeed)
    {
        if (state == State.Dead) return;
        if (Sound != null) Sound.PlaySFX(Sound.jumpSound);
        if (state != State.Normal && state != State.Attacking) ResetPhysicsState();
        state = State.Normal;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, upSpeed);
        launched = true;
        airJumpsLeft = maxAirJumps;
    }

    // Set upward velocity and consume the jump inputs
    private void DoJump(float force)
    {
        if (Sound != null) Sound.PlaySFX(Sound.jumpSound);
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, force);
        jumpBufferCounter = 0f;
        coyoteCounter = 0f;
        jumpedThisTick = true;
    }

    // Enter dash mode: a roll on the ground, a fixed-speed gravity-free dash in the air
    private void StartDash()
    {
        if (Sound != null) Sound.PlaySFX(Sound.rolling);
        state = State.Dashing;
        rolling = isGrounded;
        if (!isGrounded) airJumpsLeft--;
        dashDir = moveInput != 0f ? Mathf.Sign(moveInput) : facing;
        SetFacing((int)dashDir);
        dashTimer = rolling ? rollDuration : dashDuration;
        dashCooldownTimer = dashCooldown;
        if (rolling)
        {
            // A roll can't be chained: the next one waits out the roll plus its vulnerable recovery
            rollCooldownTimer = rollDuration + rollRecovery;
            rollInvulnerableTimer = rollInvulnerableTime;
            if (health != null) health.Dodging = true;
            SetPhasing(true);
        }
        if (!rolling) rb.gravityScale = 0f;
        rb.linearVelocity = rolling ? new Vector2(dashDir * rollSpeed, rb.linearVelocity.y) : new Vector2(dashDir * dashSpeed, 0f);
        attackAfterDash = false;
    }

    // Rolling passes through enemy bodies: the player's collider ignores the enemy layer
    private void SetPhasing(bool on)
    {
        phasing = on;
        box.excludeLayers = on ? enemyLayer : (LayerMask)0;
    }

    // Still overlapping a solid enemy body (a roll can end inside one; physics would shove him out if it turned solid)
    private bool InsideEnemy()
    {
        var solidEnemies = new ContactFilter2D { useLayerMask = true, layerMask = enemyLayer, useTriggers = false };
        Bounds b = box.bounds;
        return Physics2D.OverlapBox(b.center, b.size, 0f, solidEnemies, enemyOverlap) > 0;
    }

    // Hold roll/dash speed until the timer runs out, then return to Normal
    // (or straight into an attack pressed during the dash)
    private void TickDash()
    {
        dashTimer -= Time.fixedDeltaTime;
        rb.linearVelocity = rolling ? new Vector2(dashDir * rollSpeed, rb.linearVelocity.y) : new Vector2(dashDir * dashSpeed, 0f);
        if (attackPressed) attackAfterDash = true;

        if (dashTimer > 0f) return;

        rb.gravityScale = defaultGravityScale;
        if (health != null) health.Dodging = false;
        // Back down to running speed, or the dash speed carries into an air attack (which keeps momentum)
        float runSpeed = moveSpeed * (sprintHeld ? sprintMultiplier : 1f);
        rb.linearVelocity = new Vector2(dashDir * Mathf.Min(Mathf.Abs(rb.linearVelocity.x), runSpeed), rb.linearVelocity.y);
        state = State.Normal;

        if (attackAfterDash)
        {
            attackAfterDash = false;
            if (comboRecoveryTimer <= 0f) StartAttack(0);
        }
    }

    // Enter wall latch: freeze in place, refill air jumps; face away from the wall (the slide art has his back to it)
    private void EnterWallLatch(int dir)
    {
        state = State.WallLatched;
        wallDir = dir;
        SetFacing(-dir);
        rb.gravityScale = 0f;
        rb.linearVelocity = Vector2.zero;
        airJumpsLeft = maxAirJumps;
    }

    // Stay frozen; jump off, or drop if input stops
    private void TickWallLatched()
    {
        rb.linearVelocity = Vector2.zero;

        // If the wall's top is in grab range, switch to a ledge grab
        if (ledgeRegrabTimer <= 0f && TryGrabLedge())
            return;

        bool holdingToward = moveInput != 0f && (int)Mathf.Sign(moveInput) == wallDir;

        // Wall jump: pop away and up, lock input briefly
        if (jumpBufferCounter > 0f)
        {
            jumpBufferCounter = 0f;
            ExitWallLatch();
            if (Sound != null) Sound.PlaySFX(Sound.jumpSound);
            rb.linearVelocity = new Vector2(-wallDir * wallJumpHorizontal, wallJumpVertical);
            wallJumpLockTimer = wallJumpInputLock;
            SetFacing(-wallDir);
            return;
        }

        // Let go if not holding toward the wall, pressing S, landed, or wall ended
        if (!holdingToward || downHeld || isGrounded || !IsTouchingWall(wallDir))
        {
            ExitWallLatch();
        }
    }

    // Leave wall latch: restore gravity, block instant re-latch
    private void ExitWallLatch()
    {
        state = State.Normal;
        rb.gravityScale = defaultGravityScale;
        wallRelatchTimer = wallRelatchDelay;
    }

    // Look for a ledge on either side; if found, snap onto it and start hanging/climbing
    private bool TryGrabLedge()
    {
        Bounds b = box.bounds;
        float reach = b.extents.x + wallCheckDistance + 0.05f;
        float tol = b.size.y * ledgeGrabFraction;
        const float skin = 0.03f;

        float topY = b.max.y;
        float clearY = topY + tol + skin;      // must be open air at this height
        float floorY = b.min.y + 0.1f;         // ledges below this are just ground

        // Try the facing direction first, then the other
        foreach (int dir in new[] { facing, -facing })
        {
            // Skip if pushing away from this side
            if (moveInput != 0f && (int)Mathf.Sign(moveInput) != dir) continue;

            // Must be clear above the grab height
            if (Physics2D.Raycast(new Vector2(b.center.x, clearY), Vector2.right * dir, reach, groundLayer)) continue;

            // Scan down the side of the body for the highest wall point
            RaycastHit2D wallHit = default;
            const int samples = 8;
            for (int i = 0; i < samples; i++)
            {
                float y = Mathf.Lerp(clearY - skin * 2f, floorY, i / (float)(samples - 1));
                wallHit = Physics2D.Raycast(new Vector2(b.center.x, y), Vector2.right * dir, reach, groundLayer);
                if (wallHit) break;
            }
            if (!wallHit) continue;

            // Cast down just past the wall face to find the exact ledge top
            Vector2 downOrigin = new Vector2(wallHit.point.x + dir * 0.05f, clearY);
            RaycastHit2D downHit = Physics2D.Raycast(downOrigin, Vector2.down, clearY - floorY, groundLayer);
            if (!downHit) continue;

            // Ledge may be any amount below the hitbox top, or up to tol above it
            float ledgeTop = downHit.point.y;
            if (ledgeTop > topY + tol) continue;

            // Flush hang spot; never snap downward (ledge below head = climb from here)
            Vector2 offset = (Vector2)transform.position - (Vector2)b.center;
            float hangY = Mathf.Max(ledgeTop - b.extents.y, b.center.y);
            bool snapped = hangY > b.center.y;
            ledgeHangPos  = new Vector2(wallHit.point.x - dir * (b.extents.x + 0.01f), hangY) + offset;
            ledgeClimbPos = new Vector2(wallHit.point.x + dir * (b.extents.x + 0.02f), ledgeTop + b.extents.y + 0.02f) + offset;

            // Enter hang mode (no hang time if we didn't get pulled up)
            state = State.LedgeHang;
            if (Sound != null) Sound.PlaySFX(Sound.mantling_ledge);
            wallDir = dir;
            SetFacing(dir);
            ledgeTimer = snapped ? ledgeHangTime : 0f;
            rb.gravityScale = 0f;
            rb.linearVelocity = Vector2.zero;
            rb.position = ledgeHangPos;
            airJumpsLeft = maxAirJumps;
            return true;
        }
        return false;
    }

    // Hang frozen; drop, jump off, or start climbing when the timer runs out
    private void TickLedgeHang()
    {
        rb.linearVelocity = Vector2.zero;
        rb.position = ledgeHangPos;

        // Drop: S, or pushing away from the ledge
        if (downHeld || (moveInput != 0f && (int)Mathf.Sign(moveInput) == -wallDir))
        {
            LeaveLedge();
            wallRelatchTimer = wallRelatchDelay;
            return;
        }

        // Jump straight up off the ledge instead of climbing
        if (jumpBufferCounter > 0f)
        {
            jumpBufferCounter = 0f;
            LeaveLedge();
            if (Sound != null) Sound.PlaySFX(Sound.jumpSound);
            rb.linearVelocity = new Vector2(0f, jumpForce);
            return;
        }

        // Timer done: start the climb, hand-move the body
        ledgeTimer -= Time.fixedDeltaTime;
        if (ledgeTimer <= 0f)
        {
            state = State.LedgeClimb;
            if (Sound != null) Sound.PlaySFX(Sound.climbing);
            ledgeTimer = 0f;
            rb.bodyType = RigidbodyType2D.Kinematic;
        }
    }

    // Move up, then over, onto the ledge
    private void TickLedgeClimb()
    {
        ledgeTimer += Time.fixedDeltaTime;
        float t = Mathf.Clamp01(ledgeTimer / ledgeClimbDuration);

        // First half of t moves up, second half moves over
        float upT = Mathf.Clamp01(t * 2f);
        float overT = Mathf.Clamp01(t * 2f - 1f);
        Vector2 p = new Vector2(Mathf.Lerp(ledgeHangPos.x, ledgeClimbPos.x, overT),
                                Mathf.Lerp(ledgeHangPos.y, ledgeClimbPos.y, upT));
        rb.MovePosition(p);

        // Done: hand control back to physics
        if (t >= 1f)
        {
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.position = ledgeClimbPos;
            LeaveLedge();
        }
    }

    // Leave any ledge state: restore gravity, block instant re-grab
    private void LeaveLedge()
    {
        state = State.Normal;
        rb.gravityScale = defaultGravityScale;
        rb.linearVelocity = Vector2.zero;
        ledgeRegrabTimer = ledgeRegrabDelay;
    }

    // Start one hit of the combo: face the held direction, start the swing timer (a new combo from a ground sprint opens with the sprint attack)
    private void StartAttack(int index)
    {
        // Each combo hit has its own swing sound
        if (Sound != null) Sound.PlaySFX(index == 0 ? Sound.attack1 : index == 1 ? Sound.attack2 : Sound.attack3);
        if (index == 0) sprintOpening = isGrounded && sprintHeld && moveInput != 0f;
        state = State.Attacking;
        comboIndex = index;
        comboQueued = false;
        if (index == 0) comboCanChain = isGrounded;
        attackTimer = 0f;
        hitThisSwing.Clear();
        if (moveInput != 0f) SetFacing((int)Mathf.Sign(moveInput));
        if (isGrounded) rb.linearVelocity = new Vector2(LungeVelocity(CurrentHit), rb.linearVelocity.y);
    }

    // Ground speed during a swing: the hit's lunge easing from lungeSpeed to 0 over lungeTime (0 for hits without one)
    private float LungeVelocity(ComboHit hit)
    {
        if (hit.lungeSpeed <= 0f || hit.lungeTime <= 0f) return 0f;
        float left = Mathf.Clamp01(1f - attackTimer / attackSpeed / hit.lungeTime);
        return facing * hit.lungeSpeed * left * left;
    }

    // Lunge (or hold still) on the ground, hit during the window, then chain the queued hit or return to Normal
    private void TickAttack()
    {
        var hit = CurrentHit;
        attackTimer += Time.fixedDeltaTime * attackSpeed;

        // A press mid-swing queues the next hit
        if (attackPressed && comboCanChain && comboIndex < combo.Length - 1) comboQueued = true;

        // On the ground only the hit's lunge moves you; keep momentum in the air
        if (isGrounded) rb.linearVelocity = new Vector2(LungeVelocity(hit), rb.linearVelocity.y);

        // Hit check during the active frames
        if (attackTimer >= hit.hitStart && attackTimer <= hit.hitEnd)
        {
            HitBox(BoxCenter(hit.boxOffset), hit.boxSize, hit.damage + damageBonus, true);
            if (hit.extraBoxSize != Vector2.zero) HitBox(BoxCenter(hit.extraBoxOffset), hit.extraBoxSize, hit.damage + damageBonus, true);
        }

        // The last hit holds its final frame a moment longer
        bool finisher = comboIndex == combo.Length - 1;
        if (attackTimer < hit.duration + (finisher ? finisherLinger * attackSpeed : 0f)) return;

        if (comboQueued && isGrounded)
        {
            StartAttack(comboIndex + 1);
            return;
        }
        state = State.Normal;
        comboWindowTimer = comboWindow;
        if (finisher) comboRecoveryTimer = comboRecovery;
    }

    // Start the upswing parry: plant the feet, face the held direction, open a fresh swing
    private void StartParry()
    {
        if (Sound != null) Sound.PlaySFX(Sound.parry);
        state = State.Parrying;
        parryTimer = 0f;
        parryDeflected = false;
        comboWindowTimer = 0f;
        hitThisSwing.Clear();
        if (moveInput != 0f) SetFacing((int)Mathf.Sign(moveInput));
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    // Hold still; during the window deflect orbs and hit enemies; a whiff adds a lockout at the end
    private void TickParry()
    {
        parryTimer += Time.fixedDeltaTime;
        if (isGrounded) rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);

        if (parryTimer >= parryWindowStart && parryTimer <= parryWindowEnd)
        {
            Vector2 center = BoxCenter(parryBoxOffset);
            HitBox(center, parryBoxSize, ParryDamage);
            if (DeflectOrbs(center, parryBoxSize)) ParryCaught();
        }

        float end = parryDuration + (parryDeflected ? 0f : parryWhiffLock);
        if (parryTimer >= end)
        {
            state = State.Normal;
            parryCooldownTimer = parryCooldown;
        }
    }

    // Start the heal: plant the feet and start gathering light
    private void StartHeal()
    {
        if (Sound != null) Sound.PlaySFX(Sound.heal);
        state = State.Healing;
        healTimer = 0f;
        healApplied = false;
        healEffectOn = true;
        comboWindowTimer = 0f;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        if (healEffect != null) healEffect.Begin(healChannelTime);
    }

    // Stand still for the channel, give the health as the aura goes out, hand control back once it has faded
    private void TickHeal()
    {
        // A grab (the boss's ram) that didn't hurt still ends it
        if (Grabbed)
        {
            state = State.Normal;
            return;
        }

        healTimer += Time.fixedDeltaTime;

        // No movement at all; on a slope gravity goes off so he doesn't slide (as when standing in Normal)
        if (isGrounded && OnSlope())
        {
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 0f;
            slopeHold = true;
        }
        else
        {
            if (slopeHold)
            {
                rb.gravityScale = defaultGravityScale;
                slopeHold = false;
            }
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }

        // Channel done: the health arrives the moment the aura goes out, and only now is the charge spent
        if (!healApplied && healTimer >= healChannelTime)
        {
            healApplied = true;
            healCharges--;
            health.Heal(HealAmount);
            if (healEffect != null) healEffect.Release(healReleaseTime);
        }

        // Aura gone: back in control
        if (healTimer >= healChannelTime + healReleaseTime)
        {
            healEffectOn = false;
            state = State.Normal;
        }
    }

    // Sitting at a rest spot: hold still; any action key stands him up and acts on this same tick
    private void TickRest()
    {
        bool getUp = Grabbed || !isGrounded || moveInput != 0f || jumpBufferCounter > 0f
                     || dashPressed || attackPressed || healPressed;
        if (getUp)
        {
            state = State.Normal;
            if (!Grabbed) TickNormal();
            return;
        }

        // On a slope gravity goes off so he doesn't slide (as when standing in Normal)
        if (OnSlope())
        {
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 0f;
            slopeHold = true;
        }
        else
        {
            if (slopeHold)
            {
                rb.gravityScale = defaultGravityScale;
                slopeHold = false;
            }
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }
    }

    // Health one heal gives back: a share of max health, never less than 1
    private int HealAmount => Mathf.Max(1, Mathf.RoundToInt(health.Max * healFraction));

    // Send back every flying enemy orb touching the box; true if any were caught
    private bool DeflectOrbs(Vector2 center, Vector2 size)
    {
        bool any = false;
        var box = new Bounds(center, size);
        foreach (var orb in MagicOrb.Active)
        {
            if (!orb.IsFlying || orb.Reflected) continue;
            Vector2 p = orb.transform.position;
            if (((Vector2)box.ClosestPoint(p) - p).sqrMagnitude > orb.Radius * orb.Radius) continue;
            orb.Reflect(SwordDamage, reflectSpeedMultiplier);
            any = true;
        }
        return any;
    }

    // First combo hit's damage plus the level-up bonus (bosses scale their parry rewards by it)
    public int SwordDamage => combo[0].damage + damageBonus;

    // Parry swing damage: a fraction of sword damage, never below 1
    private int ParryDamage => Mathf.Max(1, Mathf.FloorToInt(SwordDamage * parryDamageFraction));

    // Damage everything in one box that this swing hasn't hit yet; sword swings (not the parry) also wear down posture
    private void HitBox(Vector2 center, Vector2 size, int damage, bool sword = false)
    {
        foreach (var col in Physics2D.OverlapBoxAll(center, size, 0f, enemyLayer))
        {
            if (col.attachedRigidbody == rb || hitThisSwing.Contains(col)) continue;
            hitThisSwing.Add(col);

            // Damage it if it has health
            var target = col.GetComponentInParent<Health>();
            if (target != null && target.TakeDamage(damage, transform.position) && sword &&
                target.TryGetComponent(out IPostureTarget posture))
                posture.TakePosture(PostureHit.Sword);
        }
    }

    // World-space center of a hitbox offset, mirrored by facing
    private Vector2 BoxCenter(Vector2 offset)
    {
        return (Vector2)transform.position + new Vector2(offset.x * facing, offset.y);
    }

    // Draw the current combo hit's hitboxes (orange/red) and the parry box (cyan) in the Scene view when selected
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = state == State.Parrying ? Color.cyan : new Color(0f, 1f, 1f, 0.4f);
        Gizmos.DrawWireCube(BoxCenter(parryBoxOffset), parryBoxSize);

        if (combo == null || combo.Length == 0) return;
        int i = Mathf.Clamp(comboIndex, 0, combo.Length - 1);
        var hit = i == 0 && sprintOpening ? sprintOpener : combo[i];
        Gizmos.color = state == State.Attacking ? Color.red : new Color(1f, 0.5f, 0f, 0.5f);
        Gizmos.DrawWireCube(BoxCenter(hit.boxOffset), hit.boxSize);
        if (hit.extraBoxSize != Vector2.zero) Gizmos.DrawWireCube(BoxCenter(hit.extraBoxOffset), hit.extraBoxSize);
    }

    // Hit: leave any mode cleanly, get knocked back, lose control briefly
    private void OnDamaged(int amount, Vector2 pushDir)
    {
        if (Sound != null) Sound.PlaySFX(Sound.takeDamage);
        // A parry cut short by a hit still has to cool down
        if (state == State.Parrying) parryCooldownTimer = parryCooldown;
        ResetPhysicsState();
        state = State.Hurt;
        hurtTimer = 0f;
        comboWindowTimer = 0f;

        // Push away from the attacker (sideways sign from the hit, fixed upward pop)
        float side = pushDir.x != 0f ? Mathf.Sign(pushDir.x) : -facing;
        rb.linearVelocity = new Vector2(side * hurtKnockback.x, hurtKnockback.y);
    }

    // Wait out the knockback, then return to Normal
    private void TickHurt()
    {
        hurtTimer += Time.fixedDeltaTime;
        if (hurtTimer >= hurtDuration) state = State.Normal;
    }

    // Dead: stop and play the death animation; the death screen's Respawn button reloads the level
    // Enemy bodies stop being solid, so a corpse can't be left standing on top of one
    private void OnDied()
    {
        if (Sound != null) Sound.PlaySFX(Sound.death);
        ResetPhysicsState();
        SetPhasing(true);
        state = State.Dead;
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    // Stay put while dead
    private void TickDead()
    {
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    // Undo anything a mode changed on the Rigidbody (gravity off, kinematic)
    private void ResetPhysicsState()
    {
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = defaultGravityScale;
    }

    // Turn to face a direction from outside (-1 left, +1 right), e.g. toward a boss that grabbed the player
    public void Face(int dir) => SetFacing(dir);

    // Flip the sprite to face a direction
    private void SetFacing(int dir)
    {
        facing = dir;
        Vector3 s = transform.localScale;
        s.x = Mathf.Abs(s.x) * dir;
        transform.localScale = s;
    }

    // Cast a thin box just below the feet and see if it hits ground (and remember the surface's slope)
    private bool CheckGrounded()
    {
        RaycastHit2D hit = CastDown(groundCheckDistance);
        groundNormal = hit && hit.normal.y >= MinGroundNormalY ? hit.normal : Vector2.up;
        return hit;
    }

    // Pull down onto ground within slopeSnapDistance (walking over a crest); true if it found some
    private bool SnapToGround()
    {
        RaycastHit2D hit = CastDown(slopeSnapDistance);
        if (!hit || hit.normal.y < MinGroundNormalY) return false;
        rb.position += Vector2.down * hit.distance;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Min(rb.linearVelocity.y, 0f));
        groundNormal = hit.normal;
        return true;
    }

    private RaycastHit2D CastDown(float distance)
    {
        Bounds b = box.bounds;
        Vector2 origin = new Vector2(b.center.x, b.min.y);
        Vector2 size = new Vector2(b.size.x * 0.9f, 0.05f);
        return Physics2D.BoxCast(origin, size, 0f, Vector2.down, distance, groundLayer);
    }

    // Lowest normal.y that still counts as walkable ground
    private float MinGroundNormalY => Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);

    // Standing on ground that isn't flat
    private bool OnSlope() => groundNormal.y < 0.999f;

    // Sample rays down the side of the hitbox; true if enough of them hit a wall
    private bool IsTouchingWall(int dir)
    {
        Bounds b = box.bounds;
        float reach = b.extents.x + wallCheckDistance;
        const int samples = 8;
        int hits = 0;

        // Evenly spaced rays from just above the feet to just below the head
        for (int i = 0; i < samples; i++)
        {
            float y = Mathf.Lerp(b.min.y + 0.02f, b.max.y - 0.02f, i / (float)(samples - 1));
            if (Physics2D.Raycast(new Vector2(b.center.x, y), Vector2.right * dir, reach, groundLayer)) hits++;
        }

        // Need at least the required fraction of rays touching
        return hits >= Mathf.CeilToInt(samples * wallContactFraction);
    }
}