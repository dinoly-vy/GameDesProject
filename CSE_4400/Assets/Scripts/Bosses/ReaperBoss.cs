using System.Collections;
using UnityEngine;

// Second boss, the Crimson Reaper (Xander's scythe wraith, rebuilt). Hovers just above the floor with a scythe floating
// beside it, keeps a middle distance, and after each short rest picks one of four attacks (never the same twice running):
//   Reaping Dash - winds up, flies at the player and swings. A glint on the blade comes a fixed time before the hit:
//                  parry (W + attack) as the swing lands to stagger it for a free punish
//   Crescent     - flings its swing as a flying crescent (a parry reflects it back into the boss)
//   Hellfire     - lights a flame in its hand and lobs fireballs that burst into fire where they land (marked first)
//   Soul Wisps   - thrusts its amulet forward; green wisps curve round, aim for a moment, then strike
//   Scythe Throw - dashes (untouchable) to the nearer wall, leaps and throws the scythe at the player; as it boomerangs
//                  back along the floor it rushes in, channelling, and ends with a parryable soul blast (one hit at most)
// Posture: parries, reflected shots and sword hits wear down a posture meter (the thin bar under its health bar);
// at zero it breaks: bonus damage, then it's helpless and takes extra damage for breakTime.
// Hugging it makes it fade away to a better distance. Below half health it enrages: faster, and every attack gets more.
// Each attack is a coroutine that reads top to bottom like a list of steps, as in ArchDemonBoss.
// Split over a few files (one class): this one = setup, fight loop, fading, enrage, death and helpers;
// ReaperBoss.Parry / .Spells / .Throw hold the attacks, each with its own settings.
[RequireComponent(typeof(Health), typeof(Rigidbody2D), typeof(Collider2D))]
public partial class ReaperBoss : MonoBehaviour, IBossBar, IPostureTarget
{
    [SerializeField] private string displayName = "Crimson Reaper";

    [Header("Parts")]
    // The robed body (art faces left; flipped by its scale) and the floating scythe (posed by this script)
    [SerializeField] private SpriteRenderer body;
    [SerializeField] private Transform scythe;

    [Header("Arena (world units)")]
    // Floor surface (found by a raycast under the boss at the start if left at 0) and how far left/right the boss may go
    [SerializeField] private float floorY;
    [SerializeField] private float arenaLeft = 278f;
    [SerializeField] private float arenaRight = 338.8f;

    // Body centre over the floor
    [SerializeField] private float hoverHeight = 0.95f;

    [Header("Start")]
    // The fight starts when the player comes this close (horizontally)
    [SerializeField] private float wakeDistance = 8.5f;

    // Albert, 2026-11-19: once awake the camera locks (centred between the two) until the boss is beaten; invisible
    // barriers at the screen edges keep the knight on screen and the boss keeps itself inside them
    [SerializeField] private bool lockCamera = true;

    // Said once the camera locks, before the flame flares (Evely's BossEncounter2), and after its death, before the
    // camera lets go (her AfterBoss2); empty = nothing
    [SerializeField] private Conversation beforeFight;
    [SerializeField] private Conversation afterDefeat;

    [Header("Fight flow")]
    // Seconds of rest between attacks, and the speed-up of tells and projectiles, for phase 1 and 2 (enraged)
    [SerializeField] private float[] restTime = { 1.1f, 0.7f };
    [SerializeField] private float[] tempo = { 1f, 1.2f };

    // How often each attack is picked (relative weights)
    [SerializeField] private float dashWeight = 1.2f;
    [SerializeField] private float crescentWeight = 1f;
    [SerializeField] private float fireWeight = 0.9f;
    [SerializeField] private float wispWeight = 0.9f;
    [SerializeField] private float throwWeight = 1f;

    // While resting it drifts to stay between these distances from the player
    [SerializeField] private float preferredMin = 3f;
    [SerializeField] private float preferredMax = 5f;
    [SerializeField] private float driftSpeed = 2f;

    [Header("Fade away (repositioning)")]
    // Hugging it this close for this long makes it fade out and reappear fadeDistance from the player
    [SerializeField] private float crowdDistance = 1.8f;
    [SerializeField] private float crowdTime = 0.6f;
    [SerializeField] private float fadeDistance = 4.6f;
    [SerializeField] private GameObject fadePuff;

