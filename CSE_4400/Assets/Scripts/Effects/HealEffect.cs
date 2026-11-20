using System.Collections.Generic;
using UnityEngine;

// The heal's look: motes of light circle the body (some spiral into it), a soft glow builds, then an aura spreads out and fades.
// PlayerController drives it: Begin() when the heal starts, Release() when the health lands, Cancel() if a hit cuts it short.
public class HealEffect : MonoBehaviour
{
    // One point of light on its way round the body
    private struct Mote
    {
        public float angle, speed, radius, height, rise, age, life, size;
        public bool absorbed;
    }

    private enum Phase { Off, Channel, Release, Fade }

    [Header("Parts (children)")]
    // Trails of the motes passing behind and in front of the body (the script places every particle itself)
    [SerializeField] private ParticleSystem motesBack;
    [SerializeField] private ParticleSystem motesFront;

    // Soft glow behind the body, and a fainter one over it
    [SerializeField] private SpriteRenderer glowBack;
    [SerializeField] private SpriteRenderer glowFront;

    // The aura that spreads out when the heal lands
    [SerializeField] private SpriteRenderer aura;

    // Whose sorting layer and order to sit around (found on the parent if left empty)
    [SerializeField] private SpriteRenderer body;

    // The look, fixed in code (2026-11-19: visual details are hardcoded; the heal's timing and amount live on the
    // PlayerController). Swirl: body middle from the feet, motes per channel and how many of every 10 spiral in, orbit
    // distance (min, max), flatness and degrees per second, start height (min, max) and drift up, mote life (min, max),
    // mote / absorbed-mote size, trail fade seconds
    private const int moteCount = 24, absorbedPerTen = 4;
    private const float orbitTilt = 0.3f, orbitSpeed = 400f, rise = 0.3f, moteSize = 0.09f, absorbedSize = 0.14f, trailTime = 0.2f;
    private static readonly Vector2 centre = new Vector2(0f, 0.6f), orbitRadius = new Vector2(0.5f, 0.8f),
        startHeight = new Vector2(0.1f, 1.05f), moteLife = new Vector2(0.5f, 0.75f);

    // Glow: width, back / front strength at the end of the channel, extra per absorbed mote and its fade per second,
    // strength the instant the heal lands. Aura: width leaving the body and when faded, strength, sparks and their
    // speed (min, max). Seconds everything takes to vanish when a hit cancels the heal
    private const float glowSize = 1.7f, glowBackAlpha = 0.42f, glowFrontAlpha = 0.16f, absorbFlash = 0.25f, flashFade = 5f;
    private const float releaseFlash = 1.6f, auraStartSize = 0.9f, auraEndSize = 4.2f, auraAlpha = 0.9f, cancelFade = 0.12f;
    private const int burstSparks = 18;
    private static readonly Vector2 burstSpeed = new Vector2(2.5f, 5f);

    // Fixed step for the motes, so the trails look the same at any frame rate
    private const float Step = 1f / 200f;

    private readonly List<Mote> motes = new List<Mote>();
    private Phase phase = Phase.Off;
    private float timer, duration, stepDebt, flash;
    private int spawned;

    // What the glow and aura are showing now, and what they showed when a cancel began (it fades from there)
    private float glowNow, auraNow, auraSizeNow;
    private float glowFrom, auraFrom, auraSizeFrom;

    private void Awake()
    {
        if (body == null && transform.parent != null) body = transform.parent.GetComponent<SpriteRenderer>();
        Hide();
    }

    // Start gathering light for this many seconds
    public void Begin(float channelTime)
    {
        MatchSorting();
        phase = Phase.Channel;
        timer = stepDebt = flash = 0f;
        duration = Mathf.Max(0.05f, channelTime);
        spawned = 0;
        motes.Clear();
        SetAura(0f, auraStartSize);
    }

    // The heal landed: the gathered light goes out as an aura over this many seconds
    public void Release(float releaseTime)
    {
        phase = Phase.Release;
        timer = 0f;
        duration = Mathf.Max(0.05f, releaseTime);
        motes.Clear();

        // Sparks fly out in every direction
        Vector2 origin = (Vector2)transform.position + centre;
        for (int i = 0; i < burstSparks; i++)
        {
            float a = (i + Random.value) / burstSparks * Mathf.PI * 2f;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var spark = new ParticleSystem.EmitParams
            {
                position = origin + dir * 0.25f,
                velocity = dir * Random.Range(burstSpeed.x, burstSpeed.y),
                startSize = moteSize * 1.2f,
                startLifetime = duration * Random.Range(0.7f, 1f),
                startColor = Color.white,
            };
            motesFront.Emit(spark, 1);
        }
    }

    // Cut short by a hit: everything fades out fast from wherever it was
    public void Cancel()
    {
        if (phase == Phase.Off) return;
        glowFrom = glowNow;
        auraFrom = auraNow;
        auraSizeFrom = auraSizeNow;
        phase = Phase.Fade;
        timer = 0f;
        duration = cancelFade;
        motes.Clear();
    }

    private void Update()
    {
        if (phase == Phase.Off) return;
        timer += Time.deltaTime;
        float t = Mathf.Clamp01(timer / duration);
        flash = Mathf.MoveTowards(flash, 0f, flashFade * Time.deltaTime);

        switch (phase)
        {
            case Phase.Channel:
                // Motes move in fixed steps; the glow builds with a slow shimmer
                stepDebt += Time.deltaTime;
                while (stepDebt >= Step)
                {
                    stepDebt -= Step;
                    StepMotes(Mathf.Max(0f, timer - stepDebt));
                }
                SetGlow(Mathf.SmoothStep(0f, 1f, t) * (0.9f + 0.1f * Mathf.Sin(Time.time * 18f)) + flash);
                break;

            case Phase.Release:
                // Aura grows fast then slows, fading as it goes; the glow dies with it
                float outT = 1f - (1f - t) * (1f - t);
                SetAura(auraAlpha * (1f - t) * (1f - t), Mathf.Lerp(auraStartSize, auraEndSize, outT));
                SetGlow(releaseFlash * (1f - outT));
                if (t >= 1f) Hide();
                break;

            case Phase.Fade:
                SetAura(auraFrom * (1f - t), auraSizeFrom);
                SetGlow(glowFrom * (1f - t));
                if (t >= 1f) Hide();
                break;
        }
    }

