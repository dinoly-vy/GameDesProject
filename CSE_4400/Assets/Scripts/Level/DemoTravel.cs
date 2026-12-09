using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Demo build only (DemoBuild.On): once the arena's boss is beaten and its power orb taken (double jump), "Press F to go to the caves" floats over the knight
// anywhere in its area; F leaves for another level the way a SceneTransition does.
[RequireComponent(typeof(BoxCollider2D))]
public class DemoTravel : MonoBehaviour
{
    // World-space prompt, kept over the knight's head
    [SerializeField] private TMP_Text prompt;
    // The arena's boss; travel opens when it's dead (or gone)
    [SerializeField] private Health boss;
    [SerializeField] private string sceneName = "level_1.5";
    [SerializeField] private string entryId = "left";
    // Leaving a boss room: put the player's own progress back (the room starts him at its own level)
    [SerializeField] private bool bringBackProgress = true;

    // Look only, fixed in code
    private const float fadeSpeed = 4f;
    private const float promptHeight = 2.4f;
    // The F that closes the "Power Absorbed" popup must not also travel
    private const float afterPopupDelay = 0.4f;

    private PlayerController player;
    private AbilityPopup popup;
    private bool going;
    private float blockedUntil;

    private void Awake()
    {
        if (prompt != null) prompt.alpha = 0f;
        popup = FindFirstObjectByType<AbilityPopup>(FindObjectsInactive.Include);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.CompareTag("Player")) player = other.GetComponent<PlayerController>();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (player != null && other.gameObject == player.gameObject) player = null;
    }

    private void Update()
    {
        if (popup != null && popup.IsOpen) blockedUntil = Time.unscaledTime + afterPopupDelay;
        bool can = DemoBuild.On && (boss == null || boss.IsDead) && player != null && player.HasDoubleJump && !going && player != null && !player.InputLocked && !PauseMenu.BlocksInput && !RestMenu.BlocksPause
                   && Time.unscaledTime >= blockedUntil;
        if (prompt != null)
        {
            if (player != null) prompt.transform.position = OnScreen(player.transform.position + Vector3.up * promptHeight);
            prompt.alpha = Mathf.MoveTowards(prompt.alpha, can ? 1f : 0f, fadeSpeed * Time.unscaledDeltaTime);
        }
        if (can && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) Go();
    }

    // Keep the whole line inside the view (by a wall the knight is at the screen's edge)
    private Vector3 OnScreen(Vector3 at)
    {
        var cam = Camera.main;
        if (cam == null) return at;
        float half = prompt.preferredWidth * 0.5f + 0.3f;
        float view = cam.orthographicSize * cam.aspect;
        at.x = Mathf.Clamp(at.x, cam.transform.position.x - view + half, cam.transform.position.x + view - half);
        return at;
    }

    private void Go()
    {
        going = true;
        player.InputLocked = true;
        if (player.TryGetComponent(out Health health)) health.Immune = true;
        PlayerCarry.Store(player.gameObject);
        if (bringBackProgress) PlayerExperience.RestoreStash();
        else if (player.TryGetComponent(out PlayerExperience experience)) experience.SaveProgress();
        SceneEntry.Use(entryId);
        SceneFader.LoadScene(sceneName);
    }
}
