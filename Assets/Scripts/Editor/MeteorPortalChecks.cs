using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;

// 공중 마법진의 열림·통과·닫힘 순서와 운석 전용 비행 시간을 편집 모드에서 검사한다.
public static class MeteorPortalChecks
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Meteor portal check failed: " + message);
    }
    [MenuItem("Abyss UI/Validate Meteor Portal")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode first.");
        checks = 0;
        var settings = AssetDatabase.LoadAssetAtPath<FireballSettings>("Assets/GameData/Balance/MeteorShowerSettings.asset");
        var prefab = settings.meteorPortalPrefab;
        Check(prefab != null && settings.meteorHorizontalOffset == 2.5f && settings.meteorFallDuration == 0.9f, "portal and diagonal fall configured");
        Check(prefab.GetComponent<FireballMissileView>() == null, "portal is visual only, no flight controller");
        var source = new SerializedObject(prefab); var frames = source.FindProperty("frames");
        Check(frames.arraySize == 8 && source.FindProperty("framesPerSecond").floatValue == 16, "eight portal phases at16fps");
        for (int i = 0; i < frames.arraySize; i++)
        {
            var sprite = frames.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
            var importer = sprite != null ? AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sprite)) as TextureImporter : null;
            Check(sprite != null && sprite.rect.width == 64 && sprite.rect.height == 32 && importer != null &&
                  importer.spritePixelsPerUnit == 32 && importer.filterMode == FilterMode.Point && !importer.mipmapEnabled,
                  "native64x32 portal frame " + i);
        }
        Check(Mathf.Approximately(settings.missilePrefab.Duration(Vector3.zero, new Vector3(1, 2, 0), 0.9f), 0.9f) &&
              Mathf.Approximately(settings.missilePrefab.Duration(Vector3.zero, new Vector3(4, 6, 0), 0.9f), 0.9f),
              "camera-adjusted origins preserve the same slow flight time");
        var normal = AssetDatabase.LoadAssetAtPath<FireballMissileView>("Assets/Prefabs/Effects/Skills/FireballMissile.prefab");
        Check(Mathf.Approximately(normal.Duration(Vector3.zero, Vector3.right * 6), 1), "normal fireball still flies at6 units per second");

        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Meteor portal validation"); root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        FireballSettings legacy = null;
        IEnumerator routine = null;
        try
        {
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(root.transform);
            var camera = cameraObject.AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 5; camera.aspect = 16f / 9f;
            camera.transform.position = new Vector3(0, 0, -10);
            var position = typeof(DelayedMeteorStrike).GetMethod("PortalPosition", BindingFlags.Static | BindingFlags.NonPublic);
            Vector3 Spawn(Vector3 target, FireballSettings config) => (Vector3)position.Invoke(null, new object[] { target, config, camera });
            Vector3 rightGoal = new Vector3(2, 0, 0), leftGoal = new Vector3(-2, 0, 0);
            Vector3 right = Spawn(rightGoal, settings), left = Spawn(leftGoal, settings);
            Check(right.x < rightGoal.x && right.y > rightGoal.y && left.x > leftGoal.x && left.y > leftGoal.y, "portal appears on the upper diagonal toward the screen center");
            Vector3 viewport = camera.WorldToViewportPoint(right);
            Check(viewport.x >= .12f && viewport.x <= .88f && viewport.y <= .861f && right.z == rightGoal.z,
                  "normal portal position fits the camera without moving the target or Z plane");
            legacy = ScriptableObject.CreateInstance<FireballSettings>();
            Check(Spawn(Vector3.zero, legacy) == Vector3.up * 5, "unconfigured legacy meteor keeps its original vertical origin");

            var portal = UnityEngine.Object.Instantiate(prefab, root.transform);
            var data = new SerializedObject(portal);
            var visual = data.FindProperty("visual").objectReferenceValue as SpriteRenderer;
            var configuredFrames = data.FindProperty("frames");
            routine = (IEnumerator)typeof(MeteorPortalView).GetMethod("Start", Private).Invoke(portal, null);
            for (int i = 0; i <= 4; i++)
                Check(routine.MoveNext() && !portal.IsOpen && visual.sprite == configuredFrames.GetArrayElementAtIndex(i).objectReferenceValue,
                      "opening frame before ready " + i);
            Check(routine.MoveNext() && portal.IsOpen && visual.sprite == configuredFrames.GetArrayElementAtIndex(4).objectReferenceValue,
                  "portal becomes ready only after fully opening");
            portal.Release();
            Check(routine.MoveNext() && routine.Current is WaitForSeconds, "exit delay lets the meteor pass through");
            Check(routine.MoveNext() && visual.sprite == configuredFrames.GetArrayElementAtIndex(6).objectReferenceValue, "closing ring after release");
            Check(routine.MoveNext() && visual.sprite == configuredFrames.GetArrayElementAtIndex(7).objectReferenceValue, "last embers after closure");
        }
        finally
        {
            (routine as IDisposable)?.Dispose();
            if (legacy != null) UnityEngine.Object.DestroyImmediate(legacy);
            UnityEngine.Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene);
        }
        Debug.Log("METEOR_PORTAL_CHECKS_PASS: " + checks + " checks; no Play Mode.");
    }
}
