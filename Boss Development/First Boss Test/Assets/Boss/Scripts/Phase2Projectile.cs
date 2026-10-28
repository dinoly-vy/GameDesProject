using UnityEngine;

public class Phase2Projectile : MonoBehaviour
{
    public float speed = 5f;
    public float lifetime = 3f;

    private Vector3 direction;
    private Transform player;
    void Start()
    {
        player = GameObject.Find("Player").transform;
    }
    public void Setup(Vector3 target)
    {
        direction = (target - transform.position).normalized;
    }

    void Update()
    {
        transform.position += direction * speed * Time.deltaTime;
       
        if (Vector3.Distance(transform.position, player.position) < 0.8f)
        {
            PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();

            if (playerHealth != null)
            {
                playerHealth.TakeDamage(10f);
            }

            Destroy(gameObject);
        }

        lifetime -= Time.deltaTime;

        if (lifetime <= 0f)
        {
            Destroy(gameObject);
        }
    }
}