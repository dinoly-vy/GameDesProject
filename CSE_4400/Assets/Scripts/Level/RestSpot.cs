using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// A place to rest: while the player stands in its trigger, "Press F to rest" fades in. F dips the screen to black, sits the
// knight down on the seat, pushes the camera in on him and opens the rest menu on the left (Rest, Save, Exit to Game).
// Rest fills health and heal charges, Save writes the game (loading comes back to this spot's SceneEntry), Exit zooms back out.
// He stays seated until a move, jump, roll, attack or heal key stands him up.
[RequireComponent(typeof(Collider2D))]
public class RestSpot : MonoBehaviour
{
    // The "Press F to rest" text (world-space TextMeshPro)
    [SerializeField] private TMP_Text prompt;

    // Where he sits (his feet), and which way he faces there (-1 left, toward the menu); empty = where he stands
    [SerializeField] private Transform seat;
    [SerializeField] private int seatFacing = -1;

    // The SceneEntry (at the seat) a saved game comes back to
    [SerializeField] private string entryId = "rest";

    // Camera size once zoomed in on him (orthographic half-height; the levels use 5.5-9)
    [SerializeField] private float zoomSize = 2.6f;

    // Seconds for the dip to black, the push-in after it, and the zoom back out
    [SerializeField] private float fadeOutTime = 0.4f;
    [SerializeField] private float pushInTime = 1.6f;
    [SerializeField] private float zoomOutTime = 0.9f;

    // Optional: lights that flare when he rests (the sun shaft), and particles that burst up then
    [SerializeField] private Light2D[] restLights;
    [SerializeField] private ParticleSystem restBurst;

    // Look only, fixed in code: prompt fade speed; where the knight sits on screen while zoomed (0..1 from bottom-left,
    // right of centre so the menu on the left doesn't cover him); how far into the zoom the black lifts; the rest flare
    private const float promptFadeSpeed = 4f;
    private static readonly Vector2 knightOnScreen = new Vector2(0.64f, 0.38f);
    private const float zoomStartFraction = 0.45f, fadeInTime = 0.7f, chestHeight = 0.45f;
    private const float flareTime = 1.4f, flarePeak = 2.2f;