    // Spawn the motes due by now, move every mote one step and leave a trail dot where it is
    private void StepMotes(float now)
    {
        // The last ones spawn late and short-lived, so the swirl stays busy and still ends with the channel
        float spawnWindow = Mathf.Max(0.01f, duration - moteLife.x * 0.6f);
        while (spawned < moteCount && now >= spawnWindow * spawned / moteCount) Spawn(duration - now);

        Vector2 origin = (Vector2)transform.position + centre;
        for (int i = motes.Count - 1; i >= 0; i--)
        {
            Mote m = motes[i];
            m.age += Step;
            float u = m.age / m.life;
            if (u >= 1f)
            {
                // An absorbed mote reaching the body makes the glow jump
                if (m.absorbed) flash = Mathf.Min(1f, flash + absorbFlash);
                motes.RemoveAt(i);
                continue;
            }

            // Absorbed motes circle first, then spiral in faster and faster; the rest drift up and thin out
            float pull = m.absorbed ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, u)) : 0.2f * u;
            float r = m.radius * (1f - pull);
            m.angle += m.speed * (m.absorbed ? 1f + 1.5f * pull : 1f) * Step;
            float y = m.absorbed ? Mathf.Lerp(m.height, centre.y, pull) : m.height + m.rise * u;
            float sin = Mathf.Sin(m.angle * Mathf.Deg2Rad);
            Vector2 pos = origin + new Vector2(r * Mathf.Cos(m.angle * Mathf.Deg2Rad), y - centre.y + r * orbitTilt * sin);

            // Fade in; orbiting motes also fade out, absorbed ones stay bright all the way in
            float alpha = Mathf.Clamp01(u / 0.15f) * (m.absorbed ? 1f : Mathf.Clamp01((1f - u) / 0.35f));
            var dot = new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = Vector3.zero,
                startSize = m.size * Mathf.Lerp(0.5f, 1f, alpha),
                startLifetime = trailTime,
                startColor = new Color(1f, 1f, 1f, alpha),
            };
            // The near half of the circle passes in front of the body, the far half behind it
            (sin < 0f ? motesFront : motesBack).Emit(dot, 1);
            motes[i] = m;
        }
    }

    private void Spawn(float timeLeft)
    {
        // Spread the absorbed ones evenly through the others
        bool absorbed = spawned * absorbedPerTen % 10 < absorbedPerTen;
        motes.Add(new Mote
        {
            angle = Random.Range(0f, 360f),
            speed = orbitSpeed * Random.Range(0.85f, 1.15f) * (spawned % 2 == 0 ? 1f : -1f),
            radius = Random.Range(orbitRadius.x, orbitRadius.y),
            height = Random.Range(startHeight.x, startHeight.y),
            rise = rise * Random.Range(0.5f, 1f),
            life = Mathf.Min(Random.Range(moteLife.x, moteLife.y), timeLeft),
            size = absorbed ? absorbedSize : moteSize,
            absorbed = absorbed,
        });
        spawned++;
    }

    // Sit just behind and just in front of the body, on its sorting layer
    private void MatchSorting()
    {
        if (body == null) return;
        int layer = body.sortingLayerID, order = body.sortingOrder;
        Place(glowBack, layer, order - 2);
        Place(motesBack.GetComponent<Renderer>(), layer, order - 1);
        Place(glowFront, layer, order + 1);
        Place(aura, layer, order + 2);
        Place(motesFront.GetComponent<Renderer>(), layer, order + 3);
    }

    private static void Place(Renderer r, int layer, int order)
    {
        r.sortingLayerID = layer;
        r.sortingOrder = order;
    }

    // Glow strength 0-1 (can overshoot a little on a flash)
    private void SetGlow(float strength)
    {
        glowNow = strength;
        glowBack.enabled = glowFront.enabled = strength > 0.001f;
        glowBack.color = new Color(1f, 1f, 1f, Mathf.Clamp01(glowBackAlpha * strength));
        glowFront.color = new Color(1f, 1f, 1f, Mathf.Clamp01(glowFrontAlpha * strength));
        float size = glowSize * (0.85f + 0.15f * Mathf.Clamp01(strength));
        glowBack.transform.localScale = glowFront.transform.localScale = WorldSize(glowBack, size);
        glowBack.transform.localPosition = glowFront.transform.localPosition = centre;
    }

    private void SetAura(float alpha, float size)
    {
        auraNow = alpha;
        auraSizeNow = size;
        aura.enabled = alpha > 0.001f;
        aura.color = new Color(1f, 1f, 1f, alpha);
        aura.transform.localScale = WorldSize(aura, size);
        aura.transform.localPosition = centre;
    }

    // Scale that makes a sprite this many units wide
    private static Vector3 WorldSize(SpriteRenderer sr, float width)
    {
        float native = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
        float s = width / Mathf.Max(0.001f, native);
        return new Vector3(s, s, 1f);
    }

    private void Hide()
    {
        phase = Phase.Off;
        motes.Clear();
        SetGlow(0f);
        SetAura(0f, auraStartSize);
    }
}
