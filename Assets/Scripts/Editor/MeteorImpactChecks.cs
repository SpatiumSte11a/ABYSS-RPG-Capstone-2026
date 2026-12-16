using System;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using Abyss.UI;

// 운석 연출 설정과 카메라 흔들림이 추적 좌표·자유 이동·전투 난수에 영향을 주지 않는지 검사한다.
public static class MeteorImpactChecks
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static int checks;
    static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception("Meteor impact check failed: " + message);
    }
    static void Call(CameraFollow follow, string method) => typeof(CameraFollow).GetMethod(method, Private).Invoke(follow, null);
    static void Set(CameraFollow follow, string name, object value) => typeof(CameraFollow).GetField(name, Private).SetValue(follow, value);
    static Vector3 Offset(CameraFollow follow) => (Vector3)typeof(CameraFollow).GetField("shakeOffset", Private).GetValue(follow);

    [MenuItem("Abyss UI/Validate Meteor Impact")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode first.");
        checks = 0;
        var skill = AssetDatabase.LoadAssetAtPath<UISkillData>("Assets/Data/Skills/Mage/MeteorShower.asset");
        var settings = skill.fireball;
        Check(skill.range == 5 && skill.areaRadius == 1 && skill.manaCost == 24 && skill.cooldownTurns == 8 &&
              settings.impactDamage == 50 && settings.wisPercentPerPoint == 1 && settings.missileCount == 1 && settings.meteorHeight == 5,
              "damage, area, costs and height unchanged");
        Check(settings.groundDamage == 0 && settings.burnDamage == 0 && settings.groundPrefab == null && settings.burnPrefab == null,
              "visual impact does not add a damaging ground effect");
        var flight = new SerializedObject(settings.missilePrefab);
        float speed = flight.FindProperty("speed").floatValue;
        Check(Mathf.Approximately(speed, 3.2f) && settings.meteorPortalPrefab != null && settings.meteorHorizontalOffset == 2.5f && settings.meteorFallDuration == 0.9f &&
              Mathf.Approximately(settings.missilePrefab.Duration(Vector3.zero, new Vector3(2.5f, 5, 0), settings.meteorFallDuration), 0.9f) &&
              flight.FindProperty("launchAngleRange").vector2Value == Vector2.zero, "diagonal portal fall preserves0.9s timing");
        Check(settings.cameraShakeDistance == .125f && settings.cameraShakeDuration == .32f, "meteor impact shake settings");
        Check(AssetDatabase.GetAssetPath(settings.impactPrefab) == "Assets/Prefabs/Effects/Skills/MeteorImpact.prefab", "dedicated impact, no shared arrow effect");
        var impact = new SerializedObject(settings.impactPrefab);
        var frames = impact.FindProperty("frames");
        Check(frames.arraySize == 8 && impact.FindProperty("framesPerSecond").floatValue == 16 &&
              !impact.FindProperty("projectile").boolValue && !impact.FindProperty("directedProjectile").boolValue &&
              !impact.FindProperty("alignToDirection").boolValue, "eight stationary impact frames, half a second");
        for (int i = 0; i < frames.arraySize; i++)
        {
            var frame = frames.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
            var importer = frame != null ? AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(frame)) as TextureImporter : null;
            Check(frame != null && frame.rect.width == 32 && frame.rect.height == 32 && importer != null &&
                  importer.filterMode == FilterMode.Point && importer.spritePixelsPerUnit == 32 && !importer.mipmapEnabled,
                  "native32 impact frame " + i);
        }
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Meteor camera validation"); root.SetActive(false);
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        var random = UnityEngine.Random.state;
        try
        {
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(root.transform);
            var target = new GameObject("Target"); target.transform.SetParent(root.transform);
            Vector3 baseline = new Vector3(4, 6, -10);
            cameraObject.transform.position = baseline; target.transform.position = new Vector3(4, 6, 0);
            var follow = cameraObject.AddComponent<CameraFollow>();
            follow.SetTarget(target.transform);
            var rng = UnityEngine.Random.state;
            follow.Shake(.125f, 10f); Set(follow, "shakeElapsed", .06f); Call(follow, "LateUpdate");
            Vector3 offset = Offset(follow);
            Check(offset.z == 0 && Mathf.Abs(offset.x) <= .125f && Mathf.Abs(offset.y) <= .125f, "camera-only bounded XY displacement");
            Check(Mathf.Approximately(offset.x * 32, Mathf.Round(offset.x * 32)) &&
                  Mathf.Approximately(offset.y * 32, Mathf.Round(offset.y * 32)), "whole-pixel displacement");
            Check(UnityEngine.Random.state.Equals(rng), "screen shake does not consume combat random numbers");
            Set(follow, "shakeElapsed", 100f); Call(follow, "LateUpdate");
            Check((cameraObject.transform.position - baseline).sqrMagnitude < .000001f, "no position drift after expiry");

            Set(follow, "followTarget", false);
            follow.Shake(.125f, 10f); Set(follow, "shakeElapsed", .08f); Call(follow, "LateUpdate");
            Vector3 pan = new Vector3(2, -1, 0); cameraObject.transform.position += pan;
            Set(follow, "shakeElapsed", 100f); Call(follow, "LateUpdate");
            Check((cameraObject.transform.position - baseline - pan).sqrMagnitude < .000001f, "free camera movement is preserved");

            follow.Shake(.125f, 10f); Set(follow, "shakeElapsed", .06f); Call(follow, "LateUpdate");
            Call(follow, "OnDisable");
            Check((cameraObject.transform.position - baseline - pan).sqrMagnitude < .000001f && Offset(follow) == Vector3.zero,
                  "disabling removes the temporary offset");
            follow.Shake(.125f, 10f); Set(follow, "shakeElapsed", .06f); Call(follow, "LateUpdate");
            target.transform.position = new Vector3(9, 12, 0); follow.SetTarget(target.transform);
            Check(cameraObject.transform.position == new Vector3(9, 12, -10) && Offset(follow) == Vector3.zero,
                  "changing targets clears shake before snapping");
        }
        finally
        {
            UnityEngine.Random.state = random;
            UnityEngine.Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene);
        }
        Debug.Log("METEOR_IMPACT_CHECKS_PASS: " + checks + " checks; no Play Mode.");
    }
}
