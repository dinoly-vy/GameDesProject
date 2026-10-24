using UnityEngine;

// Mushroom pad: landing on it launches the player upward and plays its squash animation once.
[RequireComponent(typeof(SpriteRenderer), typeof(Collider2D))]
public class BouncePad : MonoBehaviour
{
    // Upward speed given to the player (their normal jump is 14)
    [SerializeField] private float launchSpeed = 22f;

    // Squash animation, frame 0 is the resting pose
    [SerializeField] private Sprite[] frames;
    [SerializeField] private float fps = 30f;

    private SpriteRenderer sr;
    private float animTime = -1f;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void Update()
    {
        if (animTime < 0f || frames.Length == 0) return;
        animTime += Time.deltaTime;
        int frame = (int)(animTime * fps);
        if (frame >= frames.Length) { animTime = -1f; frame = 0; }
        sr.sprite = frames[frame];
    }

    // Only bounce when coming down onto the pad, not when jumping up through it
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        var body = other.attachedRigidbody;
        if (body == null || body.linearVelocity.y > 0.1f) return;
        var player = other.GetComponentInParent<PlayerController>();
        if (player == null) return;

        player.Launch(launchSpeed);
        animTime = 0f;
    }
}