    // DASH TRAIL (commented out on Albert's request, 2026-11-19; uncomment this, the block in ReapingDash and FadingGhost.cs)
    // [Header("Dash trail")]
    // [SerializeField] private Color afterImageColor = new Color(0.85f, 0.15f, 0.35f, 0.55f);
    // [SerializeField] private float afterImageInterval = 0.035f;
    // [SerializeField] private float afterImageLife = 0.25f;

    [Header("Hits, enrage and death")]
    // Below half health it flares and fights faster with bigger volleys (untick for a single-phase fight)
    [SerializeField] private bool canEnrage = true;
    [SerializeField] private float enrageTime = 1.2f;
    [SerializeField] private GameObject enrageBurst;
    [SerializeField] private int xpReward = 50;

    // Look only, fixed in code (2026-11-19: visual details are hardcoded, gameplay values stay in the Inspector):
    // hover bob, the scythe's resting pose (grip from the body centre, x = forward; angle -90 = pole up, blade
    // forward), how fast it eases back there and its own float, the fade-away squash time, the red hit flash
    private const float bobHeight = 0.08f, bobSpeed = 2.4f, restAngle = -78f, scytheEase = 10f, scytheFloat = 0.06f;
    private const float fadeTime = 0.18f, hitFlashTime = 0.1f;
    private static readonly Vector2 restGrip = new Vector2(-0.55f, -0.45f);
    private static readonly Color hitColor = new Color(1f, 0.55f, 0.6f);

    public string DisplayName => displayName;
    public Health Health => health;
    public int Phase { get; private set; } = 1;
    public bool FightStarted { get; private set; }
    public bool IsDead { get; private set; }

    // Posture meter (IPostureTarget): 1 = full; while broken the bar shows the recovery
    public bool PostureBroken { get; private set; }
    public float PostureFraction => PostureBroken ? breakProgress : posture;

    private Health health;
    private Collider2D bodyCollider;
    private Animator anim;
    private SpriteRenderer scytheSr;
    private Transform player;
    private Collider2D playerCollider;
    private Health playerHealth;
    private PlayerController playerController;

    // Where it hovers (the bob is added on top), facing (1 = right), body squash for fading
    private Vector2 anchor;
    private int facing = -1;
    private float squashX = 1f, squashY = 1f;
    private float bobTime, flashTimer, crowdTimer;
    private bool enragePending, transitioning;
    private int lastAttack = -1;

    // Scythe pose (grip from body centre, x = forward; angle in degrees, mirrored by facing); free = eases to rest
    private Vector2 grip;
    private float angle;
    private bool scytheFree = true;
    private int scytheBaseOrder;

    private float posture = 1f, breakProgress;

    // Scythe Throw state: loose = flying or lying on the floor (not posed by LateUpdate)
    private bool scytheLoose, scytheReturning, scytheCaught, throwHitLanded;

    // Effects that belong to the attack in progress (removed if it's cut short)
    private GameObject activeGlint, activeDizzy, activeChannel;
    private Coroutine poseRoutine;

    // The camera lock (LockArena)
    private CameraFollow lockedCamera;
    private GameObject[] edgeWalls;

    private float Tempo => tempo[Mathf.Clamp(Phase - 1, 0, tempo.Length - 1)];
    private float CurrentRest => restTime[Mathf.Clamp(Phase - 1, 0, restTime.Length - 1)];
    private float SwingTell => swingTell[Mathf.Clamp(Phase - 1, 0, swingTell.Length - 1)];
    private bool PlayerDead => playerHealth != null && playerHealth.IsDead;
    private bool Enraged => Phase >= 2;

