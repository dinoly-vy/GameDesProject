// What the bottom-of-screen boss bar (BossHealthBar) reads from a boss: the Arch Demon,
// or any other boss that carries a component implementing this (e.g. BossGameLink on Xander's scythe boss)
public interface IBossBar
{
    Health Health { get; }
    bool FightStarted { get; }
    bool IsDead { get; }
    string DisplayName { get; }
}
