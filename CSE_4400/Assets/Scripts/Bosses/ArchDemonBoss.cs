using System.Collections;
using UnityEngine;

// First boss, the Arch Demon. Floats, keeps its distance (flies away or teleports across the arena), never staggers,
// and runs scripted combos. Phase 1 "dies" and refills into phase 2; phase 3 starts at half health in phase 2.
// Each combo is a coroutine that reads top to bottom like a list of steps (shoot, wait, teleport, hit...).
[RequireComponent(typeof(Health), typeof(Rigidbody2D), typeof(Collider2D))]
public class ArchDemonBoss : MonoBehaviour
{
    [SerializeField] private string displayName = "Arch Demon";

    [Header("Arena (world units)")]
    // Floor surface height and the arena's middle
    [SerializeField] private float floorY = 0f;
    [SerializeField] private float centerX = 0f;

    // Boss centre stays within this distance of the middle, and between these heights over the floor
    [SerializeField] private float halfWidth = 9f;
    [SerializeField] private float minHeight = 1f;
    [SerializeField] private float ceiling = 9f;

    // Resting spots on each side: distance from the middle and height of the boss centre over the floor
    [SerializeField] private float perchX = 7.5f;
    [SerializeField] private float perchHeight = 1.7f;

    [Header("Entrance (BossArenaIntro runs it)")]
    // Seconds the aura swirls with the boss hidden inside before it bursts open
    [SerializeField] private float entranceAuraTime = 1.2f;

    // Pause after the burst before the health bar starts appearing
    [SerializeField] private float entranceSettle = 0.6f;

    [Header("Fight flow")]
    // Seconds hovering between combos, for phases 1, 2, 3
    [SerializeField] private float[] restTime = { 1.4f, 1f, 0.7f };

    // Projectile speed and fire-rate multiplier, for phases 1, 2, 3
    [SerializeField] private float[] tempo = { 1f, 1.1f, 1.25f };

    // How often each combo is picked (relative weights); the same combo never runs twice in a row
    [SerializeField] private float basicWeight = 1f;
    [SerializeField] private float aerialWeight = 0.8f;
    [SerializeField] private float arcWeight = 0.8f;

    [Header("Keeping distance")]
    // Repositions when the player gets this close while it's resting
    [SerializeField] private float tooClose = 4.5f;

    // Chance to teleport across instead of flying
    [SerializeField, Range(0f, 1f)] private float teleportChance = 0.5f;
    [SerializeField] private float flyTime = 1f;

    // How far above the higher end the flight path arcs
    [SerializeField] private float flyArc = 3f;

    [Header("Hover")]
    [SerializeField] private float bobHeight = 0.12f;
    [SerializeField] private float bobSpeed = 2.2f;

    [Header("Teleport")]
    // Seconds to squash into a thin line (and to grow back out)
    [SerializeField] private float teleportTime = 0.16f;
    [SerializeField] private ParticleSystem teleportSparks;

    [Header("Basic combo: 3 aimed bolts, then a melee from behind")]
    [SerializeField] private MagicOrb boltPrefab;

    // Where bolts leave the hand, relative to the boss centre (x flips with facing)
    [SerializeField] private Vector2 castPoint = new Vector2(0.62f, -0.15f);

    // When the orb first sits in the hand in the Cast clip (frame 4), and when the bolt leaves the hand in CastQuick
    [SerializeField] private float castChargeStart = 0.25f;
    [SerializeField] private float quickRelease = 0.19f;

    // First bolt only: seconds he holds the charging orb before throwing (the player's warning; divided by tempo)
    [SerializeField] private float firstBoltWindup = 0.6f;

    // Seconds between bolts (divided by tempo)
    [SerializeField] private float boltInterval = 0.4f;

    // Appears this far behind the player
    [SerializeField] private float behindDistance = 1.7f;

    // Wind-up after appearing (the player's dodge window), the burst, then a pause
    [SerializeField] private float meleeWindup = 0.4f;
    [SerializeField] private SpriteBurst meleeBurst;
    [SerializeField] private float meleeRecover = 0.5f;

    [Header("Aerial combo: 4 homing shots, then a ram across the arena (a hit becomes a grab)")]
    [SerializeField] private BossHomingShot homingPrefab;

    // Boss centre height over the floor while flying (its bottom is just inside a jumping attack's reach)
    [SerializeField] private float airHeight = 5.4f;

