using UnityEngine;

// Trigger area that takes the player to another scene (e.g. the hole at the end of MossyLevel drops into the boss arena).
// Switches the controls off, fades to black and loads the scene.
[RequireComponent(typeof(Collider2D))]
public class SceneTransition : MonoBehaviour
{
    // Scene to load; it must be in File > Build Settings
    [SerializeField] private string sceneName = "BossArena";

    // Keep the player's level and XP; off = the next scene's Player keeps its own level
    [SerializeField] private bool carryProgress = true;

    private bool triggered;

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Only once, and only for the player
        if (triggered || !other.CompareTag("Player")) return;
        triggered = true;

        // No steering and no damage on the way down
        if (other.TryGetComponent(out PlayerController controller)) controller.InputLocked = true;
        if (other.TryGetComponent(out Health health)) health.Immune = true;
        if (carryProgress && other.TryGetComponent(out PlayerExperience experience)) experience.SaveProgress();

        SceneFader.LoadScene(sceneName);
    }

    // Show the trigger area in the Scene view
    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider2D>();
        if (box == null) return;
        Gizmos.color = new Color(0.3f, 0.8f, 1f, 0.8f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.offset, box.size);
    }
}
