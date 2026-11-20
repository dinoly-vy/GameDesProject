using UnityEngine;
using System.Collections;

public class SwordTrapAttack : MonoBehaviour
{
    public GameObject swordPrefab;
    public Transform player;

    public float circleRadius = 3f;
    public float moveInDistance = 1.5f;
    public float moveSpeed = 3f;
    public float pauseTime = 1f;
    public float finalMoveSpeed = 8f;
    public float damage = 10f;
    public float playerHitRadius = 0.8f;
    private bool attackStarted = false;

    public void StartSwordTrap()
    {
        if (!attackStarted)
        {
            attackStarted = true;
            StartCoroutine(SwordTrapSequence());
        }
    }

    IEnumerator SwordTrapSequence()
    {
        Vector3 targetPosition = player.position;
        GameObject[] swords = new GameObject[4];

        for (int i = 0; i < 4; i++)
        {
            float angle = i * 90f * Mathf.Deg2Rad;

            Vector3 offset = new Vector3(
                Mathf.Cos(angle),
                Mathf.Sin(angle),
                0f
            ) * circleRadius;

            swords[i] = Instantiate(
                swordPrefab,
                targetPosition + offset,
                Quaternion.identity
            );

            Vector2 direction = (targetPosition - swords[i].transform.position).normalized;
            float rotation = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            swords[i].transform.rotation = Quaternion.Euler(0f, 0f, rotation);
        }

        Vector3[] pausePositions = new Vector3[4];

        for (int i = 0; i < 4; i++)
        {
            Vector3 direction = (targetPosition - swords[i].transform.position).normalized;
            pausePositions[i] = targetPosition - direction * moveInDistance;
        }

        bool moving = true;

        while (moving)
        {
            moving = false;

            for (int i = 0; i < 4; i++)
            {
                swords[i].transform.position = Vector3.MoveTowards(
                    swords[i].transform.position,
                    pausePositions[i],
                    moveSpeed * Time.deltaTime
                );

                if (Vector3.Distance(swords[i].transform.position, pausePositions[i]) > 0.02f)
                {
                    moving = true;
                }
            }

            yield return null;
        }

        yield return new WaitForSeconds(pauseTime);
        bool playerDamaged = false;
        moving = true;

        while (moving)
        {
            moving = false;

            for (int i = 0; i < 4; i++)
            {
                swords[i].transform.position = Vector3.MoveTowards(
                    swords[i].transform.position,
                    targetPosition,
                    finalMoveSpeed * Time.deltaTime
                );

                if (!playerDamaged &&
                    Vector3.Distance(swords[i].transform.position, player.position) < playerHitRadius)
                {
                    PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();

                    if (playerHealth != null)
                    {
                        playerHealth.TakeDamage(damage);
                        playerDamaged = true;
                    }
                }

                if (Vector3.Distance(swords[i].transform.position, targetPosition) > 0.02f)
                {
                    moving = true;
                }
            }

            yield return null;
        }

        for (int i = 0; i < 4; i++)
        {
            Destroy(swords[i]);
        }

        attackStarted = false;
    }
}