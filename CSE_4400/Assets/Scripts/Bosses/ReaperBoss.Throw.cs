using System.Collections;
using UnityEngine;

// Crimson Reaper, Scythe Throw: wall dash, leap, boomerang scythe, rush and soul blast (see ReaperBoss.cs)
public partial class ReaperBoss
{
    [Header("Scythe Throw + soul blast")]
    // Untouchable dash to the nearer wall (stops this far from the arena edge)
    [SerializeField] private float wallDashSpeed = 28f;
    [SerializeField] private float wallMargin = 1.2f;

    // ...but never more than this far in one go (the cave is 63 units wide; keeps it on screen)
    [SerializeField] private float maxWallDash = 9f;

    // Leap up, throw at the top, drop back to the floor
    [SerializeField] private float leapHeight = 2.4f;
    [SerializeField] private float leapTime = 0.35f;
    [SerializeField] private float fallTime = 0.3f;

    // The scythe flies through where the player was and turns throwOvershoot units past them, measured sideways (2.2 =
    // about half the knight's roll, Albert 2026-11-19), then comes straight back along that height (never lower than
    // throwMinHeight over the floor) to the boss; it spins and hurts on the way out and back
    [SerializeField] private float throwSpeed = 26.25f;
    [SerializeField] private float throwOvershoot = 2.2f;
    [SerializeField] private float throwMinHeight = 0.6f;
    [SerializeField] private float returnSpeed = 22.75f;
    [SerializeField] private float scytheHitRadius = 0.75f;
    [SerializeField] private int scytheDamage = 3;

    // From the scythe's turn: rush at the player (re-aimed every frame) while channelling, stop this far in front once
    // the scythe is back in hand, glint, then blast (parryable); the player takes one hit at most from scythe + blast
    [SerializeField] private float rushSpeed = 32f;
    [SerializeField] private float rushStopGap = 1.4f;
    [SerializeField] private float maxRushTime = 3f;
    [SerializeField] private float[] blastTell = { 0.5f, 0.4f };
    [SerializeField] private Vector2 blastOffset = new Vector2(1.1f, 0f);
    [SerializeField] private float blastRadius = 1.5f;
    [SerializeField] private int blastDamage = 3;
    [SerializeField] private GameObject channelEffect;
    [SerializeField] private GameObject blastEffect;

    // Look only, fixed in code: how fast the thrown scythe spins (degrees per second)
    private const float scytheSpin = 900f;

    // ---------- Scythe Throw: wall dash, leap, throw; the scythe boomerangs back while it rushes in with a soul blast ----------

    private IEnumerator ScytheThrow()
    {
        throwHitLanded = false;

        // Untouchable dash to the nearer wall
        int side = anchor.x - arenaLeft < arenaRight - anchor.x ? -1 : 1;
        float wallX = side < 0 ? arenaLeft + wallMargin : arenaRight - wallMargin;
        wallX = Mathf.Clamp(wallX, anchor.x - maxWallDash, anchor.x + maxWallDash);
        facing = side;
        Play("Fly");
        SetIntangible(true);
        while (Mathf.Abs(anchor.x - wallX) > 0.02f)
        {
            anchor.x = Mathf.MoveTowards(anchor.x, wallX, wallDashSpeed * Time.deltaTime);
            HoverStep();
            yield return null;
        }
        SetIntangible(false);

        // Leap, turning to the player; throw at the top
        FacePlayer();
        Play("Lunge");
        float groundY = floorY + hoverHeight;
        for (float t = 0f; t < leapTime; t += Time.deltaTime)
        {
            float e = t / leapTime;
            anchor.y = groundY + leapHeight * (1f - (1f - e) * (1f - e));
            FacePlayer();
            HoverStep(false);
            yield return null;
        }
        anchor.y = groundY + leapHeight;
        Play("Reach");
        StartCoroutine(FlyScythe(PlayerPoint()));

        // Drop back to the floor (the scythe's return path runs along it)
        for (float t = 0f; t < fallTime; t += Time.deltaTime)
        {
            float e = t / fallTime;
            anchor.y = groundY + leapHeight * (1f - e * e);
            HoverStep(false);
            yield return null;
        }
        anchor.y = groundY;
        Play("Idle");

        // Watch it fly until it turns
        while (scytheLoose && !scytheReturning) yield return Hold(0f);

        // Rush at the player, channelling, re-aimed every frame; stop right in front once the scythe is back in hand
        Play("Fly");
        activeChannel = SpawnEffect(channelEffect, AmuletWorldPoint(), 1, transform);
        for (float t = 0f; t < maxRushTime; t += Time.deltaTime)
        {
            FacePlayer();
            float px = PlayerPoint().x;
            float stopX = ClampX(px - Mathf.Sign(px - anchor.x) * rushStopGap);
            anchor.x = Mathf.MoveTowards(anchor.x, stopX, rushSpeed * Time.deltaTime);
            if (activeChannel != null) activeChannel.transform.position = AmuletWorldPoint();
            HoverStep();
            if (scytheCaught && Mathf.Abs(anchor.x - stopX) < 0.15f) break;
            yield return null;
        }
        if (scytheLoose) yield return CatchScythe();

        // Glint, then the blast (parryable; harmless if the scythe already hit)
        FacePlayer();
        Play("Reach");
        ShowGlint(parryGlint, transform, new Vector2(blastOffset.x * 0.6f * facing, blastOffset.y + 0.2f));
        yield return Hold(blastTell[Mathf.Clamp(Phase - 1, 0, blastTell.Length - 1)], false);
        ClearGlint();
        if (activeChannel != null) Destroy(activeChannel);

        Vector2 centre = (Vector2)transform.position + new Vector2(blastOffset.x * facing, blastOffset.y);
        SpawnEffect(blastEffect, centre, facing);
        var area = new Bounds(centre, Vector3.one * blastRadius * 2f);
        bool inCircle = playerCollider != null &&
                        Vector2.Distance(playerCollider.ClosestPoint(centre), centre) <= blastRadius;
        var result = inCircle ? Strike(area, blastDamage, !throwHitLanded) : StrikeResult.Missed;
        if (result == StrikeResult.Parried)
        {
            yield return Parried();
            yield break;
        }
        yield return Hold(swingRecover, false);
        Play("Idle");
    }

