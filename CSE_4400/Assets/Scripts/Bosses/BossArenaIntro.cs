using System.Collections;
using UnityEngine;

// The boss arena's opening, read top to bottom like a cutscene: the player drops in through the hole in the
// ceiling with the controls off, the boss bursts out of its aura, the health bar fills up, then the fight starts.
public class BossArenaIntro : MonoBehaviour
{
    // Found in the scene if left empty
    [SerializeField] private ArchDemonBoss boss;
    [SerializeField] private BossHealthBar healthBar;

    // The player waits where it's placed in the scene (above the ceiling hole) and is let go
    // once the screen has faded in this far (1 = black, 0 = clear)
    [SerializeField, Range(0f, 1f)] private float dropAtDarkness = 0.5f;

    // Seconds after landing before the boss starts to appear
    [SerializeField] private float bossDelay = 1.5f;

    // Invisible lid that closes the ceiling hole once the player is down
    [SerializeField] private Collider2D ceilingCap;

    // Said after the boss's entrance, before its health bar fills (Evely's BossEncounter1); empty = nothing
    [SerializeField] private Conversation beforeFight;

    private IEnumerator Start()
    {
        if (boss == null) boss = FindFirstObjectByType<ArchDemonBoss>();
        if (healthBar == null) healthBar = FindFirstObjectByType<BossHealthBar>();
        var player = GameObject.FindWithTag("Player");
        var controller = player.GetComponent<PlayerController>();
        var body = player.GetComponent<Rigidbody2D>();

        // Hold the player above the ceiling, controls off, while the screen fades in
        controller.InputLocked = true;
        if (ceilingCap != null) ceilingCap.enabled = false;
        body.simulated = false;
        yield return new WaitUntil(() => SceneFader.Darkness <= dropAtDarkness);

        // Drop straight down and wait until he's standing on the floor
        body.simulated = true;
        yield return new WaitForFixedUpdate();
        yield return new WaitUntil(() => controller.IsGrounded);
        if (ceilingCap != null) ceilingCap.enabled = true;

        // The boss appears inside its aura and bursts out, then its health bar fills up
        // (the camera holds halfway between them, so both are in view on any screen shape)
        var follow = FindFirstObjectByType<CameraFollow>();
        if (follow != null && boss != null)
            follow.LockAt(new Vector2((player.transform.position.x + boss.transform.position.x) * 0.5f, player.transform.position.y + follow.Offset.y));
        yield return new WaitForSeconds(bossDelay);
        if (boss != null) yield return boss.Entrance();
        yield return DialogueBox.Play(beforeFight);
        if (healthBar != null) yield return healthBar.PlayIntro();

        // Fight!
        if (follow != null) follow.Unlock();
        if (boss != null) boss.StartFight();
        controller.InputLocked = false;

        // Beaten: the way back up through the ceiling opens
        if (boss == null) yield break;
        yield return new WaitUntil(() => boss == null || boss.IsDead);
        if (ceilingCap != null) ceilingCap.enabled = false;
    }
}
