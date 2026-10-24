using System;
using UnityEngine;

// The player's level and XP toward the next level.
public class PlayerExperience : MonoBehaviour
{
    // XP needed for level 1 -> 2; each level after that needs this much more than the last
    [SerializeField] private int xpPerLevel = 10;

    // Serialized so they can be dragged in the Inspector during Play mode for testing
    [SerializeField, Min(1)] private int level = 1;
    [SerializeField, Min(0)] private int xp;

    public int Level => level;
    public int XpToNextLevel => xpPerLevel * level;
    public float Progress => Mathf.Clamp01((float)xp / XpToNextLevel);

    // Fired once per level gained, with the new level
    public event Action<int> LeveledUp;

    // Progress carried into the next scene load: a respawn reload or a scene transition (-1 = nothing saved)
    private static int savedLevel = -1, savedXp;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearSaved() => savedLevel = -1;

    public void SaveProgress()
    {
        savedLevel = level;
        savedXp = xp;
    }

    private void Awake()
    {
        if (savedLevel < 1) return;
        level = savedLevel;
        xp = savedXp;
        savedLevel = -1;
    }

    // Add XP, rolling over into as many level-ups as it pays for
    public void AddXp(int amount)
    {
        xp += amount;
        while (xp >= XpToNextLevel)
        {
            xp -= XpToNextLevel;
            level++;
            LeveledUp?.Invoke(level);
        }
    }
}
