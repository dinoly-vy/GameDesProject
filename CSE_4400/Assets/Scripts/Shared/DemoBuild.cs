// The presentation build (Tools > Build > Demo sets DEMO_BUILD): shorter boss fights and a way from the first boss to the caves
public static class DemoBuild
{
#if DEMO_BUILD
    public static bool On = true;
#else
    // (an MCP test can set this in Play mode to try the demo extras in the Editor)
    public static bool On = false;
#endif

    // Bosses keep this share of their health in the demo (Albert: too beefy for a 5-minute demo)
    public const float BossHealthScale = 0.6f;
}
