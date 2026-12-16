using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Abyss.UI.Editor
{
    // Abyss UI > Validate Impact Feedback (Edit Mode)
    // 맞은 순간 연출(UnitImpactFeedback): 반응 조건, 멈춤/밀림 시간, 위치·Animator 속도 복구, 안개 속 숨김, 프리팹 연결을 확인한다.
    // 별도 편집 장면의 임시 오브젝트만 쓰고 Play Mode는 쓰지 않는다. 시간은 Step을 직접 불러 진행한다.
    public static class ImpactFeedbackChecks
    {
        private const string SmallImpactPath = "Assets/Prefabs/Effects/Skills/Weapon/SmallImpact.prefab";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        private const float Pixel = 1f / 32f;
        private static int checks;

        private static void Check(bool value, string message)
        {
            checks++;
            if (!value) throw new Exception("Impact feedback check failed: " + message);
        }

        private static void Call(object target, string method, params object[] args) =>
            target.GetType().GetMethod(method, Private).Invoke(target, args);

        private static void Set(UnityEngine.Object target, string field, UnityEngine.Object value)
        {
            var data = new SerializedObject(target);
            data.FindProperty(field).objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static UnityEngine.Object Get(UnityEngine.Object target, string field) =>
            new SerializedObject(target).FindProperty(field).objectReferenceValue;

        private static bool Same(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 1e-10f;

        [MenuItem("Abyss UI/Validate Impact Feedback (Edit Mode)")]
        public static void Run()
        {
            if (EditorApplication.isPlaying) throw new Exception("Exit Play Mode before validating.");
            checks = 0;
            CheckPrefabs();

            var scene = EditorSceneManager.NewPreviewScene();
            int effectsBefore = Resources.FindObjectsOfTypeAll<SkillEffectView>().Length;
            try
            {
                UnitImpactFeedback Make(string name, float x, float animatorSpeed)
                {
                    var root = new GameObject(name);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                    root.transform.position = new Vector3(x, 0f, 0f);
                    var visual = new GameObject("Visual");
                    visual.transform.SetParent(root.transform, false);
                    var sprite = visual.AddComponent<SpriteRenderer>();
                    var animator = visual.AddComponent<Animator>();
                    animator.speed = animatorSpeed;
                    var hop = root.AddComponent<UnitHop>();
                    Set(hop, "visual", visual.transform);
                    var feedback = root.AddComponent<UnitImpactFeedback>();
                    Set(feedback, "visual", visual.transform);
                    Set(feedback, "sprite", sprite);
                    Set(feedback, "animator", animator);
                    Set(feedback, "hop", hop);
                    Set(feedback, "impactEffect", AssetDatabase.LoadAssetAtPath<SkillEffectView>(SmallImpactPath));
                    Call(hop, "Awake");
                    Call(feedback, "Awake");
                    return feedback;
                }

                // 원래 멈춰 있던(속도 0) 공격자와 속도 0.5인 대상. 되돌릴 때 1로 바꾸면 안 된다
                var attacker = Make("Attacker", -1f, 0f);
                var target = Make("Target", 0f, 0.5f);
                Transform visual = target.transform.GetChild(0);
                Animator targetAnimator = visual.GetComponent<Animator>();
                Animator attackerAnimator = attacker.GetComponentInChildren<Animator>();
                UnitHop hop = target.GetComponent<UnitHop>();
                void Step(UnitImpactFeedback feedback, float seconds) => Call(feedback, "Step", seconds);
                void Report(CombatResult result, int applied) => UnitImpactFeedback.Report(attacker, target, result, applied, true);
                bool Untouched() => !target.IsPlaying && !attacker.IsPlaying && targetAnimator.speed == 0.5f &&
                    attackerAnimator.speed == 0f && Same(visual.localPosition, Vector3.zero);

                // ---- 반응하지 않는 경우 ----
                Report(new CombatResult(), 0);
                Check(Untouched(), "miss: no hold, no recoil");
                Report(new CombatResult { dodged = true }, 0);
                Check(Untouched(), "dodge: no hold, no recoil");
                Report(new CombatResult { hit = true, damage = 0 }, 0);
                Check(Untouched(), "plain zero damage: no reaction");
                Report(null, 0);
                Check(Untouched(), "legacy attack with 0 applied: no reaction");

                // ---- 완전히 막음: 멈춤만, 밀림 없음 ----
                Report(new CombatResult { hit = true, blocked = true, damage = 0 }, 0);
                Check(target.IsPlaying && targetAnimator.speed == 0f && attacker.IsPlaying, "full block: target and attacker hold");
                Step(target, 0.03f);
                Check(Same(visual.localPosition, Vector3.zero), "full block: no movement during hold");
                Step(target, 0.03f);
                Check(!target.IsPlaying && targetAnimator.speed == 0.5f && Same(visual.localPosition, Vector3.zero),
                    "full block: ends after hold, speed 0.5 restored, never moved");
                Step(attacker, 0.1f);
                Check(!attacker.IsPlaying && attackerAnimator.speed == 0f, "attacker speed restored to exactly 0 (not forced to 1)");

                // ---- 일반 명중: 바로 밀림 → 밀린 채 멈춤 → 제자리 ----
                Vector3 kick = new Vector3(2f * Pixel, 0f, 0f); // 공격자(왼쪽) 반대쪽으로 2px
                Report(new CombatResult { hit = true, damage = 5 }, 5);
                Check(targetAnimator.speed == 0f && Same(visual.localPosition, kick), "hit: kicked 2px and held at the same instant");
                Step(target, 0.03f);
                Check(targetAnimator.speed == 0f && Same(visual.localPosition, kick), "hit: displaced pose kept during hold");
                Step(target, 0.02f);
                float pushed = visual.localPosition.x;
                Check(targetAnimator.speed == 0.5f && pushed > 0f && pushed <= kick.x + 1e-5f && visual.localPosition.y == 0f,
                    "hit: returning after hold, speed restored (" + pushed + ")");
                Check(Mathf.Abs(pushed / Pixel - Mathf.Round(pushed / Pixel)) < 1e-3f, "hit: offset snapped to whole pixels");
                Step(target, 0.08f);
                Check(visual.localPosition.x < pushed, "hit: moves back toward rest");

                // 밀리는 중에 다시 맞음: 하나만 다시 시작(밀림이 쌓이지 않음), 원래 속도(0.5)를 유지
                Report(new CombatResult { hit = true, critical = true, damage = 9 }, 9);
                Check(targetAnimator.speed == 0f && Same(visual.localPosition, new Vector3(3f * Pixel, 0f, 0f)),
                    "re-hit during recoil: fresh critical kick (3px), not added to the old one");
                Report(new CombatResult { hit = true, damage = 5 }, 5);
                Check(Same(visual.localPosition, kick), "re-hit during hold: replaced, not accumulated");
                Step(target, 0.01f);
                Report(new CombatResult { hit = true, critical = true, damage = 9 }, 9);
                Step(target, 0.046f);
                float critical = visual.localPosition.x;
                Check(critical > 2f * Pixel - 1e-5f && critical <= 3f * Pixel + 1e-5f, "critical: at most 1px further (" + critical + ")");
                Step(target, 0.2f);
                Check(!target.IsPlaying && targetAnimator.speed == 0.5f && Same(visual.localPosition, Vector3.zero),
                    "repeated hits: one feedback, exact speed and position restored");

                // ---- 깡총 뛰는 중: UnitHop 위치 위에 더하고 쌓이지 않는다 ----
                typeof(UnitHop).GetProperty("HeightRatio").SetValue(hop, 1f);
                Call(hop, "ApplyHeight");
                Vector3 hopPose = hop.VisualPosition;
                Check(hopPose.y > 0f && Same(visual.localPosition, hopPose), "hop pose written");
                Report(new CombatResult { hit = true, damage = 5 }, 5);
                Step(target, 0.05f);
                for (int frame = 0; frame < 5; frame++)
                {
                    Call(hop, "ApplyHeight"); // 이동 코드가 매 프레임 다시 쓰는 것과 같다
                    Step(target, 0.01f);
                    Check(visual.localPosition.y == hopPose.y && visual.localPosition.x >= 0f && visual.localPosition.x <= 2f * Pixel + 1e-5f,
                        "hop + recoil composes without accumulating (frame " + frame + ")");
                }
                Step(target, 0.2f);
                Check(Same(visual.localPosition, hopPose), "after recoil: exact hop pose");
                typeof(UnitHop).GetProperty("HeightRatio").SetValue(hop, 0f);
                Call(hop, "ApplyHeight");

                // ---- 중간에 꺼짐: 바로 원래대로 ----
                Report(new CombatResult { hit = true, damage = 5 }, 5);
                Call(target, "OnDisable");
                Check(!target.IsPlaying && targetAnimator.speed == 0.5f && Same(visual.localPosition, Vector3.zero),
                    "disabled during hold: speed and position restored");
                Report(new CombatResult { hit = true, damage = 5 }, 5);
                Step(target, 0.05f);
                Call(target, "OnDisable");
                Check(!target.IsPlaying && Same(visual.localPosition, Vector3.zero), "disabled during recoil: position restored");
                Step(attacker, 0.2f);

                // ---- 숨겨진 유닛: 아무것도 하지 않는다 ----
                var targetSprite = visual.GetComponent<SpriteRenderer>();
                targetSprite.enabled = false;
                Report(new CombatResult { hit = true, damage = 5 }, 5);
                Check(!target.IsPlaying && targetAnimator.speed == 0.5f, "renderer hidden: no reaction");
                targetSprite.enabled = true;

                // 연출 도중 안개 속으로 숨으면 다음 프레임에 바로 원래대로 (멈춘 채로 숨어 있지 않음)
                Report(new CombatResult { hit = true, damage = 5 }, 5);
                targetSprite.enabled = false;
                Step(target, 0.01f);
                Check(!target.IsPlaying && targetAnimator.speed == 0.5f && Same(visual.localPosition, Vector3.zero),
                    "hidden mid-feedback: finished and restored");
                targetSprite.enabled = true;
                Step(attacker, 0.2f);

                // 적은 안개 판정(IsVisibleToPlayer)을 따른다. 플레이어·안개가 없는 편집 장면에서는 보이지 않는 적이다
                var hidden = Make("Hidden enemy", 1f, 1f);
                hidden.gameObject.AddComponent<EnemyController>();
                Call(hidden, "Awake");
                UnitImpactFeedback.Report(attacker, hidden, new CombatResult { hit = true, damage = 5 }, 5, true);
                Check(!hidden.IsPlaying && hidden.GetComponentInChildren<Animator>().speed == 1f, "fog-hidden enemy: no reaction");

                // 편집 모드에서는 명중 효과 오브젝트를 만들지 않는다
                Check(Resources.FindObjectsOfTypeAll<SkillEffectView>().Length == effectsBefore, "no impact effect instantiated in edit mode");

                Debug.Log("IMPACT_FEEDBACK_CHECKS_PASS (" + checks + " checks)");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        // UnitHitFlash가 있는 모든 프리팹(플레이어 + 적)에 UnitImpactFeedback이 한 개씩 같은 Visual로 연결돼 있는지
        private static void CheckPrefabs()
        {
            var impact = AssetDatabase.LoadAssetAtPath<SkillEffectView>(SmallImpactPath);
            Check(impact != null, "SmallImpact prefab exists");
            var units = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(prefab => prefab != null && prefab.GetComponent<UnitHitFlash>() != null).ToArray();
            Check(units.Length == 16, "16 unit prefabs with UnitHitFlash (found " + units.Length + ")");
            foreach (GameObject unit in units)
            {
                var feedbacks = unit.GetComponents<UnitImpactFeedback>();
                Check(feedbacks.Length == 1 && unit.GetComponents<UnitHitFlash>().Length == 1, unit.name + ": one feedback, one flash");
                var feedback = feedbacks[0];
                Transform visual = unit.transform.Find("Visual");
                var hop = unit.GetComponent<UnitHop>();
                Check(visual != null && Get(feedback, "visual") == visual && hop != null && Get(hop, "visual") == visual,
                    unit.name + ": Visual shared with UnitHop");
                Check(Get(feedback, "hop") == hop && Get(feedback, "sprite") == Get(unit.GetComponent<UnitHitFlash>(), "sprite") &&
                      Get(feedback, "sprite") == visual.GetComponent<SpriteRenderer>(), unit.name + ": hop and sprite wired");
                Check(Get(feedback, "animator") == visual.GetComponent<Animator>() && Get(feedback, "impactEffect") == impact,
                    unit.name + ": animator and SmallImpact wired");
            }
        }
    }
}
