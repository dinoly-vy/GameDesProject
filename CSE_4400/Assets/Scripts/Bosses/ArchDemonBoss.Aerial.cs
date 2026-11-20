using System.Collections;
using UnityEngine;

// Arch Demon, combo 2: homing shots from the air, then the ram and grab (see ArchDemonBoss.cs)
public partial class ArchDemonBoss
{
    [Header("Aerial combo: 4 homing shots, then a ram across the arena (a hit becomes a grab)")]
    [SerializeField] private BossHomingShot homingPrefab;

    // Boss centre height over the floor while flying (its bottom is just inside a jumping attack's reach)
    [SerializeField] private float airHeight = 5.4f;

    // Back-and-forth flight: how far it swings each way, and seconds per full loop
    [SerializeField] private float airSweep = 7.5f;
    [SerializeField] private float airSweepPeriod = 5f;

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

    // Look only, fixed in code: the up-down wave on its back-and-forth flight
    private const float airWave = 0.45f;

    // ---------- Combo 2: fly over the arena firing homing shots, then the ram across the arena (a hit becomes a grab) ----------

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
}