    // Back-and-forth flight: how far it swings each way, seconds per full loop, and an up-down wave
    [SerializeField] private float airSweep = 7.5f;
    [SerializeField] private float airSweepPeriod = 5f;
    [SerializeField] private float airWave = 0.45f;

    [SerializeField] private int airShots = 4;

    // Seconds between shots (divided by tempo)
    [SerializeField] private float airShotInterval = 1.1f;

    // Shots launch mostly upward, this much outward (alternating sides)
    [SerializeField] private float airShotOutward = 0.6f;

    // Seconds it winds up in place after the last shot before the ram's teleport (shots still in the air keep going)
    [SerializeField] private float finisherWait = 0.95f;

    // Ram: reappears this far from the middle on the player's side, this high (low enough to hit a standing player)
    [SerializeField] private float ramStartX = 8.6f;
    [SerializeField] private float ramHeight = 1f;

    // Seconds hidden between vanishing and reappearing (the whole teleport is this + 2 x arcTeleportTime)
    [SerializeField] private float ramTeleportGap = 0.1f;

    // Seconds in the aura after reappearing before it rams (the player's chance to react)
    [SerializeField] private float ramDelay = 0.2f;

    // Ram speed, the same the whole way across
    [SerializeField] private float ramSpeed = 27f;

    // Hit circle around the boss while ramming (the aura is drawn bigger, so grazing it is safe)
    [SerializeField] private float ramRadius = 0.9f;
    [SerializeField] private int ramDamage = 1;

    // Extra hit if it reappears right on top of the player (the grab then starts there)
    [SerializeField] private int ramArriveDamage = 1;

    // A hit turns into a grab: the player is dragged ahead of the boss this far in front, slammed into the far wall,
    // and on contact the boss blasts a ring of bursts (the same as the aura slam's landing) that knocks them off it
    [SerializeField] private float grabOffset = 1.3f;
    [SerializeField] private int wallSlamDamage = 1;
    [SerializeField] private int explosionDamage = 1;

    // After a grab: seconds before teleporting away (no touch damage meanwhile)
    [SerializeField] private float grabRecover = 0.5f;

    // Hangs low at the far side after the ram: the player's chance to punish
    [SerializeField] private float finisherRecover = 0.8f;

    [Header("Arc combo: 5 rapid teleports along an arch firing bolts, then an aura slam")]
    // Stops on a semicircle around the arena's middle: angles in degrees (90 = straight up), mirrored when starting right
    [SerializeField] private float[] arcAngles = { 150f, 120f, 90f, 60f, 30f };
    [SerializeField] private float arcRadius = 7.5f;

    // Height of the semicircle's centre over the floor
    [SerializeField] private float arcCenterHeight = 1f;

    // Faster teleport for this combo (also used by the ram), and the pause after each bolt before vanishing
    // (0.123 makes a stop 0.473 s, 10% slower than the first 0.43: spaced so the bolts don't bunch up)
    [SerializeField] private float arcTeleportTime = 0.08f;
    [SerializeField] private float arcPause = 0.123f;

    // Then appears this high above the player and charges inside the aura for auraTime before dropping (the dodge window)
    [SerializeField] private float slamHeight = 5.5f;
    [SerializeField] private GameObject auraPrefab;
    [SerializeField] private float auraTime = 0.2f;

    // The drop: starts at slamStartSpeed, accelerates to slamMaxSpeed; the player is hit if within slamRadius on the way down
    [SerializeField] private float slamStartSpeed = 4f;
    [SerializeField] private float slamAcceleration = 70f;
    [SerializeField] private float slamMaxSpeed = 24f;
    [SerializeField] private float slamRadius = 1f;
    [SerializeField] private int slamDamage = 1;

    // On landing, this many melee bursts fire outward in a ring
    [SerializeField] private int slamBursts = 8;
    [SerializeField] private float slamRecover = 0.9f;

    [Header("Damage")]
    [SerializeField] private int contactDamage = 1;

    // Touch damage only counts this far inside the collider's edges (the sword still uses the full collider)
    [SerializeField] private float contactInset = 0.1f;
    [SerializeField] private Color hitColor = new Color(1f, 0.55f, 0.6f);
    [SerializeField] private float hitFlashTime = 0.1f;

