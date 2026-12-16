using UnityEngine;

// Temporary run progression for Demo 1.0. Kept across scene transfers in one play session.
// This flag is NOT yet serialized into save files; a future release should add it to PlayerSnapshot.
public static class DemoDungeonFlowState
{
    public static bool GoblinBossCleared { get; private set; }

    public static void MarkGoblinBossCleared() => GoblinBossCleared = true;

    public static void ResetRun() => GoblinBossCleared = false;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetForPlayMode() => ResetRun();
}
