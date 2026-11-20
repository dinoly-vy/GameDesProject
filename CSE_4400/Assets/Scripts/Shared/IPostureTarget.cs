// What kind of hit wore down an enemy's posture
public enum PostureHit { Sword, Reflect }

// An enemy with a posture meter (the Crimson Reaper): the player's sword and reflected projectiles report their hits
// here, and the boss posture bar under the health bar reads it
public interface IPostureTarget
{
    // Remaining posture, 1 = full, 0 = broken (while broken: how far it has recovered)
    float PostureFraction { get; }
    bool PostureBroken { get; }

    void TakePosture(PostureHit hit);
}
