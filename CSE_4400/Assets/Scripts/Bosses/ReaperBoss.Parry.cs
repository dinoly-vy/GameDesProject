using System.Collections;
using UnityEngine;

// Crimson Reaper, everything the parry is about: the Reaping Dash and its swing, what a landed parry does,
// the posture meter and the posture break (see ReaperBoss.cs)
public partial class ReaperBoss
{
    [Header("Reaping Dash (parryable swing)")]
    // Pull back before the dash (the tell), then fly at this speed until this far from the player (or at most maxDashTime)
    [SerializeField] private float dashWindup = 0.45f;
    [SerializeField] private float dashSpeed = 11f;
    [SerializeField] private float maxDashTime = 0.9f;
    [SerializeField] private float dashStopGap = 1.7f;

    // Swing: seconds to raise the scythe, and to sweep it over the top and down
    [SerializeField] private float raiseTime = 0.3f;
    [SerializeField] private float strikeTime = 0.12f;

    // Seconds from the glint to the hit (the parry cue), for phase 1 and 2
    [SerializeField] private float[] swingTell = { 0.45f, 0.36f };

    // Hit area in front of the body centre (x = forward), damage, and the pause after (the punish window)
    [SerializeField] private Vector2 swingBoxOffset = new Vector2(1.25f, 0.05f);
    [SerializeField] private Vector2 swingBoxSize = new Vector2(2.7f, 2.3f);
    [SerializeField] private int swingDamage = 3;
    [SerializeField] private float swingRecover = 0.55f;

    // Enraged: swings again (backhand) if the player is still this close
    [SerializeField] private float followUpRange = 4f;

    [SerializeField] private GameObject swingTrail;
    [SerializeField] private GameObject parryGlint;

    [Header("Parried")]
    // A parried swing or blast staggers it (knocked back, scythe flung up, dizzy) and deals this many times the
    // player's sword damage (the knight's own parry swing adds half a sword hit on top)
    [SerializeField] private float staggerTime = 2f;
    [SerializeField] private float staggerKnockback = 1.2f;
    [SerializeField] private float parryDamageMultiplier = 2f;

    // A parry pressed up to this long before the swing lands still counts (the parry's own upswing is 0.23 s)
    [SerializeField] private float parryGrace = 0.35f;
    [SerializeField] private GameObject clangEffect;
    [SerializeField] private GameObject dizzyEffect;

    [Header("Posture")]
    // Share of the posture meter each hit takes away (1 = the whole meter)
    [SerializeField] private float parryPosture = 0.334f;
    [SerializeField] private float reflectPosture = 0.1f;
    [SerializeField] private float swordPosture = 0.05f;

    // Broken: the break deals breakBonusMultiplier x sword damage, then it's helpless for breakTime and every hit is
    // multiplied by brokenDamageMultiplier; afterwards the meter is full again
    [SerializeField] private float breakTime = 5f;
    [SerializeField] private float breakBonusMultiplier = 4f;
    [SerializeField] private float brokenDamageMultiplier = 1.5f;
    [SerializeField] private GameObject breakBurst;

    // Look only, fixed in code: the swing (grip in front of the body, raised to raiseAngle, swept down to
    // strikeEndAngle), the glint's spot on the blade (scythe art space), and the impact of a parry and of a break
    // (real seconds of hit-stop, camera shake strength and seconds, white flash strength)
    private const float raiseAngle = -55f, strikeEndAngle = -250f;
    private const float parryHitStop = 0.09f, parryShake = 0.18f, parryShakeTime = 0.25f, parryFlash = 0.3f;
    private const float breakHitStop = 0.18f, breakShake = 0.35f, breakShakeTime = 0.45f, breakFlash = 0.55f;
    private static readonly Vector2 swingGrip = new Vector2(0.15f, 0.05f), bladePoint = new Vector2(-2.05f, 0.3f);

    // ---------- Reaping Dash: wind up, fly at the player, glint, swing (parryable) ----------

