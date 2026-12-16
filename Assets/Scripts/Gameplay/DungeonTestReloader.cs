using UnityEngine;
using UnityEngine.SceneManagement;

// Scene-specific dungeon reload service used by the central debug hotkey router.
// This MonoBehaviour is already referenced by scene YAML; keep it in place.
public sealed class DungeonTestReloader : MonoBehaviour
{
    public void RegenerateDungeon()
    {
        Scene currentScene = SceneManager.GetActiveScene();
        if (currentScene.buildIndex < 0)
        {
            Debug.LogWarning("F9: current scene is not in Build Settings.");
            return;
        }
        if (ShowcaseSession.IsShowcaseScene(currentScene.name))
        {
            var builder = FindFirstObjectByType<DungeonBuilder>();
            if (builder == null) { Debug.LogWarning("F9: no procedural dungeon in this Showcase scene."); return; }
            var player = FindFirstObjectByType<PlayerController>();
            if (player == null || !player.TryGetComponent(out PlayerPersistence persistence) || !persistence.IsRestored ||
                PlayerSession.IsTransferring || !persistence.CanSave(out _))
            {
                Abyss.UI.AbyssHUD.Notify("Finish combat or movement before regenerating.");
                return;
            }
            PlayerSession.BeginTransfer(persistence.Capture());
            ScenePortal.ClearPendingSpawnId();
        }
        Debug.Log("F9: Regenerating dungeon...");
        Time.timeScale = 1f;
        SceneManager.LoadScene(currentScene.buildIndex);
    }
}