    private void Awake()
    {
        health = GetComponent<Health>();
        if (DemoBuild.On) health.ScaleMax(DemoBuild.BossHealthScale);
        bodyCollider = GetComponent<Collider2D>();
        GetComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        if (body != null) anim = body.GetComponent<Animator>();
        if (scythe != null) scytheSr = scythe.GetComponent<SpriteRenderer>();
        health.Damaged += OnDamaged;
        health.Died += OnDied;

        var go = GameObject.FindWithTag("Player");
        if (go != null)
        {
            player = go.transform;
            playerCollider = go.GetComponent<Collider2D>();
            playerHealth = go.GetComponent<Health>();
            playerController = go.GetComponent<PlayerController>();
        }
    }

    private void Start()
    {
        if (floorY == 0f)
        {
            var hit = Physics2D.Raycast(transform.position, Vector2.down, 20f, LayerMask.GetMask("Ground"));
            floorY = hit.collider != null ? hit.point.y : transform.position.y - hoverHeight;
        }
        anchor = new Vector2(transform.position.x, floorY + hoverHeight);
        transform.position = anchor;
        grip = restGrip;
        angle = restAngle;
        if (scytheSr != null) scytheBaseOrder = scytheSr.sortingOrder;
        FacePlayer();
        StartCoroutine(WaitForPlayer());
    }

    private void Update()
    {
        // Red flash on hits (it only staggers from a parry)
        flashTimer -= Time.deltaTime;
        if (!IsDead) body.color = flashTimer > 0f ? hitColor : Color.white;
    }

    // Facing and squash live in the body's scale (the art faces left); the scythe is posed after everything moved
    private void LateUpdate()
    {
        body.transform.localScale = new Vector3(-facing * squashX, squashY, 1f);
        if (scythe == null || IsDead || scytheLoose) return;

        if (scytheFree)
        {
            float k = 1f - Mathf.Exp(-scytheEase * Time.deltaTime);
            grip = Vector2.Lerp(grip, restGrip, k);
            angle = Mathf.Lerp(angle, restAngle, k);
        }
        float drift = scytheFree ? Mathf.Sin(bobTime * 1.7f + 1f) * scytheFloat : 0f;
        scythe.position = (Vector2)transform.position + new Vector2(grip.x * facing, grip.y + drift);
        scythe.rotation = Quaternion.Euler(0f, 0f, angle * facing);
        scythe.localScale = new Vector3(facing, 1f, 1f);
    }

    // ---------- Fight flow ----------

    // Idle until the player comes close, then the flame flares, the bar fills and the fight starts
    private IEnumerator WaitForPlayer()
    {
        Play("Idle");
        while (player == null || Mathf.Abs(player.position.x - transform.position.x) > wakeDistance)
        {
            FacePlayer();
            HoverStep();
            yield return null;
        }

        if (lockCamera) LockArena();
        yield return DialogueBox.Play(beforeFight);
        Play("Ignite");
        var bar = FindFirstObjectByType<BossHealthBar>();
        Coroutine intro = bar != null ? bar.StartCoroutine(bar.PlayIntro()) : null;
        yield return Hold(igniteTime);
        Play("Flame");
        if (intro != null) yield return intro;
        else yield return Hold(1f);
        Play("Idle");

        FightStarted = true;
        yield return Fight();
    }

    private IEnumerator Fight()
    {
        while (true)
        {
            yield return Rest();
            while (PlayerDead) yield return Hold(0.5f);
            if (enragePending) yield return Enrage();

            int attack = PickAttack();
            lastAttack = attack;
            if (attack == 0)
            {
                // The dash waits for the player to land (Xander's rule); if they stay airborne it throws a crescent instead
                for (float t = 0f; t < 0.5f && !playerController.IsGrounded; t += Time.deltaTime) yield return Hold(0f);
                if (playerController.IsGrounded) yield return ReapingDash();
                else yield return Crescent();
            }
            else if (attack == 1) yield return Crescent();
            else if (attack == 2) yield return Hellfire();
            else if (attack == 3) yield return SoulWisps();
            else yield return ScytheThrow();
        }
    }

    // Weighted random pick: 0 dash, 1 crescent, 2 hellfire, 3 wisps, 4 scythe throw; the last attack is left out
    private int PickAttack()
    {
        float[] weights = { dashWeight, crescentWeight, fireWeight, wispWeight, throwWeight };
        if (lastAttack >= 0) weights[lastAttack] = 0f;
        float total = 0f;
        foreach (float w in weights) total += w;
        float roll = Random.value * total;
        for (int i = 0; i < weights.Length; i++)
        {
            if (roll < weights[i]) return i;
            roll -= weights[i];
        }
        return 0;
    }

