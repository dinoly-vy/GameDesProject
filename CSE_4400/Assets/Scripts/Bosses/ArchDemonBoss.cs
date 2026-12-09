using System.Collections;
using UnityEngine;

// First boss, the Arch Demon. Floats, keeps its distance (flies away or teleports across the arena), never staggers,
// and runs scripted combos. Phase 1 "dies" and refills into phase 2; phase 3 starts at half health in phase 2.
// Each combo is a coroutine that reads top to bottom like a list of steps (shoot, wait, teleport, hit...).
// Split over several files (one class): this one = setup, fight loop, phases and death;
// ArchDemonBoss.Basic / .Aerial / .Arc hold one combo each with its settings, .Movement the movement and helpers.
[RequireComponent(typeof(Health), typeof(Rigidbody2D), typeof(Collider2D))]
public partial class ArchDemonBoss : MonoBehaviour, IBossBar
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

    [Header("Teleport")]
    // Seconds to squash into a thin line (and to grow back out)
    [SerializeField] private float teleportTime = 0.16f;
    [SerializeField] private ParticleSystem teleportSparks;

    [Header("Damage")]
    // Body touch damage while flying/teleporting/hovering; off so repositioning onto the player is harmless
    // (the slam, ram/grab and melee bursts deal their own hits either way)
    [SerializeField] private bool touchDamage;
    [SerializeField] private int contactDamage = 1;

    // Touch damage only counts this far inside the collider's edges (the sword still uses the full collider)
    [SerializeField] private float contactInset = 0.1f;

    [Header("Phases and death")]
    [SerializeField] private float phaseChangeTime = 1.4f;
    [SerializeField] private int xpReward = 60;

    // Defeat: hangs stunned in the air, falls (accelerating), and ends up lying on the floor
    [SerializeField] private Sprite defeatedSprite;
    [SerializeField] private float defeatStun = 0.5f;

    // Grey copy of the defeated sprite fades in over the colour one once it has landed
    [SerializeField] private Sprite defeatedGreySprite;

    // The power left behind once it has turned grey: just past the body's feet on the player's side (so the
    // player stands clear of the body while absorbing it), at the knight's chest height
    [SerializeField] private PowerOrb powerOrbPrefab;
    [SerializeField] private float orbForward = 1.1f;
    [SerializeField] private float orbHeight = 0.8f;

    // Said once it lies grey, before its power rises (Evely's AfterBoss1); empty = nothing
    [SerializeField] private Conversation afterDefeat;

    // Look only, fixed in code (2026-11-19: visual details are hardcoded, gameplay values stay in the Inspector):
    // hover bob, the red hit flash, and the defeat (fall gravity, lying tilt in degrees, body centre over the floor,
    // seconds for the grey copy to fade in)
    private const float bobHeight = 0.12f, bobSpeed = 2.2f, hitFlashTime = 0.1f;
    private const float defeatGravity = 30f, lyingAngle = 90f, lyingHeight = 0.45f, greyTime = 1.2f;
    private static readonly Color hitColor = new Color(1f, 0.55f, 0.6f);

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
        if (DemoBuild.On) health.ScaleMax(DemoBuild.BossHealthScale);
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

    // Touching the boss hurts if touchDamage is on (always off during the ram and slam)
    private void FixedUpdate()
    {
        if (!touchDamage || !contactOn || !visible || IsDead || transitioning || playerCollider == null || !playerCollider.enabled) return;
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

        StartCoroutine(Defeated());
    }

    // Stunned for a moment, drops to the floor, falls backward onto its back, turns grey, leaves its power behind
    private IEnumerator Defeated()
    {
        // The animator would overwrite the sprite, so the pose is set by hand from here on
        if (anim != null) anim.enabled = false;
        if (defeatedSprite != null) sr.sprite = defeatedSprite;
        flashTimer = defeatStun;
        Sparks();
        yield return new WaitForSeconds(defeatStun);

        // Fall, tipping over backward on the way down
        float startY = anchor.y, restY = floorY + lyingHeight, speed = 0f;
        float tilt = facing * lyingAngle;
        while (anchor.y > restY)
        {
            speed += defeatGravity * Time.deltaTime;
            anchor.y = Mathf.Max(restY, anchor.y - speed * Time.deltaTime);
            transform.position = anchor;
            float k = startY > restY ? 1f - (anchor.y - restY) / (startY - restY) : 1f;
            transform.rotation = Quaternion.Euler(0f, 0f, tilt * Mathf.SmoothStep(0f, 1f, k));
            yield return null;
        }
        transform.rotation = Quaternion.Euler(0f, 0f, tilt);
        Sparks();

        // Grey copy on top, fading in
        if (defeatedGreySprite != null)
        {
            var grey = new GameObject("Grey").AddComponent<SpriteRenderer>();
            grey.transform.SetParent(transform, false);
            grey.sprite = defeatedGreySprite;
            grey.sortingLayerID = sr.sortingLayerID;
            grey.sortingOrder = sr.sortingOrder + 1;
            grey.sharedMaterial = sr.sharedMaterial;
            for (float t = 0f; t < greyTime; t += Time.deltaTime)
            {
                grey.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, t / greyTime));
                yield return null;
            }
            grey.color = Color.white;
            sr.enabled = false;
        }

        yield return DialogueBox.Play(afterDefeat);

        if (powerOrbPrefab != null)
        {
            int side = PlayerPoint().x >= anchor.x ? 1 : -1;
            float x = Mathf.Clamp(anchor.x + side * orbForward, centerX - halfWidth, centerX + halfWidth);
            Instantiate(powerOrbPrefab, new Vector2(x, floorY + orbHeight), Quaternion.identity);
        }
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
}