    [Header("Phases and death")]
    [SerializeField] private float phaseChangeTime = 1.4f;
    [SerializeField] private int xpReward = 60;
    [SerializeField] private float deathLinger = 1.2f;

    public string DisplayName => displayName;
    public Health Health => health;
    public int Phase { get; private set; } = 1;

    // True once the fight has begun (after the entrance and the health bar filling up)
    public bool FightStarted { get; private set; }
    public bool IsDead { get; private set; }

    private Health health;
    private Animator anim;
    private SpriteRenderer sr;
    private Collider2D body;
    private Transform player;
    private Collider2D playerCollider;
    private Health playerHealth;

    // Where it hovers; the bob is added on top
    private Vector2 anchor;
    private int facing = 1;
    private float squashX = 1f, squashY = 1f;
    private float bobTime, flashTimer, idleTimer;
    private bool visible = true, contactOn = true, transitioning;
    private int lastCombo = -1;
    private GameObject activeAura;

    // Grab: the player is being carried by the ram
    private PlayerController playerController;
    private Rigidbody2D playerBody;
    private SpriteRenderer playerSprite;
    private bool grabbing;
    private int playerSortingOrder;

    // Grabbed player's feet sit this far above the floor; how fast (units/s) they're pulled into place
    private const float GrabFeetHeight = 0.05f;
    private const float GrabCatchUp = 40f;

    private float Tempo => tempo[Mathf.Clamp(Phase - 1, 0, tempo.Length - 1)];
    private float CurrentRest => restTime[Mathf.Clamp(Phase - 1, 0, restTime.Length - 1)];
    private bool PlayerDead => playerHealth != null && playerHealth.IsDead;

    private void Awake()
    {
        health = GetComponent<Health>();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
        body = GetComponent<Collider2D>();
        GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        health.Damaged += OnDamaged;
        health.Died += OnDied;

        var go = GameObject.FindWithTag("Player");
        if (go != null)
        {
            player = go.transform;
            playerCollider = go.GetComponent<Collider2D>();
            playerHealth = go.GetComponent<Health>();
            playerController = go.GetComponent<PlayerController>();
            playerBody = go.GetComponent<Rigidbody2D>();
            playerSprite = go.GetComponent<SpriteRenderer>();
        }
    }

    // Starts hidden; BossArenaIntro calls Entrance() and then StartFight()
    private void Start()
    {
        anchor = transform.position;
        SetVisible(false);
    }

    private void Update()
    {
        // Red flash on hits (no stagger, so this is the only reaction)
        flashTimer -= Time.deltaTime;
        sr.color = flashTimer > 0f ? hitColor : Color.white;

        // Back to Idle once a one-shot clip has finished
        if (idleTimer > 0f && (idleTimer -= Time.deltaTime) <= 0f) Play("Idle");
    }

    // Facing and the teleport squash both live in the scale
    private void LateUpdate()
    {
        transform.localScale = new Vector3(facing * squashX, squashY, 1f);
    }

    // Touching the boss hurts (switched off during the teleport-explosion)
    private void FixedUpdate()
    {
        if (!contactOn || !visible || IsDead || transitioning || playerCollider == null || !playerCollider.enabled) return;
        Bounds touch = body.bounds;
        touch.Expand(new Vector3(-2f * contactInset, -2f * contactInset, 0f));
        if (!touch.Intersects(playerCollider.bounds)) return;
        if (playerHealth != null) playerHealth.TakeDamage(contactDamage, transform.position);
    }

    // ---------- Fight flow ----------

    // Appear on the far side hidden inside the aura, then burst out of it like the end of the aura slam
    public Coroutine Entrance() => StartCoroutine(EntranceRoutine());

    private IEnumerator EntranceRoutine()
    {
        anchor = Perch(SideAwayFromPlayer());
        transform.position = anchor;
        FacePlayer();
        if (auraPrefab != null) activeAura = Instantiate(auraPrefab, transform.position, Quaternion.identity, transform);
        yield return Hold(entranceAuraTime);

        ClearAura();
        SetVisible(true);
        Sparks();
        RingBurst();
        PlayOnce("CastRecover", 0.44f);
        yield return Hold(entranceSettle);
    }

    public void StartFight()
    {
        if (FightStarted || IsDead) return;
        FightStarted = true;
        StartCoroutine(Fight());
    }

