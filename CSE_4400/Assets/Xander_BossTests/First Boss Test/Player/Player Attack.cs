using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerAttack : MonoBehaviour
{
    public GameObject attackEffect;
    public Transform attackPoint;
    public float damage = 10f;

    void Update()
    {
        if (Keyboard.current.fKey.wasPressedThisFrame)
        {
            Instantiate(attackEffect, attackPoint.position, attackPoint.rotation);

            FirstBossHealth bossHealth = FindAnyObjectByType<FirstBossHealth>();

            if (bossHealth != null)
            {
                bossHealth.TakeDamage(damage);
            }
        }
    }
}