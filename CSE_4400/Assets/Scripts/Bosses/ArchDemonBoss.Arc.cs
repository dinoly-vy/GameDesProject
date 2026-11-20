using System.Collections;
using UnityEngine;

// Arch Demon, combo 3: teleports along an arch firing bolts, then the aura slam (see ArchDemonBoss.cs)
public partial class ArchDemonBoss
{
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
}
