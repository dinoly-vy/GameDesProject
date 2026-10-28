using UnityEngine;

public class VerticalLightningDamage : MonoBehaviour
{
    public float damage = 10f;
    
    private bool hasHit = false;

    void Start()
    {

    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit)
        {
            return;
        }

        if (other.gameObject.name == "Player")
        {
            PlayerHealth playerHealth = other.GetComponent<PlayerHealth>();

            if (playerHealth != null)
            {
                playerHealth.TakeDamage(damage);
                hasHit = true;
            }
        }
    }
}