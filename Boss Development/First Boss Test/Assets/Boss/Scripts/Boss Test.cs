using UnityEngine;
using System.Collections;
public class BossTest : MonoBehaviour
{
    private Animator animator;

    public float attackCooldown = 2f;
    public float attackRadius = 8f;
    private float attackTimer = 0f;

    public GameObject projectilePrefab;
    public Transform projectileSpawnPoint;
    public Transform bossCenterPoint;
    public GameObject teleportEffect;
    public GameObject phase2Sigil;
    public GameObject phase2Projectile;
    public Transform phase2AttackPointLeft;
    public Transform phase2AttackPointRight;
    public Transform phase2DestinationLeft;
    public Transform phase2DestinationRight;
    public Transform player;
    public GameObject bossCastVFX;
    public VerticalLightningAttack verticalLightningAttack;
    public SwordTrapAttack swordTrapAttack;
    private bool phaseThreeStarted = false;
    private bool laserPhaseActive = false;
    private bool swordAttackActive = false;
    void Start()
    {
        animator = GetComponent<Animator>();
    }

    void Update()
    {
        if (player.position.x < transform.position.x)
        {
            transform.localScale = new Vector3(-1.5f, 1.5f, 1f);
        }
        else
        {
            transform.localScale = new Vector3(1.5f, 1.5f, 1f);
        }

        if (!phaseThreeStarted)
        {
            attackTimer += Time.deltaTime;

            if (Vector3.Distance(transform.position, player.position) <= attackRadius)
            {
                if (attackTimer >= attackCooldown)
                {
                    animator.SetTrigger("Attack");

                    Instantiate(projectilePrefab, projectileSpawnPoint.position, projectileSpawnPoint.rotation);

                    attackTimer = 0f;
                }
            }
        }
    }
    public void StartPhaseTwo()
    {
        Instantiate(teleportEffect,transform.position,transform.rotation);

        transform.position = bossCenterPoint.position;

        Instantiate(teleportEffect, transform.position + new Vector3(0f, -0.4f, 0f), transform.rotation);

        StartCoroutine(PhaseTwoAttack());
    }
    public void StartPhaseThree()
    {
        phaseThreeStarted = true;

        StopAllCoroutines();

        StartCoroutine(PhaseThreeAttack());
    }

    IEnumerator PhaseTwoAttack()
    {
        while (true)
        {
            yield return new WaitForSeconds(4f);

            bool useLeft = Random.value < 0.5f;

            if (useLeft)
            {
                GameObject sigil = Instantiate(
                    phase2Sigil,
                    phase2AttackPointLeft.position,
                    phase2AttackPointLeft.rotation
                );

                yield return new WaitForSeconds(3f);

                Destroy(sigil);

                GameObject projectile = Instantiate(
                    phase2Projectile,
                    phase2AttackPointLeft.position,
                    phase2AttackPointLeft.rotation
                );

                projectile.GetComponent<Phase2Projectile>().Setup(
                    phase2DestinationLeft.position
                );
            }
            else
            {
                GameObject sigil = Instantiate(
                    phase2Sigil,
                    phase2AttackPointRight.position,
                    phase2AttackPointRight.rotation
                );

                yield return new WaitForSeconds(3f);

                Destroy(sigil);

                GameObject projectile = Instantiate(
                    phase2Projectile,
                    phase2AttackPointRight.position,
                    phase2AttackPointRight.rotation
                );

                projectile.GetComponent<Phase2Projectile>().Setup(
                    phase2DestinationRight.position
                );
            }
        }
    }
    IEnumerator PhaseThreeAttack()
    {
        while (true)
        {
            // Fire three purple projectiles.
            for (int i = 0; i < 3; i++)
            {
                animator.SetTrigger("Attack");

                Instantiate(
                    projectilePrefab,
                    projectileSpawnPoint.position,
                    projectileSpawnPoint.rotation
                );

                yield return new WaitForSeconds(attackCooldown);
            }

            // Choose the next attack branch.
            bool useLaser = Random.value < 0.5f;

            if (useLaser)
            {
                laserPhaseActive = true;

                float laserTimer = 0f;

                while (laserTimer < 10f)
                {
                    verticalLightningAttack.StartLightningAttack();

                    yield return new WaitForSeconds(4f);

                    laserTimer += 4f;
                }

                laserPhaseActive = false;
            }
            else
            {
                swordAttackActive = true;

                swordTrapAttack.StartSwordTrap();

                yield return new WaitForSeconds(
                    (3f - 1.5f) / 3f + 1f + 3f / 8f + 0.5f
                );

                swordAttackActive = false;
            }
        }
    }
    void OnDrawGizmosSelected()
    {
        Gizmos.DrawWireSphere(transform.position, attackRadius);
    }
}