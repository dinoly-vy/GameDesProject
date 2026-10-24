using UnityEngine;

// Loops a list of sprites on this SpriteRenderer (ambient plants, single-clip creatures).
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteLoop : MonoBehaviour
{
    // Frames in order
    [SerializeField] private Sprite[] frames;

    // Optional frames played once before the loop starts (e.g. an aura forming)
    [SerializeField] private Sprite[] intro;

    // Frames per second
    public float fps = 15f;

    // Start at a random frame so neighbouring plants don't sway in sync
    [SerializeField] private bool randomStart = true;

    private SpriteRenderer sr;
    private float time;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (randomStart && frames.Length > 0 && (intro == null || intro.Length == 0)) time = Random.Range(0f, frames.Length / fps);
    }

    private void Update()
    {
        if (frames == null || frames.Length == 0) return;
        time += Time.deltaTime;
        int frame = (int)(time * fps);
        int introLength = intro != null ? intro.Length : 0;
        sr.sprite = frame < introLength ? intro[frame] : frames[(frame - introLength) % frames.Length];
    }
}