    private PlayerController player;
    private float promptAlpha;
    private bool busy;
    private float[] lightLevels;

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        if (prompt != null) prompt.alpha = 0f;
        lightLevels = restLights != null ? System.Array.ConvertAll(restLights, l => l != null ? l.intensity : 0f) : new float[0];
    }

    // Remember the player while he's inside the area
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player")) player = other.GetComponent<PlayerController>();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (player != null && other.gameObject == player.gameObject) player = null;
    }

    // Show the prompt while he can rest, and start resting on F
    private void Update()
    {
        bool canRest = !busy && player != null && player.CanRest && !RestMenu.BlocksPause;
        promptAlpha = Mathf.MoveTowards(promptAlpha, canRest ? 1f : 0f, promptFadeSpeed * Time.deltaTime);
        if (prompt != null) prompt.alpha = promptAlpha;

        if (canRest && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) StartCoroutine(RestHere());
    }

    private IEnumerator RestHere()
    {
        var menu = FindFirstObjectByType<RestMenu>(FindObjectsInactive.Include);
        var hud = FindFirstObjectByType<PlayerHUD>();
        var follow = FindFirstObjectByType<CameraFollow>();
        var cam = follow != null ? follow.Cam : Camera.main;
        if (cam == null) yield break;
        busy = true;
        // Held for the whole sequence (the trigger forgets the player if he's moved out of it meanwhile)
        var resting = player;

        // Sit down, controls off, HUD away, dip to black
        resting.Rest();
        resting.InputLocked = true;
        if (hud != null) hud.SetShown(false);
        yield return SceneFader.FadeTo(1f, fadeOutTime);

        // In the dark: onto the seat, facing the menu; the camera leaves the follow and starts part-way zoomed in
        var body = resting.GetComponent<Rigidbody2D>();
        if (seat != null)
        {
            resting.transform.position = seat.position;
            body.position = seat.position;
            body.linearVelocity = Vector2.zero;
        }
        resting.Face(seatFacing);
        Vector3 camHome = cam.transform.position;
        float sizeHome = cam.orthographicSize;
        if (follow != null) follow.enabled = false;
        float startSize = Mathf.Lerp(sizeHome, zoomSize, zoomStartFraction);
        SetCamera(cam, Focus(cam, startSize, resting), startSize);

        // The black lifts while the camera keeps pushing in; the menu comes up part-way through
        StartCoroutine(SceneFader.FadeTo(0f, fadeInTime));
        Coroutine menuRun = null;
        for (float t = 0f; t < pushInTime; t += Time.deltaTime)
        {
            float size = Mathf.Lerp(startSize, zoomSize, EaseOutCubic(t / pushInTime));
            SetCamera(cam, Focus(cam, size, resting), size);
            if (menuRun == null && menu != null && t >= pushInTime * 0.35f) menuRun = StartCoroutine(menu.Show(Rest, Save));
            yield return null;
        }
        SetCamera(cam, Focus(cam, zoomSize, resting), zoomSize);
        if (menu != null && menuRun == null) menuRun = StartCoroutine(menu.Show(Rest, Save));
        if (menuRun != null) yield return menuRun;

        // Exit to Game: ease back out to where the camera was, then the follow takes over again
        Vector3 camNow = cam.transform.position;
        for (float t = 0f; t < zoomOutTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / zoomOutTime);
            SetCamera(cam, Vector3.Lerp(camNow, camHome, k), Mathf.Lerp(zoomSize, sizeHome, k));
            yield return null;
        }
        SetCamera(cam, camHome, sizeHome);
        if (follow != null) follow.enabled = true;
        if (hud != null) hud.SetShown(true);
        resting.InputLocked = false;
        busy = false;
    }

    // Rest: full health and heal charges, and the light flares
    private string Rest()
    {
        if (player == null) return null;
        if (player.TryGetComponent(out Health health)) health.Heal(health.Max);
        player.RefillHealCharges();
        if (restBurst != null) restBurst.Play();
        if (restLights != null && restLights.Length > 0) StartCoroutine(Flare());
        if (SoundManager.instance != null) SoundManager.instance.PlaySFX(SoundManager.instance.heal);
        return "Rested. Health and heals restored";
    }

    private string Save()
    {
        if (player == null) return null;
        return SaveGame.Save(SceneManager.GetActiveScene().name, entryId, player.gameObject) ? "Progress saved" : "Could not save";
    }

    // The rest lights swell and settle back
    private IEnumerator Flare()
    {
        for (float t = 0f; t < flareTime; t += Time.deltaTime)
        {
            float k = Mathf.Sin(Mathf.PI * t / flareTime);
            for (int i = 0; i < restLights.Length; i++)
                if (restLights[i] != null) restLights[i].intensity = lightLevels[i] * Mathf.Lerp(1f, flarePeak, k);
            yield return null;
        }
        for (int i = 0; i < restLights.Length; i++)
            if (restLights[i] != null) restLights[i].intensity = lightLevels[i];
    }

    // Camera spot that puts the knight's chest at knightOnScreen for this zoom
    private Vector3 Focus(Camera cam, float size, PlayerController who)
    {
        Vector2 chest = (Vector2)who.transform.position + Vector2.up * chestHeight;
        float halfWidth = size * cam.aspect;
        return new Vector3(chest.x - (knightOnScreen.x - 0.5f) * 2f * halfWidth,
                           chest.y - (knightOnScreen.y - 0.5f) * 2f * size,
                           cam.transform.position.z);
    }

    private static void SetCamera(Camera cam, Vector3 position, float size)
    {
        cam.transform.position = position;
        cam.orthographicSize = size;
    }

    private static float EaseOutCubic(float t)
    {
        t = 1f - Mathf.Clamp01(t);
        return 1f - t * t * t;
    }

    private void OnDrawGizmos()
    {
        if (seat == null) return;
        Gizmos.color = new Color(1f, 0.9f, 0.5f, 0.9f);
        Gizmos.DrawWireSphere(seat.position, 0.15f);
    }
}
