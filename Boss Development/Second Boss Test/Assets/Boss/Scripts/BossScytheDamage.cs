using UnityEngine;

public class BossScytheDamage : MonoBehaviour
{
    [SerializeField] private int damage = 1;

    private Collider2D hitbox;
    private bool hasHitPlayer;

    private void Awake()
    {
        hitbox = GetComponent<Collider2D>();
    }

    public void SetHitboxActive(bool active)
    {
        hasHitPlayer = false;
        hitbox.enabled = active;
        Debug.Log("Scythe hitbox active: " + active);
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