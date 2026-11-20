using System.Collections;
using UnityEngine;

// Arch Demon, combo 1: three aimed bolts, then a melee burst from behind (see ArchDemonBoss.cs)
public partial class ArchDemonBoss
{
    [Header("Basic combo: 3 aimed bolts, then a melee from behind")]
    [SerializeField] private MagicOrb boltPrefab;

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

    // Look only, fixed in code: where bolts leave the hand, from the boss centre (x flips with facing)
    private static readonly Vector2 castPoint = new Vector2(0.62f, -0.15f);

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
}