    private IEnumerator ReapingDash()
    {
        FacePlayer();
        int dir = facing;

        // Tell: lean back into the Lunge, scythe drawn back behind
        Play("Lunge");
        scytheFree = false;
        float pullBack = 0.35f;
        float startX = anchor.x;
        // (trailing behind, blade up, for the flight)
        PoseTo(new Vector2(-0.3f, 0.1f), -5f, dashWindup / Tempo);
        for (float t = 0f, w = dashWindup / Tempo; t < w; t += Time.deltaTime)
        {
            anchor.x = ClampX(startX - dir * pullBack * Mathf.SmoothStep(0f, 1f, t / w));
            HoverStep();
            yield return null;
        }

        // Fly along the floor at the player; stop short of them, at a wall, once past them, or after maxDashTime
        Play("Fly");
        // float ghostTimer = 0f;  // DASH TRAIL
        for (float t = 0f; t < maxDashTime; t += Time.deltaTime)
        {
            float gap = (PlayerPoint().x - anchor.x) * dir;
            if (gap <= dashStopGap) break;
            float next = ClampX(anchor.x + dir * dashSpeed * Time.deltaTime);
            if (Mathf.Approximately(next, anchor.x)) break;
            anchor.x = next;
            HoverStep();

            // DASH TRAIL (commented out; see the fields)
            // ghostTimer -= Time.deltaTime;
            // if (ghostTimer <= 0f)
            // {
            //     ghostTimer = afterImageInterval;
            //     FadingGhost.Spawn(body, afterImageColor, afterImageLife);
            // }
            yield return null;
        }

        // The swing; enraged it swings again (backhand) if the player is still close and it wasn't parried
        bool parried = false;
        yield return Swing(result => parried = result);
        if (!parried && !IsDead && Enraged && Mathf.Abs(PlayerPoint().x - anchor.x) < followUpRange)
            yield return Swing(result => parried = result);

        if (!parried) yield return Hold(swingRecover);
        scytheFree = true;
    }

    // Raise, glint, strike; reports whether the player parried it
    private IEnumerator Swing(System.Action<bool> parried)
    {
        FacePlayer();
        Play("Reach");
        StopPose();
        scytheFree = false;
        SetScytheInFront(true);

        // Raise it back over the shoulder; the glint marks the moment that is exactly SwingTell before the hit
        float raise = raiseTime / Tempo;
        float glintAt = Mathf.Max(0f, raise - SwingTell);
        float waitAfterRaise = Mathf.Max(0f, SwingTell - raise);
        Vector2 fromGrip = grip;
        float fromAngle = angle;
        bool glinted = false;
        for (float t = 0f; t < raise; t += Time.deltaTime)
        {
            if (!glinted && t >= glintAt) { glinted = true; ShowGlint(parryGlint, scythe, bladePoint); }
            float e = Mathf.SmoothStep(0f, 1f, t / raise);
            grip = Vector2.Lerp(fromGrip, swingGrip, e);
            angle = Mathf.Lerp(fromAngle, raiseAngle, e);
            HoverStep(false);
            yield return null;
        }
        grip = swingGrip;
        angle = raiseAngle;
        if (!glinted) ShowGlint(parryGlint, scythe, bladePoint);
        yield return Hold(waitAfterRaise, false);

        // Strike: sweep over the top and down in front; the hit (or the parry) is checked while the blade is in front
        SpawnEffect(swingTrail, (Vector2)transform.position + new Vector2(1.2f * facing, 0.15f), facing);
        bool hitDone = false, wasParried = false;
        float strike = strikeTime;
        for (float t = 0f; t < strike + 0.05f; t += Time.deltaTime)
        {
            float e = Mathf.Clamp01(t / strike);
            angle = Mathf.Lerp(raiseAngle, strikeEndAngle, 1f - (1f - e) * (1f - e));
            HoverStep(false);
            if (!hitDone && e >= 0.3f)
            {
                var box = new Bounds((Vector2)transform.position + new Vector2(swingBoxOffset.x * facing, swingBoxOffset.y), swingBoxSize);
                var result = Strike(box, swingDamage, true);
                hitDone = result != StrikeResult.Missed;
                wasParried = result == StrikeResult.Parried;
            }
            if (wasParried) break;
            yield return null;
        }
        ClearGlint();
        SetScytheInFront(false);

        if (wasParried)
        {
            parried(true);
            yield return Parried();
            scytheFree = true;
            yield break;
        }
        parried(false);
    }

    private enum StrikeResult { Missed, Hit, Parried }

    // A parryable strike over `area`: parried if the player is inside it, facing the boss and pressed parry at most
    // parryGrace ago; otherwise a hit (if canHurt). Missed = not inside, or the hit was ignored (i-frames, roll)
    private StrikeResult Strike(Bounds area, int damage, bool canHurt)
    {
        if (playerCollider == null || !playerCollider.enabled || PlayerDead) return StrikeResult.Missed;
        if (!area.Intersects(playerCollider.bounds)) return StrikeResult.Missed;

        bool facingMe = playerController != null && playerController.Facing == (transform.position.x >= player.position.x ? 1 : -1);
        float parryAge = playerController != null ? playerController.ParryElapsed : -1f;
        if (parryAge >= 0f && parryAge <= parryGrace && facingMe)
        {
            playerController.ParryLanded();
            Vector2 clash = Vector2.Lerp(transform.position, playerCollider.bounds.center, 0.55f);
            SpawnEffect(clangEffect, clash, facing);
            return StrikeResult.Parried;
        }
        if (!canHurt) return StrikeResult.Missed;
        return playerHealth.TakeDamage(damage, transform.position) ? StrikeResult.Hit : StrikeResult.Missed;
    }

