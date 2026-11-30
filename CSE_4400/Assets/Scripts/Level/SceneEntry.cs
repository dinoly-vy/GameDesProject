using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Where the player stands when arriving from another scene: a SceneTransition names the entry's id, and after the load the
// player is put here, on the ground, while the screen is still black. No id = the scene's own start spot.
// A respawn brings the player back to the entry he last used in that scene.
public class SceneEntry : MonoBehaviour
{
    [SerializeField] private string id = "left";

    // Which way he faces (-1 left, 1 right)
    [SerializeField] private int direction = 1;

    // Falls in from here (in the air, e.g. down a shaft) instead of standing: he's held until the screen has faded in far
    // enough to see it
    [SerializeField] private bool fallIn;
    private const float fallAtDarkness = 0.5f;

    // Nothing can hurt him while the screen is black, or for this long after he has control
    private const float safeTime = 1f;

    // Controls come back once the screen has faded in this far (1 = black, 0 = clear)
    private const float controlAtDarkness = 0.7f;

    // The id the next scene should use; and the one used in the current scene (for respawns)
    private static string pending, usedId, usedScene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Setup()
    {
        pending = usedId = usedScene = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    // Called by a transition just before it loads its scene ("" = the start spot)
    public static void Use(string entryId) => pending = entryId;

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        string wanted = pending ?? (scene.name == usedScene ? usedId : null);
        pending = null;
        usedScene = scene.name;
        usedId = wanted;
        if (string.IsNullOrEmpty(wanted)) return;

        foreach (var entry in FindObjectsByType<SceneEntry>(FindObjectsSortMode.None))
            if (entry.id == wanted) { entry.StartCoroutine(entry.Arrive()); return; }
    }

    private IEnumerator Arrive()
    {
        var player = GameObject.FindWithTag("Player");
        if (player == null) yield break;
        var controller = player.GetComponent<PlayerController>();
        var body = player.GetComponent<Rigidbody2D>();
        controller.InputLocked = true;
        body.simulated = false;

        // One frame first (the screen is black): the backdrop layers record the camera at the scene's own start, then
        // the player and the camera move here together
        yield return null;
        var health = player.GetComponent<Health>();
        if (health != null) health.Immune = true;
        player.transform.position = fallIn ? transform.position : Standing();
        body.position = player.transform.position;
        body.linearVelocity = Vector2.zero;
        body.simulated = !fallIn;
        controller.Face(direction);
        var follow = FindFirstObjectByType<CameraFollow>();
        if (follow != null) follow.Snap();

        yield return new WaitUntil(() => SceneFader.Darkness <= (fallIn ? fallAtDarkness : controlAtDarkness));
        body.simulated = true;
        controller.InputLocked = false;
        yield return new WaitForSeconds(safeTime);
        if (health != null) health.Immune = false;
    }

    // This spot, put down on the ground below it
    private Vector3 Standing()
    {
        var hit = Physics2D.Raycast((Vector2)transform.position + Vector2.up * 0.5f, Vector2.down, 4f, LayerMask.GetMask("Ground"));
        return hit.collider != null ? new Vector3(transform.position.x, hit.point.y + 0.02f, 0f) : transform.position;
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.4f, 1f, 0.5f, 0.9f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * 0.6f, new Vector3(0.6f, 1.2f, 0f));
        Gizmos.DrawLine(transform.position + Vector3.up * 0.6f, transform.position + new Vector3(direction * 1f, 0.6f, 0f));
    }
}
