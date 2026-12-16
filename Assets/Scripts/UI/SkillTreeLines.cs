using UnityEngine;
using UnityEngine.UI;

namespace Abyss.UI
{
    // 같은 탭 안에서 선행 스킬과 다음 스킬을 선으로 잇는다.
    // 어떤 선을 그릴지는 각 스킬 에셋의 Prerequisites로 정해지고, 노드를 옮기면 선도 따라간다.
    // 노드보다 먼저(위쪽에) 두어야 선이 노드 뒤에 그려진다.
    [ExecuteAlways]
    public sealed class SkillTreeLines : MaskableGraphic
    {
        [SerializeField] private SkillNodeView[] nodes = System.Array.Empty<SkillNodeView>();
        [SerializeField, Min(1)] private float thickness = 3f;
        [Tooltip("두 스킬을 모두 배웠을 때 선 색")]
        [SerializeField] private Color learnedColor = new Color(0.73f, 0.55f, 1f);
        [SerializeField] private Color lockedColor = new Color(0.32f, 0.3f, 0.42f);
        [Tooltip("둘 중 하나만 고르는 변형(replaces)으로 가는 선. 고른 변형은 배우면 learnedColor가 된다")]
        [SerializeField] private Color exclusiveColor = new Color(0.95f, 0.6f, 0.25f);

        [Header("Hub (optional)")]
        [Tooltip("여러 가지가 모였다가 다시 갈라지는 지점 (예: 체술의 Final Tier 상자). 비워 두면 허브 선을 그리지 않는다")]
        [SerializeField] private RectTransform hub;
        [Tooltip("허브로 모이는 노드 (예: 각 가지의 마지막 스킬). 배우면 그 선이 learnedColor가 된다")]
        [SerializeField] private SkillNodeView[] hubInputs = System.Array.Empty<SkillNodeView>();
        [Tooltip("허브에서 갈라지는 노드 (예: 최종 단계 스킬). 들어오는 노드 중 하나를 배우고 이 노드도 배우면 learnedColor가 된다")]
        [SerializeField] private SkillNodeView[] hubOutputs = System.Array.Empty<SkillNodeView>();

        private PlayerSkills skills;

        public void Refresh(PlayerSkills owner)
        {
            skills = owner;
            SetVerticesDirty();
        }

        // 편집 중 노드를 옮기면 선을 다시 그린다. 실행 중에는 Refresh로만 다시 그린다.
        private void Update()
        {
            if (!Application.isPlaying) SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            foreach (SkillNodeView to in nodes)
            {
                if (to == null || to.Skill == null) continue;
                foreach (UISkillData required in to.Skill.prerequisites)
                {
                    SkillNodeView from = Find(required);
                    if (from == null) continue;
                    bool learned = skills != null && skills.IsLearned(required) && skills.IsLearned(to.Skill);
                    bool exclusive = to.Skill.replaces == required;
                    AddLine(mesh, Center(from), Center(to), learned ? learnedColor : exclusive ? exclusiveColor : lockedColor);
                }
            }

            AddHubLines(mesh);
        }

        // 들어오는 노드 → 허브 → 나가는 노드. 어떤 스킬을 배울 수 있는지는 스킬 에셋의 Any Prerequisites가 정한다(여기는 그림만)
        private void AddHubLines(VertexHelper mesh)
        {
            if (hub == null) return;

            Vector2 hubCenter = rectTransform.InverseTransformPoint(hub.TransformPoint(hub.rect.center));
            bool anyInputLearned = false;
            foreach (SkillNodeView input in hubInputs)
            {
                if (input == null || input.Skill == null) continue;
                bool learned = skills != null && skills.IsLearned(input.Skill);
                anyInputLearned |= learned;
                AddLine(mesh, Center(input), hubCenter, learned ? learnedColor : lockedColor);
            }

            foreach (SkillNodeView output in hubOutputs)
            {
                if (output == null || output.Skill == null) continue;
                bool learned = anyInputLearned && skills.IsLearned(output.Skill);
                AddLine(mesh, hubCenter, Center(output), learned ? learnedColor : lockedColor);
            }
        }

        private SkillNodeView Find(UISkillData skill)
        {
            if (skill == null) return null;
            foreach (SkillNodeView node in nodes)
            {
                if (node != null && node.Skill == skill) return node;
            }
            return null;
        }

        private Vector2 Center(SkillNodeView node)
        {
            RectTransform rect = (RectTransform)node.transform;
            return rectTransform.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
        }

        private void AddLine(VertexHelper mesh, Vector2 from, Vector2 to, Color lineColor)
        {
            Vector2 side = Vector2.Perpendicular((to - from).normalized) * (thickness * 0.5f);
            int start = mesh.currentVertCount;
            mesh.AddVert(from - side, lineColor, Vector2.zero);
            mesh.AddVert(from + side, lineColor, Vector2.zero);
            mesh.AddVert(to + side, lineColor, Vector2.zero);
            mesh.AddVert(to - side, lineColor, Vector2.zero);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
