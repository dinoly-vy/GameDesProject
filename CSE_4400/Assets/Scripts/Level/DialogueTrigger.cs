using System.Collections;
using UnityEngine;

// An area that starts a conversation when the knight walks into it (or is standing in it when the scene starts).
// Waits for the screen to finish fading in first. The conversation's own playOnce decides whether it repeats.
[RequireComponent(typeof(Collider2D))]
public class DialogueTrigger : MonoBehaviour
{
    [SerializeField] private Conversation conversation;

    // Seconds to wait after he enters (and after the fade-in) before the box opens
    [SerializeField] private float delay = 0.3f;

    private bool running;

    private void Awake() => GetComponent<Collider2D>().isTrigger = true;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (running || !other.CompareTag("Player")) return;
        if (conversation == null || (conversation.playOnce && DialogueBox.Seen(conversation))) return;
        StartCoroutine(PlayWhenReady(other.GetComponent<Health>()));
    }

    private IEnumerator PlayWhenReady(Health health)
    {
        running = true;
        yield return new WaitUntil(() => SceneFader.Darkness <= 0.05f);
        yield return new WaitForSeconds(delay);
        if (health == null || !health.IsDead) yield return DialogueBox.Play(conversation);
        running = false;
    }

    // The area in the Scene view
    private void OnDrawGizmos()
    {
        var box = GetComponent<BoxCollider2D>();
        if (box == null) return;
        Gizmos.color = new Color(0.95f, 0.8f, 0.4f, 0.5f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.offset, box.size);
    }
}