    // Drift to a middle distance, facing the player; fade away if the player hugs it
    private IEnumerator Rest()
    {
        Play("Idle");
        crowdTimer = 0f;
        for (float t = 0f; t < CurrentRest; t += Time.deltaTime)
        {
            FacePlayer();
            float dx = PlayerPoint().x - anchor.x;
            float dist = Mathf.Abs(dx);

            crowdTimer = dist < crowdDistance ? crowdTimer + Time.deltaTime : 0f;
            if (crowdTimer >= crowdTime)
            {
                yield return FadeAway();
                crowdTimer = 0f;
            }

            float move = 0f;
            if (dist < preferredMin) move = -Mathf.Sign(dx);
            else if (dist > preferredMax) move = Mathf.Sign(dx);
            anchor.x = ClampX(anchor.x + move * driftSpeed * Time.deltaTime);
            HoverStep();
            yield return null;
        }
    }

    // ---------- Repositioning ----------

    // Fade out (squash + puff), reappear fadeDistance from the player on the roomier side
    private IEnumerator FadeAway()
    {
        transitioning = true;
        UpdateImmune();
        SpawnEffect(fadePuff, transform.position, 1);
        Play("Flash");
        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            float e = t / fadeTime;
            squashX = 1f - e;
            squashY = 1f + 0.4f * e;
            HoverStep();
            yield return null;
        }
        SetVisible(false);
        yield return new WaitForSeconds(0.2f);

        float px = PlayerPoint().x;
        float left = px - fadeDistance, right = px + fadeDistance;
        bool leftFits = left >= arenaLeft, rightFits = right <= arenaRight;
        float x = leftFits && rightFits ? (px - (arenaLeft + arenaRight) * 0.5f > 0f ? left : right)
                : leftFits ? left : rightFits ? right : (px - arenaLeft > arenaRight - px ? arenaLeft : arenaRight);
        anchor.x = ClampX(x);
        transform.position = anchor;
        FacePlayer();

