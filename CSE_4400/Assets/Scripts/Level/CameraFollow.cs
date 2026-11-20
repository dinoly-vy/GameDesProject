using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    // Object to follow
    [SerializeField] private Transform target;
    // Camera offset from the target
    [SerializeField] private Vector2 offset = new Vector2(0f, 1.5f);
    // Seconds to catch up to the target
    [SerializeField] private float smoothTime = 0.15f;

    [Header("Stage edges")]
    // Stop following at the stage's ends, so the view never shows past them
    [SerializeField] private bool useBounds;
    // World x of the furthest left / right the view may show
    [SerializeField] private float leftEdge = -10f;
    [SerializeField] private float rightEdge = 100f;
    // Lowest world y the view may show (keeps the bottom of the ground out of sight)
    [SerializeField] private float bottomEdge = -100f;

    // Scratch memory SmoothDamp needs between frames
    private Vector3 velocity;
    private Camera cam;

    // Where the follow puts the camera before any shake is added on top
    private Vector3 followPosition;

    // Locked (a boss fight): eases to this spot and stays there, whatever the target does, until Unlock()
    private bool locked;
    private Vector3 lockPosition;

    public Camera Cam => cam;
    public Vector2 Offset => offset;

    public void LockAt(Vector2 centre)
    {
        locked = true;
        // Still never below the stage's lowest view
        float y = useBounds && cam != null ? Mathf.Max(centre.y, bottomEdge + cam.orthographicSize) : centre.y;
        lockPosition = new Vector3(centre.x, y, transform.position.z);
    }

    public void Unlock() => locked = false;

    // Screen shake (ImpactFeedback): strength in world units, fading over its time; runs on real time so it shakes
    // through a hit-stop
    private static float shakeStrength, shakeTime, shakeLeft;

    public static void Shake(float strength, float seconds)
    {
        // A stronger shake still running wins
        float current = shakeLeft > 0f ? shakeStrength * shakeLeft / shakeTime : 0f;
        if (current > strength) return;
        shakeStrength = strength;
        shakeTime = shakeLeft = Mathf.Max(0.01f, seconds);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetShake() => shakeLeft = 0f;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        // With stage edges, start already in place (no pan at load; parallax layers record this spot in Start)
        if (useBounds && target != null && cam != null)
            transform.position = Clamp(new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z));
        followPosition = transform.position;
    }

    // Picks up from wherever the camera is (a cutscene may have moved it while this was off)
    private void OnEnable()
    {
        followPosition = transform.position;
        velocity = Vector3.zero;
    }

    private void LateUpdate()
    {
        // Do nothing if no target is set
        if (target == null) return;

        // Calculate the target position with the offset (or the locked spot)
        Vector3 desired = locked ? lockPosition
            : new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);
        if (useBounds && cam != null && !locked) desired = Clamp(desired);

        // Smoothly move the camera towards that target position, then add any shake on top
        followPosition = Vector3.SmoothDamp(followPosition, desired, ref velocity, smoothTime);
        transform.position = followPosition + (Vector3)ShakeOffset();
    }

    private static Vector2 ShakeOffset()
    {
        if (shakeLeft <= 0f) return Vector2.zero;
        shakeLeft -= Time.unscaledDeltaTime;
        float k = Mathf.Max(0f, shakeLeft) / shakeTime;
        return Random.insideUnitCircle * (shakeStrength * k * k);
    }

    // Keep the whole view inside the stage edges (works for any screen shape)
    private Vector3 Clamp(Vector3 p)
    {
        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;
        float minX = leftEdge + halfWidth, maxX = rightEdge - halfWidth;
        p.x = minX <= maxX ? Mathf.Clamp(p.x, minX, maxX) : (leftEdge + rightEdge) * 0.5f;
        p.y = Mathf.Max(p.y, bottomEdge + halfHeight);
        return p;
    }
}