    // The thrown scythe: spins out to where the player was (plus the overshoot), then straight back along that height
    // to wherever the boss is; hurts the player once per throw (shared with the blast)
    private IEnumerator FlyScythe(Vector2 target)
    {
        scytheLoose = true;
        scytheReturning = scytheCaught = false;
        SetScytheInFront(true);

        Vector2 centre = ScytheCentre();
        Vector2 dir = (target - centre).normalized;
        Vector2 turn = target + dir * (throwOvershoot / Mathf.Max(0.2f, Mathf.Abs(dir.x)));
        turn.x = Mathf.Clamp(turn.x, arenaLeft - 0.5f, arenaRight + 0.5f);
        turn.y = Mathf.Max(turn.y, floorY + throwMinHeight);
        int side = dir.x >= 0f ? 1 : -1;
        float spinAngle = scythe.eulerAngles.z;

        while (Vector2.Distance(centre, turn) > 0.01f)
        {
            centre = Vector2.MoveTowards(centre, turn, throwSpeed * Time.deltaTime);
            spinAngle -= side * scytheSpin * Time.deltaTime;
            PlaceScythe(centre, spinAngle, side);
            ScytheHit(centre);
            yield return null;
        }

        scytheReturning = true;
        for (float t = 0f; t < 5f; t += Time.deltaTime)
        {
            float bx = transform.position.x;
            if (Mathf.Abs(centre.x - bx) < 0.4f) break;
            centre.x = Mathf.MoveTowards(centre.x, bx, returnSpeed * Time.deltaTime);
            spinAngle += side * scytheSpin * Time.deltaTime;
            PlaceScythe(centre, spinAngle, side);
            ScytheHit(centre);
            yield return null;
        }
        ReclaimScythe();
        scytheCaught = true;
    }

    // Wait until the flying scythe is back
    private IEnumerator CatchScythe()
    {
        for (float t = 0f; t < 3f && scytheLoose; t += Time.deltaTime) yield return Hold(0f);
        if (scytheLoose) ReclaimScythe();
    }

    private void ScytheHit(Vector2 centre)
    {
        if (throwHitLanded || playerCollider == null || !playerCollider.enabled || PlayerDead) return;
        if (Vector2.Distance(playerCollider.ClosestPoint(centre), centre) > scytheHitRadius) return;
        if (playerHealth.TakeDamage(scytheDamage, centre)) throwHitLanded = true;
    }

    // Middle of the scythe art, relative to its grip pivot (art space)
    private static readonly Vector2 ScytheMiddle = new Vector2(-0.94f, 0.19f);

    private Vector2 ScytheCentre() => scythe.TransformPoint(ScytheMiddle);

    // Put the scythe's middle at `centre`, turned to `degrees`, mirrored by `side`
    private void PlaceScythe(Vector2 centre, float degrees, int side)
    {
        var rot = Quaternion.Euler(0f, 0f, degrees);
        scythe.localScale = new Vector3(side, 1f, 1f);
        scythe.rotation = rot;
        scythe.position = centre - (Vector2)(rot * new Vector3(ScytheMiddle.x * side, ScytheMiddle.y, 0f));
    }

    // Back in hand: the pose picks up from wherever the scythe is and eases to rest
    private void ReclaimScythe()
    {
        if (scythe == null) return;
        Vector2 local = (Vector2)scythe.position - (Vector2)transform.position;
        grip = new Vector2(local.x * facing, local.y);
        angle = Mathf.DeltaAngle(0f, scythe.eulerAngles.z) * facing;
        scythe.localScale = new Vector3(facing, 1f, 1f);
        scytheLoose = false;
        scytheFree = true;
        SetScytheInFront(false);
    }

    // Dashing through: the sword and reflected shots pass through it
    private void SetIntangible(bool on)
    {
        bodyCollider.enabled = !on && !IsDead && body.enabled;
    }
}