    // Rest, pick a combo, repeat
    private IEnumerator Fight()
    {
        while (true)
        {
            yield return Rest();
            while (PlayerDead) yield return Hold(0.5f);

            int combo = PickCombo();
            lastCombo = combo;
            if (combo == 0) yield return BasicCombo();
            else if (combo == 1) yield return AerialCombo();
            else yield return ArcCombo();
        }
    }

    // Weighted random pick: 0 = basic, 1 = aerial, 2 = arc; the last combo is left out
    private int PickCombo()
    {
        float[] weights = { basicWeight, aerialWeight, arcWeight };
        if (lastCombo >= 0) weights[lastCombo] = 0f;
        float total = weights[0] + weights[1] + weights[2];
        if (total <= 0f) return 0;
        float roll = Random.value * total;
        for (int i = 0; i < weights.Length; i++)
        {
            if (roll < weights[i]) return i;
            roll -= weights[i];
        }
        return 0;
    }

    // Hover on a side of the arena; move away if the player comes close
    private IEnumerator Rest()
    {
        Play("Idle");
        bool moved = false;
        if (!NearAPerch()) { moved = true; yield return Reposition(); }

        for (float t = 0f; t < CurrentRest; t += Time.deltaTime)
        {
            if (!moved && DistanceToPlayer() < tooClose)
            {
                moved = true;
                yield return Reposition();
            }
            FacePlayer();
            HoverStep();
            yield return null;
        }
    }

    // Fly or teleport to the resting spot on the far side from the player
    private IEnumerator Reposition()
    {
        Vector2 target = Perch(SideAwayFromPlayer());
        if (Random.value < teleportChance) yield return TeleportTo(target);
        else yield return FlyTo(target, flyTime, flyArc);
    }

    // ---------- Combo 1: three aimed bolts, then teleport behind for a melee burst ----------

    private IEnumerator BasicCombo()
    {
        // Wind-up: raise the hand, hold the orb pulsing in it, then throw. Each bolt aims at
        // wherever the player is at the moment it leaves the hand
        Play("Cast");
        yield return Hold(castChargeStart);
        Play("Charge");
        yield return Hold(firstBoltWindup / Tempo);
        Play("CastQuick");
        yield return Hold(quickRelease);
        FireBolt();

        float gap = boltInterval / Tempo;
        for (int i = 1; i < 3; i++)
        {
            yield return Hold(Mathf.Max(0f, gap - quickRelease));
            Play("CastQuick");
            yield return Hold(quickRelease);
            FireBolt();
        }
        PlayOnce("CastRecover", 0.44f);
        yield return Hold(0.25f);

        // Vanish and reappear behind the player
        yield return TeleportOut();
        yield return new WaitForSeconds(0.1f);
        anchor = BehindPlayer();
        transform.position = anchor;
        FacePlayer();
        yield return TeleportIn();

        // Charge in the hand, then blast toward the player
        Play("Charge");
        yield return Hold(meleeWindup);
        SpawnMelee();
        PlayOnce("CastRecover", 0.44f);
        yield return Hold(meleeRecover, false);
    }

    private void FireBolt()
    {
        if (boltPrefab == null) return;
        Vector2 from = CastWorldPoint();
        var bolt = Instantiate(boltPrefab, from, Quaternion.identity);
        bolt.SetCaster(transform);
        bolt.Fire(PlayerPoint() - from, Tempo);
    }

    private void SpawnMelee()
    {
        if (meleeBurst == null) return;
        Vector2 from = CastWorldPoint();
        Vector2 aim = PlayerPoint() - from;
        if (aim.x * facing <= 0f) aim = new Vector2(facing, 0f);
        Instantiate(meleeBurst, from, Quaternion.identity).Aim(aim);
    }

    // ---------- Combo 2: fly over the arena firing homing shots, then teleport onto the player and explode ----------

