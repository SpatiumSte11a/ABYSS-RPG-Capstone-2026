
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Abyss.UI;

public sealed class ABYSS_DebugTeleportF12 : MonoBehaviour
{
    private static ABYSS_DebugTeleportF12 instance;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStaticState()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null)
            return;

        GameObject helper = new GameObject("ABYSS Debug Teleport - F12");

        instance = helper.AddComponent<ABYSS_DebugTeleportF12>();

        DontDestroyOnLoad(helper);
    }

    private void LateUpdate()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if (keyboard == null ||
            mouse == null ||
            !keyboard.f12Key.wasPressedThisFrame)
            return;

        Debug.Log("DEBUG F12: Key detected");

        Scene scene = SceneManager.GetActiveScene();

        if (Time.timeScale <= 0f ||
            PlayerInputLock.IsLocked ||
            QuestEndingScreen.IsOpen ||
            AbyssHUD.HasOpenWindow ||
            AbyssHUD.BlocksGameplayInput ||
            UIDragIcon.IsDragging)
        {
            Debug.Log("F12: Close the current window first");
            return;
        }

        PlayerController player =
            FindFirstObjectByType<PlayerController>();

        TurnManager turns = TurnManager.Instance;

        if (player == null ||
            !player.isActiveAndEnabled ||
            player.gameObject.scene != scene ||
            turns == null ||
            !turns.CanPlayerAct ||
            player.IsActing)
        {
            Notify("F12: Wait until the player is ready");
            return;
        }

        if (!player.TryGetComponent<UnitStats>(out var stats) ||
            stats.IsDead)
            return;

        if (player.TryGetComponent<PlayerPersistence>(out var persistence) &&
            !persistence.IsRestored)
            return;

        if (player.TryGetComponent<AthleticsRuntime>(out var athletics) &&
            athletics.BlocksPlayerInput)
            return;

        var grid = player.MovementGrid;
        var camera = player.MovementCamera;

        if (grid == null ||
            camera == null ||
            player.MovementFloor == null ||
            player.MovementWalls == null)
        {
            Debug.LogWarning("F12: Movement references are missing");
            return;
        }

        Vector2 screen = mouse.position.ReadValue();

        if (!camera.pixelRect.Contains(screen))
            return;

        Vector3 world = camera.ScreenToWorldPoint(
            new Vector3(
                screen.x,
                screen.y,
                -camera.transform.position.z));

        Vector3Int target = grid.WorldToCell(world);

        if (target == player.CurrentCell)
            return;

        if (!player.IsWalkableCell(target) ||
            EnemyController.GetEnemyAtCell(target) != null)
        {
            Notify("F12: Target cell is blocked");
            return;
        }

        foreach (NpcBase npc in
                 FindObjectsByType<NpcBase>(
                     FindObjectsInactive.Exclude,
                     FindObjectsSortMode.None))
        {
            if (npc.gameObject.scene == scene &&
                npc.HomeCell == target)
            {
                Notify("F12: Target cell is occupied by an NPC");
                return;
            }
        }

        player.CancelAutoMovement();
        player.PlaceAtCell(target);

        if (athletics != null)
            athletics.ResetActionOrigin();

        camera.GetComponent<CameraFollow>()?.ReturnToPlayer();

        foreach (FogOfWar fog in
                 FindObjectsByType<FogOfWar>(
                     FindObjectsInactive.Exclude,
                     FindObjectsSortMode.None))
        {
            if (fog.gameObject.scene != scene)
                continue;

            fog.BindPlayer(player);
            fog.RefreshForAction();
        }

        turns.EndPlayerTurn();

        Notify("DEBUG F12: Teleported to " + target);
    }

    private static void Notify(string message)
    {
        Debug.Log(message);
        AbyssHUD.Notify(message);
    }
}
