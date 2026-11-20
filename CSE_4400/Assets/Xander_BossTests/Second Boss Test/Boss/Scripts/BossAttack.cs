using System.Collections;
using UnityEngine;

public class BossAttack : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform player;
    [SerializeField] private PlayerController playerController;
    [SerializeField] private Animator animator;
    [SerializeField] private Rigidbody2D rb;
    [SerializeField] private Animator slashScytheAnimator;
    [SerializeField] private Animator parryScytheAnimator;
    [SerializeField] private BossScytheDamage scytheDamage;
    [SerializeField] private float scytheDamageTime = 0.3f;
    [SerializeField] private Animator flashAnimator;
    [SerializeField] private Animator parryIndicatorAnimator;
    [SerializeField] private Animator slashProjectileAnimator;

    [SerializeField] private Rigidbody2D slashProjectileRb;
    [SerializeField] private Transform slashSpawnPoint;

    [Header("Attack Settings")]
    [SerializeField] private float intermissionTime = 3f;
    [SerializeField] private float dashSpeed = 12f;
    [SerializeField] private float dashStopDistance = 1.5f;
    // Longest a dash may last (seconds), and how long it may be stopped by a wall/body before it gives up
    [SerializeField] private float maxDashTime = 1.5f;
    [SerializeField] private float dashBlockedTime = 0.1f;
    [SerializeField] private float slashWarningTime = 0.25f;
    [SerializeField] private float slashProjectileSpeed = 8f;
    [SerializeField] private float slashProjectileDuration = 2f;
    [SerializeField] private int slashProjectileDamage = 1;
    [SerializeField] private float parryWindow = 1f;
    [SerializeField] private float stunDuration = 2f;
    [SerializeField] private float parryAnimationRaiseTime = 0.3f;
    [SerializeField] private float parryAnimationFinishTime = 0.3f;
    [SerializeField] private SpriteRenderer bossSpriteRenderer;
    private bool isAttacking;

    private void Start()
    {
        StartCoroutine(AttackLoop());
    }
    private void Update()
    {
        if (!isAttacking)
        {
            bossSpriteRenderer.flipX = player.position.x > transform.position.x;
        }
    }
    private IEnumerator AttackLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(intermissionTime);

            if (isAttacking)
                continue;

            int selectedAttack = Random.Range(0, 2);

            if (selectedAttack == 0)
            {
                // Wait until the player is grounded before starting the dash.
                while (!playerController.IsGrounded)
                {
                    yield return null;
                }

                yield return StartCoroutine(ScytheDashAttack());
            }
            else
            {
                yield return StartCoroutine(CurvedSlashAttack());
            }
        }
    }
    private IEnumerator ScytheDashAttack()
    {
        isAttacking = true;
        bool facingRight = player.position.x > transform.position.x;

        bossSpriteRenderer.flipX = facingRight;
        //flips scythe axis based on the direction the boss is facing
        slashScytheAnimator.GetComponent<SpriteRenderer>().flipX = facingRight;
        parryScytheAnimator.GetComponent<SpriteRenderer>().flipX = facingRight;
        Vector2 direction = ((Vector2)player.position - rb.position).normalized;
        bossSpriteRenderer.flipX = player.position.x > transform.position.x;
        slashScytheAnimator.GetComponent<SpriteRenderer>().flipX = bossSpriteRenderer.flipX;
        parryScytheAnimator.GetComponent<SpriteRenderer>().flipX = bossSpriteRenderer.flipX;
        slashScytheAnimator.GetComponent<SpriteRenderer>().flipY = !bossSpriteRenderer.flipX;
        parryScytheAnimator.GetComponent<SpriteRenderer>().flipY = !bossSpriteRenderer.flipX;
        // Adjust the local positions of the scythe and parry indicators based on the boss's facing direction
        Vector3 slashPosition = slashScytheAnimator.transform.localPosition;
        slashPosition.x = bossSpriteRenderer.flipX
            ? Mathf.Abs(slashPosition.x)
            : -Mathf.Abs(slashPosition.x);
        slashScytheAnimator.transform.localPosition = slashPosition;
        // Adjust the local positions of the scythe and parry indicators based on the boss's facing direction
        Vector3 parryPosition = parryScytheAnimator.transform.localPosition;
        parryPosition.x = bossSpriteRenderer.flipX
            ? Mathf.Abs(parryPosition.x)
            : -Mathf.Abs(parryPosition.x);
        parryScytheAnimator.transform.localPosition = parryPosition;
        // Adjust the local positions of the scythe and parry indicators based on the boss's facing direction
        Vector3 indicatorPosition = parryIndicatorAnimator.transform.localPosition;
        indicatorPosition.x = bossSpriteRenderer.flipX
            ? Mathf.Abs(indicatorPosition.x)
            : -Mathf.Abs(indicatorPosition.x);
        parryIndicatorAnimator.transform.localPosition = indicatorPosition;
        // Start the dash attack. It keeps the direction it started in, and stops near the player, once the player is
        // behind it (rolled or jumped past), when something blocks it (a wall, the player's body) or after maxDashTime,
        // so it can never get stuck dashing into a wall forever.
        float dashSide = direction.x >= 0f ? 1f : -1f;
        float dashTimer = 0f, blockedTimer = 0f, lastX = rb.position.x;
        while (Vector2.Distance(rb.position, player.position) > dashStopDistance)
        {
            bool playerBehind = (player.position.x - rb.position.x) * dashSide <= 0f;
            if (playerBehind || dashTimer >= maxDashTime || blockedTimer >= dashBlockedTime) break;

            rb.MovePosition(rb.position + direction * dashSpeed * Time.fixedDeltaTime);
            yield return new WaitForFixedUpdate();

            dashTimer += Time.fixedDeltaTime;
            blockedTimer = Mathf.Abs(rb.position.x - lastX) < 0.01f ? blockedTimer + Time.fixedDeltaTime : 0f;
            lastX = rb.position.x;
        }

        rb.linearVelocity = Vector2.zero;
        // Switch to the parry scythe and play the parry animation
        slashScytheAnimator.gameObject.SetActive(false);
        parryScytheAnimator.gameObject.SetActive(true);

        parryScytheAnimator.Play("Scythe Parry");

        yield return new WaitForSeconds(parryAnimationRaiseTime);
        // Check for parry input within the parry window
        float parryTimer = 0f;
        bool parrySuccessful = false;
        parryIndicatorAnimator.gameObject.SetActive(true);
        // Wait for the player to parry within the parry window
        while (parryTimer < parryWindow)
        {
            if (playerController.IsParrying)
            {
                parrySuccessful = true;
                break;
            }

            parryTimer += Time.deltaTime;
            yield return null;
        }
        // Hide the parry indicator after the parry window
        parryIndicatorAnimator.gameObject.SetActive(false);
        // If the parry was successful, stun the boss and end the attack
        if (parrySuccessful)
        {
            rb.linearVelocity = Vector2.zero;

            parryScytheAnimator.gameObject.SetActive(false);
            slashScytheAnimator.gameObject.SetActive(true);

            yield return StartCoroutine(StunBoss());

            isAttacking = false;
            yield break;
        }
        // If the parry was not successful, continue with the scythe swing
        yield return new WaitForSeconds(parryAnimationFinishTime);

        // Play the actual scythe swing
        parryScytheAnimator.Play("Scythe Swing", 0, 0f);

        yield return null;
        // Enable the scythe hitbox for the duration of the swing
        scytheDamage.SetHitboxActive(true);
        yield return new WaitForSeconds(scytheDamageTime);
        scytheDamage.SetHitboxActive(false);

        // Return to the normal scythe
        parryScytheAnimator.gameObject.SetActive(false);
        slashScytheAnimator.gameObject.SetActive(true);

        isAttacking = false;
    }
    // Stun the boss for a specified duration
    private IEnumerator StunBoss()
    {
        rb.linearVelocity = Vector2.zero;

        yield return new WaitForSeconds(stunDuration);
    }
    // Perform a curved slash attack that spawns a projectile towards the player
    private IEnumerator CurvedSlashAttack()
    {
       isAttacking = true;
        // Determine the direction the boss is facing based on the player's position
        bool facingRight = player.position.x > transform.position.x;

        bossSpriteRenderer.flipX = facingRight;
        //flips scythe axis based on the direction the boss is facing
        slashScytheAnimator.GetComponent<SpriteRenderer>().flipX = facingRight;
        parryScytheAnimator.GetComponent<SpriteRenderer>().flipX = facingRight;
        slashProjectileAnimator.GetComponent<SpriteRenderer>().flipX = !bossSpriteRenderer.flipX;
        // Adjust the local positions of the scythe and parry indicators based on the boss's facing direction
        Vector3 slashPosition = slashScytheAnimator.transform.localPosition;
        slashPosition.x = bossSpriteRenderer.flipX
            ? Mathf.Abs(slashPosition.x)
            : -Mathf.Abs(slashPosition.x);
        slashScytheAnimator.transform.localPosition = slashPosition;
        // Adjust the local positions of the scythe and parry indicators based on the boss's facing direction
        Vector3 parryPosition = parryScytheAnimator.transform.localPosition;
        parryPosition.x = bossSpriteRenderer.flipX
            ? Mathf.Abs(parryPosition.x)
            : -Mathf.Abs(parryPosition.x);
        parryScytheAnimator.transform.localPosition = parryPosition;

        rb.linearVelocity = Vector2.zero;

        Vector3 spawnPosition = slashSpawnPoint.position;
        // Adjust the spawn position based on the boss's facing direction
        if (bossSpriteRenderer.flipX)
        {
            spawnPosition.x = transform.position.x + Mathf.Abs(slashSpawnPoint.localPosition.x);
        }
        else
        {
            spawnPosition.x = transform.position.x - Mathf.Abs(slashSpawnPoint.localPosition.x);
        }
        // Set the position of the flash animator and play the flash animation
        flashAnimator.gameObject.transform.position = spawnPosition;
        flashAnimator.gameObject.SetActive(true);
        flashAnimator.Play("Flash animation");

        yield return new WaitForSeconds(slashWarningTime);

        flashAnimator.gameObject.SetActive(false);
        // Set the position of the slash projectile and reset its velocity
        slashProjectileRb.transform.position = spawnPosition;
        slashProjectileRb.position = spawnPosition;
        slashProjectileRb.linearVelocity = Vector2.zero;
        // Set the damage of the slash projectile
        BossProjectileDamage projectileDamage = slashProjectileRb.GetComponent<BossProjectileDamage>();

        if (projectileDamage != null)
        {
            projectileDamage.SetDamage(slashProjectileDamage);
        }

        slashProjectileAnimator.gameObject.SetActive(true);

        yield return null;

        slashProjectileAnimator.Play("Slash Animation", 0, 0f);
        slashProjectileAnimator.Update(0f);
        Vector2 targetDirection = ((Vector2)player.position - slashProjectileRb.position).normalized;
        // If the target direction is too small, default to the boss's facing direction
        if (targetDirection.sqrMagnitude < 0.0001f)
        {
            targetDirection = bossSpriteRenderer.flipX ? Vector2.left : Vector2.right;
        }

        float elapsedTime = 0f;
        // Move the slash projectile towards the player for the duration of the attack
        while (elapsedTime < slashProjectileDuration)
        {
            slashProjectileRb.MovePosition(
                slashProjectileRb.position + targetDirection * slashProjectileSpeed * Time.fixedDeltaTime
            );

            elapsedTime += Time.fixedDeltaTime;
            yield return new WaitForFixedUpdate();
        }
        slashProjectileAnimator.gameObject.SetActive(false);
        slashProjectileRb.linearVelocity = Vector2.zero;
        isAttacking = false;
    }
}