    private IEnumerator AerialCombo()
    {
        // Back-and-forth path; start where we are and head toward the middle first
        float omega = 2f * Mathf.PI / airSweepPeriod;
        float startOffset = Mathf.Clamp(anchor.x - centerX, -airSweep, airSweep);
        float phase0 = Mathf.Asin(startOffset / airSweep);
        if (startOffset > 0f) phase0 = Mathf.PI - phase0;
        Vector2 SweepPoint(float t) => new Vector2(
            centerX + airSweep * Mathf.Sin(omega * t + phase0),
            floorY + airHeight + airWave * Mathf.Sin(2f * omega * t));

        yield return FlyTo(SweepPoint(0f), 0.6f, 0.6f);

        float interval = airShotInterval / Tempo;
        float time = 0f, nextShot = 0.3f, releaseAt = -1f;
        int fired = 0, side = facing;
        while (fired < airShots)
        {
            time += Time.deltaTime;
            anchor = SweepPoint(time);
            transform.position = anchor;
            FacePlayer();

            // Raise the hand, then let the shot go a moment later
            if (fired < airShots && releaseAt < 0f && time >= nextShot)
            {
                PlayOnce("CastQuick", 0.3f);
                releaseAt = time + quickRelease;
            }
            if (releaseAt >= 0f && time >= releaseAt)
            {
                FireHoming(side);
                side = -side;
                fired++;
                releaseAt = -1f;
                nextShot += interval;
            }
            yield return null;
        }

        // Wind-up: stop in the air, charge the orb in the hand and gather the aura (the ram's tell)
        Play("Charge");
        if (auraPrefab != null) activeAura = Instantiate(auraPrefab, transform.position, Quaternion.identity, transform);
        yield return Hold(finisherWait);

        // Ram: a quick teleport (the aura shrinks away with him) to low on the side of the room the player is nearer,
        // reappearing inside a fresh aura, a short pause, then across to the far side. Jumping over it is the dodge
        int startSide = PlayerPoint().x < centerX ? -1 : 1;
        int dir = -startSide;
        contactOn = false;
        yield return TeleportOut(arcTeleportTime);
        ClearAura();
        yield return new WaitForSeconds(ramTeleportGap);
        anchor = new Vector2(centerX + startSide * ramStartX, floorY + ramHeight);
        transform.position = anchor;
        facing = dir;
        if (auraPrefab != null) activeAura = Instantiate(auraPrefab, transform.position, Quaternion.identity, transform);
        yield return TeleportIn(arcTeleportTime);
        Play("Charge");

        // Reappearing on top of the player is a hit too, and the grab starts right there
        if (HitPlayerInCircle(anchor, ramRadius, ramArriveDamage) && !PlayerDead) StartGrab();
        for (float t = 0f; t < ramDelay; t += Time.deltaTime)
        {
            HoverStep();
            if (grabbing) CarryPlayer(dir);
            yield return null;
        }

        // Grabbed on arrival: the ram's own hit still lands as it sets off
        if (grabbing)
        {
            HurtGrabbed(ramDamage, anchor);
            if (PlayerDead) ReleasePlayer();
        }

        // A hit turns into a grab: the ram then carries the player all the way into the far wall
        float pinX = FindWall(dir) - dir * (playerCollider != null ? playerCollider.bounds.extents.x : 0.3f);
        float endX = centerX + dir * ramStartX;
        while (true)
        {
            float stopX = grabbing ? pinX - dir * grabOffset : endX;
            if (Mathf.Approximately(anchor.x, stopX)) break;
            anchor.x = Mathf.MoveTowards(anchor.x, stopX, ramSpeed * Time.deltaTime);
            transform.position = anchor;
            if (grabbing) CarryPlayer(dir);
            else if (HitPlayerInCircle(anchor, ramRadius, ramDamage) && !PlayerDead) StartGrab();
            yield return null;
        }

        if (grabbing)
        {
            // Wall contact: the slam and the boss's ring blast land together and knock the player back off the wall
            player.position = new Vector2(pinX, floorY + GrabFeetHeight);
            Vector2 wallSide = (Vector2)player.position + new Vector2(dir, 0.5f);
            ClearAura();
            RingBurst(anchor, true);
            Sparks();
            PlayOnce("CastRecover", 0.44f);
            HurtGrabbed(wallSlamDamage, wallSide);
            ReleasePlayer();
            if (!PlayerDead) HurtGrabbed(explosionDamage, wallSide);

            // The blast knocks the player toward the boss, so it leaves before touch damage comes back
            yield return Hold(grabRecover);
            yield return TeleportTo(Perch(SideAwayFromPlayer()));
        }
        else
        {
            ClearAura();
            Sparks();
            PlayOnce("CastRecover", 0.44f);
            yield return Hold(finisherRecover);
        }
        contactOn = true;
    }

