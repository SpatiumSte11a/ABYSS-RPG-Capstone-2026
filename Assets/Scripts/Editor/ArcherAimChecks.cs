using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ArcherAimChecks
{
    private static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    public static void Run()
    {
        if (EditorApplication.isPlaying) throw new Exception("Stop Play Mode first.");
        int count = 0;
        void Check(bool value, string why) { count++; if (!value) throw new Exception("Archer aim: " + why); }
        var scene = EditorSceneManager.NewPreviewScene();
        var root = new GameObject("Archer aim checks"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
        var random = UnityEngine.Random.state;
        try
        {
            var owner = new GameObject("Caster"); owner.transform.SetParent(root.transform);
            var target = new GameObject("Target"); target.transform.SetParent(root.transform);
            var cameraObject = new GameObject("Camera"); cameraObject.transform.SetParent(root.transform);
            var camera = cameraObject.AddComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10); camera.orthographic = true;
            ArcherAimVfx Create(bool darkness)
            {
                var go = new GameObject("Aim", typeof(RectTransform)); go.transform.SetParent(root.transform);
                var vfx = go.AddComponent<ArcherAimVfx>();
                typeof(ArcherAimVfx).GetMethod("Setup", Private).Invoke(vfx, new object[]{owner.transform, target.transform, darkness, -1f});
                typeof(ArcherAimVfx).GetField("cam", Private).SetValue(vfx, camera);
                return vfx;
            }
            void Step(ArcherAimVfx vfx, float dt) => typeof(ArcherAimVfx).GetMethod("Step", Private).Invoke(vfx, new object[]{dt});
            float cameraSize = camera.orthographicSize;
            var precision = Create(false);
            Check(precision.transform.Find("Snipe Darkness") == null, "Precision has no full-screen shade");
            Check(precision.GetComponentInChildren<CanvasGroup>().blocksRaycasts == false, "Input not blocked");
            Check(precision.GetComponent<Canvas>().sortingOrder < 20, "Below HUD");
            Step(precision, .2f);
            var mark = (RectTransform)precision.transform.Find("Target Reticle");
            Check(mark != null && mark.childCount == 4, "Precision uses only four simple ticks");
            Check(Mathf.Approximately(camera.orthographicSize, cameraSize), "Precision does not zoom");
            var first = mark.position; target.transform.position = Vector3.right; Step(precision, .1f);
            Check(mark.position != first, "Marker follows target");
            precision.Cancel(); Check(precision == null, "Cancel removes precision marker");
            var snipe = Create(true); Step(snipe, .2f);
            Check(camera.orthographicSize < cameraSize, "Snipe zooms in during preparation");
            var shade = snipe.transform.Find("Snipe Darkness").GetComponent<UnityEngine.UI.Image>();
            Check(Mathf.Approximately(shade.color.a, .38f), "Snipe darkness fade-in");
            mark = (RectTransform)snipe.transform.Find("Target Reticle");
            Check(mark.childCount == 97, "No particles before hit");
            snipe.Release(Vector3.right); Step(snipe, .1f);
            Check(snipe.transform.Find("Snipe Launch Dust").childCount == 20, "Twenty firing-point dust particles");
            Check(owner.transform.position == Vector3.zero, "Recoil dust does not move gameplay position");
            snipe.Impact(); Check(mark.childCount == 145, "Forty-eight confirmed-hit particles");
            snipe.Impact(); Check(mark.childCount == 145, "No duplicate impact burst");
            snipe.Finish();
            Check(Mathf.Approximately((float)typeof(ArcherAimVfx).GetField("remaining", Private).GetValue(snipe), .55f), "Release cleanup does not truncate hit burst");
            Step(snipe, .1f); Check(((RectTransform)mark.GetChild(97)).anchoredPosition.magnitude > 8, "Particles travel outward");
            for (int particle = 97; particle < mark.childCount; particle++)
                Check(((RectTransform)mark.GetChild(particle)).anchoredPosition.x > 0, "Particles stay behind enemy along rightward shot");
            Step(snipe, .6f); Check(snipe == null, "Darkness and particles cleaned after impact");
            Check(Mathf.Approximately(camera.orthographicSize, cameraSize), "Impact returns original zoom");
            var miss = Create(true); miss.Finish(); Step(miss, .3f); Check(miss == null, "Miss fades without particles");
            var cancel = Create(true); owner.SetActive(false); Step(cancel, .01f); Check(cancel == null, "Inactive caster clears darkness");
            Check(Mathf.Approximately(camera.orthographicSize, cameraSize), "Cancellation restores original zoom");
            owner.SetActive(true);
            var visual = new GameObject("Visual"); visual.transform.SetParent(owner.transform);
            var feedback = owner.AddComponent<UnitImpactFeedback>();
            typeof(UnitImpactFeedback).GetField("visual", Private).SetValue(feedback, visual.transform);
            typeof(UnitImpactFeedback).GetMethod("Awake", Private).Invoke(feedback, null);
            var player = owner.AddComponent<PlayerController>();
            var motion = owner.AddComponent<UnitAttackMotion>();
            typeof(UnitAttackMotion).GetField("impactFeedback", Private).SetValue(motion, feedback);
            UnitAttackMotion.PlaySniperFor(player, Vector3.right);
            var offset = (Vector3)typeof(UnitAttackMotion).GetField("peakOffset", Private).GetValue(motion);
            Check(offset.x <= -.55f, "Snipe recoil at least 0.55 units backward");
            typeof(UnitImpactFeedback).GetMethod("Step", Private).Invoke(feedback, new object[]{0f});
            Check(visual.transform.localPosition.x < -.5f && owner.transform.position == Vector3.zero, "Visual only, gameplay position unchanged");
            typeof(UnitAttackMotion).GetMethod("Step", Private).Invoke(motion, new object[]{.5f});
            typeof(UnitImpactFeedback).GetMethod("Step", Private).Invoke(feedback, new object[]{0f});
            Check(visual.transform.localPosition == Vector3.zero, "Recoil returns to rest");
            Check(UnityEngine.Random.state.Equals(random), "Visuals preserve combat RNG");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(scene); UnityEngine.Random.state = random; }
        Debug.Log("ARCHER_AIM_CHECKS_PASS: " + count);
    }
}