        SetVisible(true);
        SpawnEffect(fadePuff, transform.position, 1);
        for (float t = 0f; t < fadeTime; t += Time.deltaTime)
        {
            float e = t / fadeTime;
            squashX = e;
            squashY = 1.4f - 0.4f * e;
            HoverStep();
            yield return null;
        }
        squashX = squashY = 1f;
        Play("Idle");
        transitioning = false;
        UpdateImmune();
    }

    // ---------- Enrage, hits, death ----------

    private void OnDamaged(int amount, Vector2 pushDir)
    {
        flashTimer = hitFlashTime;
        if (canEnrage && Phase == 1 && health.Current <= health.Max / 2) enragePending = true;
    }

    // Between attacks: flares violet and comes back faster
    private IEnumerator Enrage()
    {
        enragePending = false;
        Phase = 2;
        transitioning = true;
        UpdateImmune();
        SpawnEffect(enrageBurst, transform.position, 1);
        for (float t = 0f; t < enrageTime; t += 0.3f)
        {
            Play("Flash");
            yield return Hold(0.08f);
            Play(t == 0f ? "Ignite" : "Flame");
            yield return Hold(0.22f);
        }
        Play("Idle");
        transitioning = false;
        UpdateImmune();
    }

    private void OnDied()
    {
        if (IsDead) return;
        IsDead = true;
        StopAllCoroutines();
        ClearGlint();
        if (activeDizzy != null) Destroy(activeDizzy);
        if (activeChannel != null) Destroy(activeChannel);
        health.DamageTakenMultiplier = 1f;
        SetVisible(true);
        squashX = squashY = 1f;
        bodyCollider.enabled = false;
        body.color = Color.white;

        // Its attacks still in the air go with it
        foreach (var shot in BossHomingShot.Active.ToArray()) shot.Pop();
        foreach (var ball in ReaperFireball.Active.ToArray()) ball.Fizzle();
        foreach (var orb in MagicOrb.Active.ToArray())
            if (orb.Caster == transform && !orb.Reflected) orb.Pop();

        if (player != null && player.TryGetComponent(out PlayerExperience experience)) experience.AddXp(xpReward);
        StartCoroutine(Defeated());
    }

    // The pack's death: a white flash, the skull shows, the soul drifts up and the robe collapses onto the floor;
    // the scythe clatters down beside it
    private IEnumerator Defeated()
    {
        Play("Death");
        StartCoroutine(DropScythe());

        // Sink so the robe pile (bottom row of the frame) ends on the floor
        float from = anchor.y, to = floorY + 39f / 32f - 0.03f;
        for (float t = 0f; t < 0.6f; t += Time.deltaTime)
        {
            anchor.y = Mathf.Lerp(from, to, t / 0.6f);
            transform.position = anchor;
            yield return null;
        }

        // The camera lets go once the robe has settled
        yield return new WaitForSeconds(1f);
        yield return DialogueBox.Play(afterDefeat);
        UnlockArena();
    }

    // Fix the camera between the player and the boss (inside the cave's own limits), put invisible barriers at the
    // screen edges, and shrink the boss's own limits to the screen
    private void LockArena()
    {
        lockedCamera = FindFirstObjectByType<CameraFollow>();
        if (lockedCamera == null || lockedCamera.Cam == null) return;
        Camera cam = lockedCamera.Cam;
        float halfWidth = cam.orthographicSize * cam.aspect;
        float caveLeft = arenaLeft - 1f, caveRight = arenaRight + 1f;
        float x = (PlayerPoint().x + transform.position.x) * 0.5f;
        x = caveRight - caveLeft > 2f * halfWidth ? Mathf.Clamp(x, caveLeft + halfWidth, caveRight - halfWidth)
            : (caveLeft + caveRight) * 0.5f;
        lockedCamera.LockAt(new Vector2(x, floorY + lockedCamera.Offset.y));

        // The knight stops at the screen edge (Default layer, so no wall latch); the boss stays a body-width inside
        float left = x - halfWidth, right = x + halfWidth;
        edgeWalls = new[] { MakeEdgeWall(left - 0.5f), MakeEdgeWall(right + 0.5f) };
        arenaLeft = Mathf.Max(arenaLeft, left + 0.7f);
        arenaRight = Mathf.Min(arenaRight, right - 0.7f);
    }

    private GameObject MakeEdgeWall(float x)
    {
        var wall = new GameObject("Boss Screen Edge");
        wall.transform.position = new Vector2(x, floorY + 10f);
        wall.AddComponent<BoxCollider2D>().size = new Vector2(1f, 40f);
        return wall;
    }

    private void UnlockArena()
    {
        if (lockedCamera != null) lockedCamera.Unlock();
        if (edgeWalls != null) foreach (var w in edgeWalls) if (w != null) Destroy(w);
        edgeWalls = null;
    }

    private IEnumerator DropScythe()
    {
        if (scythe == null) yield break;
        scytheLoose = true;
        float speed = 0f, spin = Random.Range(200f, 320f) * facing;
        float restY = floorY + 0.12f;
        Vector2 pos = scythe.position;
        float a = scythe.eulerAngles.z;
        while (pos.y > restY)
        {
            speed += 25f * Time.deltaTime;
            pos.y = Mathf.Max(restY, pos.y - speed * Time.deltaTime);
            a += spin * Time.deltaTime;
            scythe.SetPositionAndRotation(pos, Quaternion.Euler(0f, 0f, a));
            yield return null;
        }
        // Lying flat on the floor
        scythe.rotation = Quaternion.Euler(0f, 0f, 0f);
    }

    // ---------- Helpers ----------

    // Wait in place, bobbing, optionally turning to face the player
    private IEnumerator Hold(float seconds, bool face = true)
    {
        if (seconds <= 0f) { yield return null; yield break; }
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (face) FacePlayer();
            HoverStep();
            yield return null;
        }
    }

    // Start easing the scythe to a pose (replaces any pose still easing)
    private void PoseTo(Vector2 toGrip, float toAngle, float seconds)
    {
        StopPose();
        poseRoutine = StartCoroutine(PoseScythe(toGrip, toAngle, seconds));
    }

    private void StopPose()
    {
        if (poseRoutine != null) StopCoroutine(poseRoutine);
        poseRoutine = null;
    }

    // Ease the scythe to a pose over `seconds` (attacks then hold it there)
    private IEnumerator PoseScythe(Vector2 toGrip, float toAngle, float seconds)
    {
        Vector2 g0 = grip;
        float a0 = angle;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            if (scytheFree) yield break;
            float e = Mathf.SmoothStep(0f, 1f, t / seconds);
            grip = Vector2.Lerp(g0, toGrip, e);
            angle = Mathf.Lerp(a0, toAngle, e);
            yield return null;
        }
        if (!scytheFree) { grip = toGrip; angle = toAngle; }
    }

    private void HoverStep(bool bob = true)
    {
        if (bob) bobTime += Time.deltaTime;
        transform.position = anchor + Vector2.up * (Mathf.Sin(bobTime * bobSpeed) * bobHeight);
    }

    private void Play(string clip)
    {
        if (anim != null) anim.Play(clip, 0, 0f);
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

    // The knight's sword damage (parry and break rewards scale with it)
    private int SwordDamage => playerController != null ? playerController.SwordDamage : 1;

    private float ClampX(float x) => Mathf.Clamp(x, arenaLeft, arenaRight);

    // Amulet in world space (follows facing)
    private Vector2 AmuletWorldPoint() => (Vector2)transform.position + new Vector2(amuletPoint.x * facing, amuletPoint.y);

    // Swinging in front of the body draws the scythe over it; resting behind
    private void SetScytheInFront(bool front)
    {
        if (scytheSr != null) scytheSr.sortingOrder = front ? body.sortingOrder + 2 : scytheBaseOrder;
    }

    // A glint rides on a part (the blade, the body) until the attack moves on (only one at a time)
    private void ShowGlint(GameObject prefab, Transform on, Vector2 localPoint)
    {
        ClearGlint();
        activeGlint = SpawnEffect(prefab, on.TransformPoint(localPoint), 1, on);
    }

    private void ClearGlint()
    {
        if (activeGlint != null) Destroy(activeGlint);
        activeGlint = null;
    }

    // Spawn an effect on the boss's sorting layer, in front of it; side < 0 mirrors it
    private GameObject SpawnEffect(GameObject prefab, Vector2 at, int side, Transform parent = null)
    {
        if (prefab == null) return null;
        var fx = Instantiate(prefab, at, Quaternion.identity, parent);
        if (side < 0)
        {
            Vector3 s = fx.transform.localScale;
            fx.transform.localScale = new Vector3(-s.x, s.y, s.z);
        }
        MatchSorting(fx, 4);
        return fx;
    }

    private void MatchSorting(GameObject go, int orderAbove)
    {
        foreach (var r in go.GetComponentsInChildren<SpriteRenderer>())
        {
            r.sortingLayerID = body.sortingLayerID;
            r.sortingOrder = body.sortingOrder + orderAbove;
        }
    }

    // Hidden = can't be hit
    private void SetVisible(bool on)
    {
        body.enabled = on;
        if (scytheSr != null) scytheSr.enabled = on;
        bodyCollider.enabled = on && !IsDead;
        UpdateImmune();
    }

    private void UpdateImmune()
    {
        health.Immune = transitioning || IsDead || !body.enabled;
    }

    // Arena limits, swing box and the wake distance in the Scene view when selected
    private void OnDrawGizmosSelected()
    {
        float y = floorY != 0f ? floorY : transform.position.y - hoverHeight;
        Gizmos.color = Color.magenta;
        Gizmos.DrawLine(new Vector3(arenaLeft, y), new Vector3(arenaRight, y));
        Gizmos.DrawLine(new Vector3(arenaLeft, y), new Vector3(arenaLeft, y + 3f));
        Gizmos.DrawLine(new Vector3(arenaRight, y), new Vector3(arenaRight, y + 3f));
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(transform.position + new Vector3(swingBoxOffset.x * facing, swingBoxOffset.y), swingBoxSize);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, wakeDistance);
    }
}