    // The ram caught the player: controls and physics off so the boss can carry them,
    // drawn in front of the boss and its aura so they stay visible
    private void StartGrab()
    {
        grabbing = true;
        if (playerController != null)
        {
            // Held in the Hit pose, turned back toward the boss (it carries them ahead of itself)
            playerController.InputLocked = true;
            playerController.Grabbed = true;
            playerController.Face(-facing);
        }
        if (playerSprite != null)
        {
            playerSortingOrder = playerSprite.sortingOrder;
            playerSprite.sortingOrder = sr.sortingOrder + 1;
        }
        if (playerBody != null)
        {
            playerBody.linearVelocity = Vector2.zero;
            playerBody.simulated = false;
        }
    }

    // Keep the grabbed player just ahead of the boss, dragged along the floor (catching up smoothly if it was hit from behind)
    private void CarryPlayer(int dir)
    {
        var target = new Vector2(anchor.x + dir * grabOffset, floorY + GrabFeetHeight);
        player.position = Vector2.MoveTowards(player.position, target, GrabCatchUp * Time.deltaTime);
    }

    private void ReleasePlayer()
    {
        if (!grabbing) return;
        grabbing = false;
        if (playerSprite != null) playerSprite.sortingOrder = playerSortingOrder;
        if (playerBody != null) playerBody.simulated = true;
        if (playerController != null)
        {
            playerController.InputLocked = false;
            playerController.Grabbed = false;
        }
    }

    // Grab hits land even inside the player's invulnerability after the previous hit
    private void HurtGrabbed(int damage, Vector2 from)
    {
        if (playerHealth != null) playerHealth.TakeDamage(damage, from, true);
    }

    // x of the arena wall's face in a direction, at a standing player's height
    private float FindWall(int dir)
    {
        var hit = Physics2D.Raycast(new Vector2(anchor.x, floorY + 0.6f), new Vector2(dir, 0f), 40f, LayerMask.GetMask("Ground"));
        return hit.collider != null ? hit.point.x : centerX + dir * (halfWidth + 1f);
    }

    private void FireHoming(int side)
    {
        if (homingPrefab == null) return;
        var shot = Instantiate(homingPrefab, CastWorldPoint(), Quaternion.identity);
        shot.Launch(new Vector2(side * airShotOutward, 1f), Tempo);
    }

    // ---------- Combo 3: teleport along an arch firing bolts, then slam down in an aura and burst outward ----------

    private IEnumerator ArcCombo()
    {
        // Start on a random side; starting right mirrors the angles (150 becomes 30, and so on)
        bool fromRight = Random.value < 0.5f;
        float gap = arcPause / Tempo;
        foreach (float angle in arcAngles)
        {
            yield return TeleportOut(arcTeleportTime);
            float a = (fromRight ? 180f - angle : angle) * Mathf.Deg2Rad;
            var centre = new Vector2(centerX, floorY + arcCenterHeight);
            anchor = ClampToArena(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * arcRadius);
            transform.position = anchor;
            FacePlayer();
            yield return TeleportIn(arcTeleportTime);

            Play("CastQuick");
            yield return Hold(quickRelease);
            FireBolt();
            yield return Hold(gap);
        }

        // Reappear high above the player, wrapped in the aura
        yield return TeleportOut(arcTeleportTime);
        anchor = ClampToArena(new Vector2(PlayerPoint().x, floorY + slamHeight));
        transform.position = anchor;
        FacePlayer();
        yield return TeleportIn(arcTeleportTime);
        contactOn = false;
        Play("Charge");
        if (auraPrefab != null) activeAura = Instantiate(auraPrefab, transform.position, Quaternion.identity, transform);
        yield return Hold(auraTime, false);

        // Slam straight down (no tracking), hurting the player if it falls through them
        float speed = slamStartSpeed, groundY = floorY + minHeight;
        bool slamHit = false;
        while (anchor.y > groundY)
        {
            speed = Mathf.Min(slamMaxSpeed, speed + slamAcceleration * Time.deltaTime);
            anchor.y = Mathf.Max(groundY, anchor.y - speed * Time.deltaTime);
            transform.position = anchor;
            if (!slamHit) slamHit = HitPlayerInCircle(anchor, slamRadius, slamDamage);
            yield return null;
        }
        ClearAura();
        RingBurst();
        PlayOnce("CastRecover", 0.44f);
        yield return Hold(slamRecover, false);
        contactOn = true;
    }