    // A parry landed: the impact, posture and damage; breaks it if the meter runs out, otherwise a short stagger
    private IEnumerator Parried()
    {
        ImpactFeedback.Play(parryHitStop, parryShake, parryShakeTime, parryFlash);
        health.TakeDamage(Mathf.RoundToInt(SwordDamage * parryDamageMultiplier), PlayerPoint());
        if (IsDead) yield break;

        posture = Mathf.Max(0f, posture - parryPosture);
        if (posture <= 0.001f)
        {
            BreakPosture();
            yield break;
        }
        yield return Stagger();
    }

    // Knocked back with the scythe flung up, dizzy and open for staggerTime
    private IEnumerator Stagger()
    {
        Play("Hurt");
        StopPose();
        scytheFree = false;
        activeDizzy = SpawnEffect(dizzyEffect, (Vector2)transform.position + Vector2.up * 1.15f, 1, transform);

        // Knock back (eased) while the scythe spins up and drops back
        float startX = anchor.x, backX = ClampX(anchor.x - facing * staggerKnockback);
        Vector2 gripStart = grip;
        float angleStart = angle, spin = 0.7f;
        for (float t = 0f; t < spin; t += Time.deltaTime)
        {
            float e = t / spin;
            anchor.x = Mathf.Lerp(startX, backX, 1f - (1f - Mathf.Min(1f, e * 2f)) * (1f - Mathf.Min(1f, e * 2f)));
            grip = Vector2.Lerp(gripStart, restGrip, e) + Vector2.up * (2.2f * 4f * e * (1f - e));
            angle = angleStart + 720f * e;
            HoverStep(false);
            yield return null;
        }
        angle = restAngle;
        scytheFree = true;
        yield return Hold(staggerTime - spin, false);

        if (activeDizzy != null) Destroy(activeDizzy);
        Play("Idle");
    }

    // ---------- Posture ----------

    public void TakePosture(PostureHit hit)
    {
        if (IsDead || PostureBroken || !FightStarted) return;
        posture = Mathf.Max(0f, posture - (hit == PostureHit.Reflect ? reflectPosture : swordPosture));
        if (posture <= 0.001f) BreakPosture();
    }

    // Drop whatever it's doing and collapse
    private void BreakPosture()
    {
        if (PostureBroken || IsDead) return;
        StopAllCoroutines();
        poseRoutine = null;
        ClearGlint();
        if (activeChannel != null) Destroy(activeChannel);
        if (activeDizzy != null) Destroy(activeDizzy);
        transitioning = false;
        squashX = squashY = 1f;
        SetVisible(true);
        StartCoroutine(Broken());
    }

    // The break: heavy impact and bonus damage, then slumped and helpless (taking extra damage) for breakTime,
    // the scythe on the floor; then it gets up, calls the scythe back and fights on with a full meter
    private IEnumerator Broken()
    {
        PostureBroken = true;
        breakProgress = 0f;
        posture = 0f;
        ImpactFeedback.Play(breakHitStop, breakShake, breakShakeTime, breakFlash, 0.25f);
        SpawnEffect(breakBurst, transform.position, 1);
        health.TakeDamage(Mathf.RoundToInt(SwordDamage * breakBonusMultiplier), PlayerPoint());
        if (IsDead) yield break;
        health.DamageTakenMultiplier = brokenDamageMultiplier;

        Play("Hurt");
        activeDizzy = SpawnEffect(dizzyEffect, (Vector2)transform.position + Vector2.up * 0.85f, 1, transform);
        StartCoroutine(DropScythe());

        float upY = floorY + hoverHeight, downY = upY - 0.3f;
        for (float t = 0f; t < breakTime; t += Time.deltaTime)
        {
            breakProgress = t / breakTime;
            anchor.y = Mathf.Lerp(upY, downY, Mathf.Min(1f, t / 0.25f));
            if (activeDizzy != null) activeDizzy.transform.position = (Vector2)transform.position + Vector2.up * 0.85f;
            HoverStep(false);
            yield return null;
        }

        health.DamageTakenMultiplier = 1f;
        posture = 1f;
        PostureBroken = false;
        if (activeDizzy != null) Destroy(activeDizzy);
        for (float t = 0f; t < 0.3f; t += Time.deltaTime)
        {
            anchor.y = Mathf.Lerp(downY, upY, t / 0.3f);
            HoverStep(false);
            yield return null;
        }
        anchor.y = upY;
        ReclaimScythe();
        Play("Idle");
        yield return Fight();
    }
}
