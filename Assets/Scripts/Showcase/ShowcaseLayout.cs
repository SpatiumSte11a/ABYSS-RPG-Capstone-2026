using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Tilemaps;

// HUB-only setup. Keep the old serialized fields so existing scenes do not lose
// references when replacing the original static-zone layout.
[DefaultExecutionOrder(10000)]
public sealed class ShowcaseLayout : MonoBehaviour
{
    [Serializable]
    public sealed class PortalPair
    {
        public string zoneName;
        public Transform hubPortal;
        public Transform zonePortal;
    }
    public Grid grid;
    public Tilemap floor, walls, props, opaqueProps, fogMap;
    public EntitySpawner spawner;
    public FogOfWar fog;
    public CameraFollow cameraFollow;
    public Transform hubCenter;
    public Transform npcs;
    public PortalPair[] pairs;
    public Tilemap[] artMaps;
    [Min(0)] public int initialGold = 1000000;
    [Min(0)] public int initialSkillPoints = 250;
    [Min(0)] public int initialAttributePoints = 100;
    public bool grantDemoResources = true;
    public ScenePortal dungeonPortal;
    public DungeonFloorSelectSettings selectorSettings;
    public int ActiveZone { get; private set; } = -1;
    public bool Ready { get; private set; }
    private TilemapRenderer fogRenderer;

    private void Awake()
    {
        if (gameObject.scene.name != "Showcase") { enabled = false; return; }
        // Do not call StartNewGame: a prologue or previous dungeon may have
        // supplied a valid snapshot (including the selected class).
        if (dungeonPortal != null) dungeonPortal.enabled = false;
    }

    private IEnumerator Start()
    {
        if (grid == null || floor == null || walls == null || spawner == null ||
            dungeonPortal == null || selectorSettings == null)
        {
            Debug.LogError("[Showcase] Missing HUB references. Run the Stage 2 installer.", this);
            yield break;
        }
        DungeonCellRules.Rebuild(props, opaqueProps);
        fogRenderer = fogMap != null ? fogMap.GetComponent<TilemapRenderer>() : null;
        if (fogRenderer != null) fogRenderer.enabled = false;
        while (spawner.CurrentPlayer == null) yield return null;
        var player = spawner.CurrentPlayer;
        var persistence = player.GetComponent<PlayerPersistence>();
        if (persistence == null) { Debug.LogError("[Showcase] PlayerPersistence missing.", this); yield break; }
        while (!persistence.IsRestored) yield return null;

        if (!ShowcaseSession.HubInitialized)
        {
            if (grantDemoResources)
            {
                if (player.TryGetComponent(out PlayerProgression progression))
                    progression.Restore(PlayerProgression.MaxLevel, 0, initialSkillPoints);
                if (player.TryGetComponent(out CharacterAttributes attributes))
                    attributes.GrantAttributePoints(Mathf.Max(0, initialAttributePoints - attributes.AttributePoints));
                PlayerGold.Restore(initialGold);
            }
            QuestLog.Restore(new List<QuestState>());
            DemoDungeonFlowState.ResetRun();
            ShowcaseSession.MarkHubInitialized();
        }
        if (player.TryGetComponent(out UnitStats stats)) stats.RestoreResources(int.MaxValue, int.MaxValue);
        // Refresh retry baseline after the one-time grant and HUB healing.
        PlayerSession.CompleteArrival(persistence.Capture());
        if (fog != null) { fog.BindPlayer(player); fog.RefreshForAction(); }

        // Reuse the exact original selector UI. The campaign's Resources asset
        // is not modified. Attach has no custom-settings overload in this revision.
        // Fail closed if a future selector changes its private settings field.
        var field = typeof(DungeonFloorSelect).GetField("settings", BindingFlags.Instance | BindingFlags.NonPublic);
        if (field == null || field.FieldType != typeof(DungeonFloorSelectSettings))
        { Debug.LogError("[Showcase] Selector API changed; portal remains disabled.", this); yield break; }
        if (selectorSettings.floors == null || selectorSettings.floors.Length == 0)
        { Debug.LogError("[Showcase] Selector asset is empty.", this); yield break; }
        var selector = DungeonFloorSelect.Attach(dungeonPortal, spawner);
        if (selector == null) { Debug.LogError("[Showcase] Original selector could not attach.", this); yield break; }
        try { field.SetValue(selector, selectorSettings); }
        catch (Exception ex) { selector.enabled = false; dungeonPortal.enabled = false; Debug.LogException(ex, this); }
        if (!selector.enabled || !ReferenceEquals(field.GetValue(selector), selectorSettings))
        { selector.enabled = false; dungeonPortal.enabled = false; yield break; }
        Ready = true;
        Debug.Log("[Showcase] HUB ready. Original floor selector; separate settings; session preserved.", this);
    }
    private void LateUpdate() { if (fogRenderer != null) fogRenderer.enabled = false; }
}