    // Melee bursts outward in every direction (the aura slam's landing, the entrance, the grab's wall blast)
    private void RingBurst() => RingBurst(anchor, false);

    // harmless = just the visual (the grab deals its own hit)
    private void RingBurst(Vector2 centre, bool harmless)
    {
        if (meleeBurst == null) return;
        for (int i = 0; i < slamBursts; i++)
        {
            float a = i * 2f * Mathf.PI / slamBursts;
            var burst = Instantiate(meleeBurst, centre, Quaternion.identity);
            burst.Aim(new Vector2(Mathf.Cos(a), Mathf.Sin(a)));
            if (harmless) burst.MakeHarmless();
        }
    }

    // One hit on the player if they're within radius of centre; true if it landed
    private bool HitPlayerInCircle(Vector2 centre, float radius, int damage)
    {
        if (playerCollider == null || !playerCollider.enabled || playerHealth == null) return false;
        if (Vector2.Distance(playerCollider.ClosestPoint(centre), centre) > radius) return false;
        return playerHealth.TakeDamage(damage, centre);
    }

    // ---------- Movement ----------

    // Wait in place, bobbing, optionally turning to face the player
    private IEnumerator Hold(float seconds, bool face = true)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (face) FacePlayer();
            HoverStep();
            yield return null;
        }
    }

    // Glide along a curve that arcs up over the arena
    private IEnumerator FlyTo(Vector2 target, float duration, float arc)
    {
        Vector2 start = anchor;
        var control = new Vector2((start.x + target.x) * 0.5f, Mathf.Min(Mathf.Max(start.y, target.y) + arc, floorY + ceiling));
        Play("Idle");
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float e = Mathf.SmoothStep(0f, 1f, t / duration);
            anchor = (1f - e) * (1f - e) * start + 2f * (1f - e) * e * control + e * e * target;
            FacePlayer();
            HoverStep();
            yield return null;
        }
        anchor = target;
    }

    private IEnumerator TeleportTo(Vector2 target)
    {
        yield return TeleportOut();
        yield return new WaitForSeconds(0.15f);
        anchor = target;
        transform.position = anchor;
        FacePlayer();
        yield return TeleportIn();
    }

    // White flash, squash into a thin line, vanish (duration < 0 = teleportTime)
    private IEnumerator TeleportOut(float duration = -1f)
    {
        if (duration < 0f) duration = teleportTime;
        Play("Flash");
        Sparks();
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float e = t / duration;
            squashX = 1f - e;
            squashY = 1f + 0.5f * e;
            HoverStep();
            yield return null;
        }
        squashX = squashY = 1f;
        SetVisible(false);
    }

    // The reverse: a thin white line grows back into the boss, then the sparkles settle (the Hurt clip's last frames)
    private IEnumerator TeleportIn(float duration = -1f)
    {
        if (duration < 0f) duration = teleportTime;
        SetVisible(true);
        Play("Flash");
        Sparks();
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float e = t / duration;
            squashX = e;
            squashY = 1.5f - 0.5f * e;
            HoverStep();
            yield return null;
        }
        squashX = squashY = 1f;
        PlayOnce("Appear", 0.25f);
    }

    private void HoverStep()
    {
        bobTime += Time.deltaTime;
        transform.position = anchor + Vector2.up * (Mathf.Sin(bobTime * bobSpeed) * bobHeight);
    }

    private void Sparks()
    {
        if (teleportSparks != null) Instantiate(teleportSparks, transform.position, Quaternion.identity).Play();
    }

    // ---------- Phases and death ----------

    private void OnDamaged(int amount, Vector2 pushDir)
    {
        flashTimer = hitFlashTime;
        if (Phase == 2 && !transitioning && health.Current <= health.Max / 2f) StartPhase(3);
    }

    private void OnDied()
    {
        if (Phase == 1) StartPhase(2);
        else Die();
    }

    // Drop whatever it was doing and play the phase change
    private void StartPhase(int next)
    {
        StopAllCoroutines();
        CleanUp();
        Phase = next;
        StartCoroutine(PhaseChange(next));
    }

    private IEnumerator PhaseChange(int next)
    {
        transitioning = true;
        UpdateImmune();

        // Phase 2: "defeated" for a moment, reforms in the middle of the arena, refills its health
        if (next == 2)
        {
            yield return TeleportOut();
            yield return new WaitForSeconds(0.5f);
            anchor = new Vector2(centerX, floorY + airHeight - 1f);
            transform.position = anchor;
            yield return TeleportIn();
            health.ResetHealth();
        }

        // Flare a few times (white flash + sparkles) while the bar refills
        for (float t = 0f; t < phaseChangeTime; t += 0.35f)
        {
            Play("Flash");
            yield return Hold(0.1f);
            Play("Appear");
            yield return Hold(0.25f);
        }
        Play("Idle");

        transitioning = false;
        UpdateImmune();
        yield return Fight();
    }

    private void Die()
    {
        IsDead = true;
        StopAllCoroutines();
        CleanUp();
        UpdateImmune();
        body.enabled = false;

        // Clear its projectiles still in the air
        foreach (var shot in BossHomingShot.Active.ToArray()) shot.Pop();
        foreach (var orb in MagicOrb.Active.ToArray())
            if (orb.Caster == transform && !orb.Reflected) orb.Pop();

        if (player != null && player.TryGetComponent(out PlayerExperience experience)) experience.AddXp(xpReward);

        Play("Death");
        Destroy(gameObject, deathLinger);
    }

    // Undo anything an interrupted combo left half-done
    private void CleanUp()
    {
        ReleasePlayer();
        ClearAura();
        squashX = squashY = 1f;
        contactOn = true;
        idleTimer = 0f;
        SetVisible(true);
    }

    private void ClearAura()
    {
        if (activeAura != null) Destroy(activeAura);
        activeAura = null;
    }

    // Hidden = can't be hit and doesn't touch anything
    private void SetVisible(bool on)
    {
        visible = on;
        sr.enabled = on;
        body.enabled = on && !IsDead;
        UpdateImmune();
    }

    private void UpdateImmune()
    {
        health.Immune = !visible || transitioning || IsDead;
    }

    // ---------- Helpers ----------

    private void Play(string clip)
    {
        if (anim != null) anim.Play(clip, 0, 0f);
        idleTimer = 0f;
    }

    // Play a one-shot clip, then return to Idle after its length
    private void PlayOnce(string clip, float length)
    {
        Play(clip);
        idleTimer = length;
    }

    private void FacePlayer()
    {
        if (player == null) return;
        float dx = PlayerPoint().x - transform.position.x;
        if (Mathf.Abs(dx) > 0.05f) facing = dx > 0f ? 1 : -1;
    }

    private Vector2 PlayerPoint()
    {
        if (playerCollider != null) return playerCollider.bounds.center;
        return player != null ? (Vector2)player.position : anchor;
    }

    private float DistanceToPlayer() => Vector2.Distance(PlayerPoint(), transform.position);

    private int SideAwayFromPlayer() => PlayerPoint().x > centerX ? -1 : 1;

    private Vector2 Perch(int side) => new Vector2(centerX + side * perchX, floorY + perchHeight);

    private bool NearAPerch() =>
        Vector2.Distance(anchor, Perch(-1)) < 2f || Vector2.Distance(anchor, Perch(1)) < 2f;

    private Vector2 CastWorldPoint() => (Vector2)transform.position + new Vector2(castPoint.x * facing, castPoint.y);

    // Behind the player (the way they aren't facing); in front instead if a wall is in the way
    private Vector2 BehindPlayer()
    {
        Vector2 p = PlayerPoint();
        int playerFacing = player != null && player.localScale.x < 0f ? -1 : 1;
        float x = p.x - playerFacing * behindDistance;
        if (Mathf.Abs(x - centerX) > halfWidth) x = p.x + playerFacing * behindDistance;
        return ClampToArena(new Vector2(x, p.y + 0.15f));
    }

    private Vector2 ClampToArena(Vector2 p) => new Vector2(
        Mathf.Clamp(p.x, centerX - halfWidth, centerX + halfWidth),
        Mathf.Clamp(p.y, floorY + minHeight, floorY + ceiling));

    // Arena box, perches and flight height in the Scene view when selected
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireCube(new Vector3(centerX, floorY + (minHeight + ceiling) * 0.5f),
            new Vector3(halfWidth * 2f, ceiling - minHeight));
        Gizmos.DrawWireSphere(Perch(-1), 0.3f);
        Gizmos.DrawWireSphere(Perch(1), 0.3f);
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(new Vector3(centerX - airSweep, floorY + airHeight), new Vector3(centerX + airSweep, floorY + airHeight));
    }
}
