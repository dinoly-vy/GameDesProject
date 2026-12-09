using UnityEngine;

// Trigger area that takes the player to another scene (a hole in the wall or in the floor).
// Switches the controls off, fades to black and loads the scene; the player comes in at the named SceneEntry there.
[RequireComponent(typeof(Collider2D))]
public class SceneTransition : MonoBehaviour
{
    // Scene to load; it must be in File > Build Settings
    [SerializeField] private string sceneName = "BossArena";

    // SceneEntry id to arrive at ("" = the scene's own start spot)
    [SerializeField] private string entryId = "";

    // Keep the player's level and XP; off = the next scene's Player keeps its own level (a boss room tuned for one),
    // and the real progress is put aside until a transition with bringBackProgress
    [SerializeField] private bool carryProgress = true;
    [SerializeField] private bool bringBackProgress;

    // Going up and out: hold the player where he is, or he'd fall back into view during the fade
    [SerializeField] private bool freezeOnExit;

    private bool triggered;

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Only once, and only for the player (not while he's still walking in through an entry)
        if (triggered || !other.CompareTag("Player")) return;
        var controller = other.GetComponent<PlayerController>();
        if (controller != null && controller.InputLocked) return;
        triggered = true;

        // No steering and no damage on the way; he keeps walking out of the screen
        var body = other.attachedRigidbody;
        if (controller != null)
        {
            controller.InputLocked = true;
            if (body != null && Mathf.Abs(body.linearVelocity.x) > 1f) controller.ScriptedMove = Mathf.Sign(body.linearVelocity.x);
        }
        if (freezeOnExit && body != null) body.simulated = false;
        if (other.TryGetComponent(out Health health)) health.Immune = true;
        PlayerCarry.Store(other.gameObject);

        if (bringBackProgress) PlayerExperience.RestoreStash();
        else if (other.TryGetComponent(out PlayerExperience experience))
        {
            if (carryProgress) experience.SaveProgress();
            else experience.Stash();
        }

        SceneEntry.Use(entryId);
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
