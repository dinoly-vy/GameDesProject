using UnityEngine;

// Health and heal charges carried through a scene transition, so walking into the next level doesn't heal the knight
// (only a rest spot does). Kept as health *missing*, so a room with its own level (a boss arena) still works.
// A respawn, a new game and loading a save don't store anything: those start full.
public static class PlayerCarry
{
    private static bool stored;
    private static int missingHealth, healCharges;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Clear() => stored = false;

    // Leaving a level: remember how hurt he is
    public static void Store(GameObject player)
    {
        if (player == null || !player.TryGetComponent(out Health health) || !player.TryGetComponent(out PlayerController controller)) return;
        missingHealth = Mathf.Max(0, health.Max - health.Current);
        healCharges = controller.HealCharges;
        stored = true;
    }

    // The next level's player, once its level stats (max health) are in place
    public static void Apply(Health health, PlayerController controller)
    {
        if (!stored) return;
        stored = false;
        health.SetMissing(missingHealth);
        controller.SetHealCharges(healCharges);
    }
}
