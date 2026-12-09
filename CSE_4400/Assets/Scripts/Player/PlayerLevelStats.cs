using UnityEngine;

// What each level-up gives the player. Lives on the Player next to PlayerExperience.
[RequireComponent(typeof(PlayerExperience), typeof(Health), typeof(PlayerController))]
public class PlayerLevelStats : MonoBehaviour
{
    // Added to every sword hit per level gained
    [SerializeField] private int damagePerLevel = 1;

    // Added to max health per level gained (and healed by the same amount)
    [SerializeField] private int healthPerLevel = 1;

    private Health health;
    private PlayerController controller;

    private void Awake()
    {
        health = GetComponent<Health>();
        controller = GetComponent<PlayerController>();
        GetComponent<PlayerExperience>().LeveledUp += OnLeveledUp;
    }

    // Starting above level 1 (carried over from a respawn, or set in the Inspector): grant those levels' stats
    private void Start()
    {
        int levelsGained = GetComponent<PlayerExperience>().Level - 1;
        for (int i = 0; i < levelsGained; i++) OnLeveledUp(i + 2);
        // Then any damage carried in from the last level (after max health is final)
        PlayerCarry.Apply(health, controller);
    }

    private void OnLeveledUp(int newLevel)
    {
        controller.AddDamageBonus(damagePerLevel);
        health.AddMaxHealth(healthPerLevel);
    }
}
