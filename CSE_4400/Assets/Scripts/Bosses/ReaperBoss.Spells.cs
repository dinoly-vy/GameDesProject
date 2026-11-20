using System.Collections;
using UnityEngine;

// Crimson Reaper, ranged: Crescent, Hellfire and Soul Wisps (see ReaperBoss.cs)
public partial class ReaperBoss
{
    [Header("Crescent")]
    [SerializeField] private MagicOrb crescentPrefab;
    [SerializeField] private GameObject crescentGlint;

    // Charge time (the tell; divided by tempo), and the enraged volley
    [SerializeField] private float crescentTell = 0.55f;
    [SerializeField] private int enragedCrescents = 2;
    [SerializeField] private float crescentGap = 0.4f;

    [Header("Hellfire")]
    [SerializeField] private ReaperFireball fireballPrefab;

    // Ring shown on the floor where each fireball will land
    [SerializeField] private GameObject fireMarker;

    // How many (phase 1, 2), spacing on the floor, flight time and height
    [SerializeField] private int[] fireballs = { 3, 5 };
    [SerializeField] private float fireSpread = 2.2f;
    [SerializeField] private float fireFlightTime = 0.85f;
    [SerializeField] private float fireArc = 3f;
    [SerializeField] private float throwGap = 0.12f;

    // The Ignite clip's length (hand raised, flame lit), then the flame burns in the hand for flameHold (divided by tempo)
    [SerializeField] private float igniteTime = 0.43f;
    [SerializeField] private float flameHold = 0.35f;

    [Header("Soul Wisps (amulet)")]
    [SerializeField] private BossHomingShot wispPrefab;
    [SerializeField] private GameObject amuletGlint;

    // Glow time before firing (divided by tempo), how many (phase 1, 2), the gap between them, and the fan they launch
    // in (degrees either side of straight up-forward)
    [SerializeField] private float wispTell = 0.55f;
    [SerializeField] private int[] wisps = { 3, 4 };
    [SerializeField] private float wispGap = 0.18f;
    [SerializeField] private float wispFan = 35f;

    // Look only, fixed in code: where the crescent leaves, where the hand holds the flame and where the amulet hangs
    // in the Reach pose (from the body centre, x = forward)
    private static readonly Vector2 crescentSpawn = new Vector2(1.1f, 0f), handPoint = new Vector2(0.8f, 0.44f),
        amuletPoint = new Vector2(0.05f, -0.4f);

    // ---------- Crescent: charge, then fling the swing as a flying crescent ----------

    private IEnumerator Crescent()
    {
        int count = Enraged ? enragedCrescents : 1;
        for (int i = 0; i < count; i++)
        {
            FacePlayer();
            Play("Lunge");
            scytheFree = false;
            SetScytheInFront(true);

            // Charge: raised high behind with a violet glint
            float tell = (i == 0 ? crescentTell : crescentTell * 0.6f) / Tempo;
            PoseTo(new Vector2(0.1f, 0.35f), raiseAngle, tell * 0.7f);
            yield return Hold(tell * 0.3f);
            ShowGlint(crescentGlint, scythe, bladePoint);
            yield return Hold(tell * 0.7f);
            ClearGlint();

            // Fling: a fast sweep, the crescent leaves aimed at the player
            StopPose();
            Play("Reach");
            for (float t = 0f; t < strikeTime; t += Time.deltaTime)
            {
                angle = Mathf.Lerp(raiseAngle, strikeEndAngle + 40f, t / strikeTime);
                HoverStep(false);
                yield return null;
            }
            FireCrescent();
            SetScytheInFront(false);
            yield return Hold(i < count - 1 ? crescentGap / Tempo : 0.35f);
        }
        scytheFree = true;
        Play("Idle");
    }

    private void FireCrescent()
    {
        if (crescentPrefab == null) return;
        Vector2 from = (Vector2)transform.position + new Vector2(crescentSpawn.x * facing, crescentSpawn.y);
        Vector2 dir = PlayerPoint() - from;
        // Never aimed into the floor or backwards
        if (dir.x * facing < 0.5f) dir.x = 0.5f * facing;
        if (dir.y < -0.2f * Mathf.Abs(dir.x)) dir.y = -0.2f * Mathf.Abs(dir.x);

        var orb = Instantiate(crescentPrefab, from, Quaternion.identity);
        MatchSorting(orb.gameObject, 3);
        orb.SetCaster(transform);
        orb.Fire(dir, Tempo);
    }

    // ---------- Hellfire: light the hand, lob fireballs around the player ----------

    private IEnumerator Hellfire()
    {
        FacePlayer();
        Play("Ignite");
        yield return Hold(igniteTime);
        Play("Flame");
        yield return Hold(flameHold / Tempo);

        int count = fireballs[Mathf.Clamp(Phase - 1, 0, fireballs.Length - 1)];
        float centreX = PlayerPoint().x;
        // Spread the landing points around where the player stands, in a random order
        var order = new int[count];
        for (int i = 0; i < count; i++) order[i] = i;
        for (int i = count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (order[i], order[j]) = (order[j], order[i]); }

        for (int n = 0; n < count; n++)
        {
            float offset = (order[n] - (count - 1) * 0.5f) * fireSpread;
            var target = new Vector2(Mathf.Clamp(centreX + offset, arenaLeft - 0.5f, arenaRight + 0.5f), floorY);
            Vector2 hand = (Vector2)transform.position + new Vector2(handPoint.x * facing, handPoint.y);
            float time = fireFlightTime / Tempo;

            if (fireMarker != null) SpawnEffect(fireMarker, target + Vector2.up * 0.1f, 1);
            if (fireballPrefab != null)
            {
                var ball = Instantiate(fireballPrefab, hand, Quaternion.identity);
                MatchSorting(ball.gameObject, 3);
                ball.Throw(hand, target, time, fireArc);
            }
            yield return Hold(throwGap / Tempo);
        }
        Play("Idle");
        yield return Hold(0.4f);
    }

    // ---------- Soul Wisps: thrust the amulet, wisps curve round and strike ----------

    private IEnumerator SoulWisps()
    {
        FacePlayer();
        Play("Lunge");
        yield return Hold(0.21f);
        Play("Reach");
        ShowGlint(amuletGlint, transform, new Vector2(amuletPoint.x * facing, amuletPoint.y));
        yield return Hold(wispTell / Tempo, false);
        ClearGlint();

        int count = wisps[Mathf.Clamp(Phase - 1, 0, wisps.Length - 1)];
        for (int i = 0; i < count; i++)
        {
            // Fan from up-and-back to forward
            float k = count > 1 ? i / (count - 1f) : 0.5f;
            float deg = 90f + wispFan - 2f * wispFan * k;
            Vector2 dir = new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad) * facing, Mathf.Sin(deg * Mathf.Deg2Rad));
            if (wispPrefab != null)
            {
                var shot = Instantiate(wispPrefab, AmuletWorldPoint(), Quaternion.identity);
                MatchSorting(shot.gameObject, 3);
                shot.Launch(dir, Tempo);
            }
            yield return Hold(wispGap / Tempo, false);
        }
        yield return Hold(0.35f, false);
        Play("Idle");
    }
}
