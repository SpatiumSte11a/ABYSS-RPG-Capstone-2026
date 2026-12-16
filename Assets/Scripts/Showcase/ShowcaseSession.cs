using System;
using UnityEngine;
using UnityEngine.SceneManagement;

// Demo state is independent of scene transfers and never persisted to disk.
public static class ShowcaseSession
{
    private static bool requested;
    public static bool HubInitialized { get; private set; }
    public static bool IsShowcaseScene(string name) => name == "Showcase" ||
        name == "Showcase_SlimeForest" || name == "Showcase_Goblins" ||
        name == "Showcase_Skeletons" || name == "Showcase_Golems" || name == "Showcase_Desert";
    public static bool IsActive => IsShowcaseScene(SceneManager.GetActiveScene().name) ||
        (requested && SceneManager.GetActiveScene().name.StartsWith("Prologue_", StringComparison.Ordinal));

    // Menu integration: call once when the Demo adventure actually starts, after
    // ordinary new-game initialization and before loading the selected prologue.
    // This does not clear the selected class or player snapshot.
    public static void BeginDemo() { requested = true; HubInitialized = false; }
    public static void MarkHubInitialized() { requested = true; HubInitialized = true; }
    public static void EndDemo() { requested = false; HubInitialized = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        EndDemo();
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive && scene != SceneManager.GetActiveScene()) return;
        if (IsShowcaseScene(scene.name)) { requested = true; return; }
        if (!scene.name.StartsWith("Prologue_", StringComparison.Ordinal)) EndDemo();
    }

    // Uses the same in-memory transfer snapshot as ordinary ScenePortal.
    public static bool ReturnAfterDeath()
    {
        if (!IsShowcaseScene(SceneManager.GetActiveScene().name) ||
            !Application.CanStreamedLevelBeLoaded("Showcase")) return false;
        var player = UnityEngine.Object.FindFirstObjectByType<PlayerController>();
        if (player == null || !player.TryGetComponent(out PlayerPersistence persistence) || !persistence.IsRestored)
            return false;
        if (PlayerSession.IsTransferring) return true;
        try
        {
            PlayerSnapshot snapshot = persistence.Capture();
            snapshot.Health = int.MaxValue;
            snapshot.Mana = int.MaxValue;
            PlayerSession.BeginTransfer(snapshot);
            ScenePortal.SetPendingSpawnId("Start");
            Time.timeScale = 1f;
            Abyss.UI.SceneFader.LoadScene("Showcase");
            return true;
        }
        catch (Exception ex)
        {
            Debug.LogError("[Showcase] Cannot return after death: " + ex);
            return false;
        }
    }
}
