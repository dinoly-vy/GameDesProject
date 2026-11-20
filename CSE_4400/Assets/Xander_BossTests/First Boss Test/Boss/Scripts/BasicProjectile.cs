using UnityEngine;

public class BasicProjectile : MonoBehaviour
{
    public float speed = 5f;
    public float damage = 10f;
    private Vector3 direction;
    private Transform player;

    void Start()
    {
        player = GameObject.Find("Player").transform;

        direction = (player.position - transform.position).normalized;

        if (direction.x < 0)
        {
            transform.localScale = new Vector3(-Mathf.Abs(transform.localScale.x), transform.localScale.y, transform.localScale.z);
        }
    }

    void Update()
    {
        transform.position += direction * speed * Time.deltaTime;

        if (Vector3.Distance(transform.position, player.position) < 0.5f)
        {
            PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();

            if (playerHealth != null)
            {
                playerHealth.TakeDamage(damage);
            }

            Destroy(gameObject);
        }
    }
}