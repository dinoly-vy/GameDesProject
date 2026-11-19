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

        if (playerHealth != null)
        {
            hasHitPlayer = true;
            playerHealth.TakeDamage(damage, transform.position);
        }
    }
}