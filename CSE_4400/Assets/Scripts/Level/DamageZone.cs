using UnityEngine;

// Hazard (thorns, poison): hurts the player while they overlap its trigger collider.
// The player's invulnerability window stops it hitting every frame.
[RequireComponent(typeof(Collider2D))]
public class DamageZone : MonoBehaviour
{
    // Damage per hit
    [SerializeField] private int damage = 1;

    private void Reset()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        var health = other.GetComponentInParent<Health>();
        if (health != null) health.TakeDamage(damage, transform.position);
    }
}
