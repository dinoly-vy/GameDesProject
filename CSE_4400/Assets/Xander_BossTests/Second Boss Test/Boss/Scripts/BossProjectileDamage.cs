using UnityEngine;

public class BossProjectileDamage : MonoBehaviour
{
    [SerializeField] private int damage = 1;

    private bool hasHitPlayer;

    private void OnEnable()
    {
        hasHitPlayer = false;
    }
    public void SetDamage(int amount)
    {
        damage = amount;
    }
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHitPlayer) return;

        Health playerHealth = other.GetComponentInParent<Health>();

        // Only the player: the boss has a Health too in Albert's project, and its own slash must not hit it
        if (playerHealth != null && playerHealth.CompareTag("Player"))
        {
            hasHitPlayer = true;
            playerHealth.TakeDamage(damage, transform.position);
        }
    }
}