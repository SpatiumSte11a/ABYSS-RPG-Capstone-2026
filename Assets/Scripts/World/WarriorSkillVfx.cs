using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum WarriorSkillAction { None, Whirlwind, FallingSword, Execution, ShieldBash, ShieldCharge }

// Reuses the game's original sword/shield sprites. No hit detection here: cells come from WeaponSkillArea.
public static class WarriorSkillVfx
{
    public static SpriteRenderer Sprite(Sprite sprite, Vector3 position, float height, string name)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        var view = go.AddComponent<SpriteRenderer>();
        view.sprite = sprite;
        view.sortingLayerName = "Effects";
        view.sortingOrder = 200;
        if (sprite.name.StartsWith("Shields_")) height *= sprite.rect.height / 17f;
        go.transform.localScale = Vector3.one * (height / Mathf.Max(.01f, sprite.bounds.size.y));
        return view;
    }
    // Keep the shield in front throughout the approach, not just at impact.
    public static IEnumerator ChargeApproach(WeaponSkillSettings settings, PlayerSkills owner, System.Collections.Generic.List<Vector3Int> path)
    {
        if (path.Count == 0) yield break;
        Vector3 direction = ((Vector3)(path[path.Count - 1] - owner.Player.CurrentCell)).normalized;
        GameObject shield = null;
        if (Application.isPlaying && settings.warriorShield != null)
        {
            shield = Sprite(settings.warriorShield, owner.transform.position + direction * .45f + Vector3.up * .25f, 1f, "Charging shield").gameObject;
            shield.transform.SetParent(owner.transform, true);
        }
        UnitAttackMotion.CancelFor(owner.Player);
        var body = owner.GetComponent<UnitImpactFeedback>();
        try
        {
            if (body != null) body.SetAttackPose(direction * .09f, -Mathf.Sign(direction.x) * 8f);
            if (owner.Stats != null && !owner.Stats.IsDead) yield return owner.Player.SkillCharge(path);
        }
        finally
        {
            if (body != null) body.SetAttackPose(Vector3.zero, 0);
            if (shield != null) Object.Destroy(shield);
        }
    }

    public static IEnumerator BeforeHit(WeaponSkillSettings s, PlayerSkills owner, List<Vector3Int> cells, Vector3Int selected)
    {
        if (!Application.isPlaying || owner == null) yield break;
        var visuals = new List<SpriteRenderer>();
        Vector3 origin = owner.transform.position;
        Vector3 direction = owner.Player.MovementGrid.GetCellCenterWorld(selected) - origin;
        direction.z = 0;
        if (direction.sqrMagnitude < .01f) direction = Vector3.right;
        direction.Normalize();
        if (s.warriorSequenceEffect != null)
        {
            bool execution = s.warriorAction == WarriorSkillAction.Execution;
            Vector3 point = execution ? owner.Player.MovementGrid.GetCellCenterWorld(selected) : origin;
            var effect = Object.Instantiate(s.warriorSequenceEffect, point, Quaternion.identity);
            effect.Play(execution ? point : point - direction, point, Color.white);
            if (s.warriorSequenceImpactTime > 0) yield return new WaitForSeconds(s.warriorSequenceImpactTime);
            if (owner != null && !owner.Stats.IsDead)
            {
                var camera = Object.FindAnyObjectByType<CameraFollow>();
                if (camera != null) camera.Shake(execution ? .11f : .06f, .18f);
            }
            yield break;
        }
        UnitImpactFeedback body = owner.GetComponent<UnitImpactFeedback>();
        try
        {
            if (s.warriorAction == WarriorSkillAction.ShieldBash || s.warriorAction == WarriorSkillAction.ShieldCharge)
            {
                if (s.warriorShield == null) yield break;
                var shield = Sprite(s.warriorShield, origin + direction * .45f + Vector3.up * .25f, 1f, "Warrior Shield Lunge");
                visuals.Add(shield);
                // Move only the rendered child and return it; logical movement is resolved after a successful push.
                bool charge = s.warriorAction == WarriorSkillAction.ShieldCharge;
                float duration = charge ? .10f : .32f;
                for (float t = 0; t < duration; t += Time.deltaTime)
                {
                    if (owner == null || owner.Stats.IsDead) yield break;
                    float kick = charge ? 1f - t / duration : Mathf.Sin(Mathf.PI * t / duration);
                    shield.transform.position = origin + direction * (.45f + kick * .45f) + Vector3.up * .25f;
                    if (body != null) body.SetAttackPose(direction * kick * .3f, 0);
                    yield return null;
                }
            }
            else if (s.warriorAction == WarriorSkillAction.Whirlwind)
            {
                if (s.warriorSword == null) yield break;
                if (s.swingEffect != null) Object.Instantiate(s.swingEffect, origin, Quaternion.identity).Play(origin, origin, Color.white);
                var sword = Sprite(s.warriorSword, origin, 1.3f * s.warriorSword.rect.height / 25f, "Whirling Sword"); visuals.Add(sword);
                for (float t = 0; t < .48f; t += Time.deltaTime)
                {
                    if (owner == null || owner.Stats.IsDead) yield break;
                    float angle = t / .48f * 720;
                    Vector3 radial = Quaternion.Euler(0, 0, angle) * Vector3.right;
                    sword.transform.position = origin + radial * .7f + Vector3.up * .25f;
                    sword.transform.rotation = Quaternion.Euler(0, 0, angle - 90);
                    yield return null;
                }
            }
            else if (s.warriorAction == WarriorSkillAction.FallingSword || s.warriorAction == WarriorSkillAction.Execution)
            {
                if (s.warriorSword == null) yield break;
                var landings = new List<Vector3>();
                foreach (Vector3Int cell in cells) landings.Add(owner.Player.MovementGrid.GetCellCenterWorld(cell));
                // One greatsword covers the two-tile cleave. Execution stamps a cross of swords.
                if (s.warriorAction == WarriorSkillAction.FallingSword && landings.Count > 1)
                {
                    Vector3 middle = Vector3.zero;
                    foreach (Vector3 point in landings) middle += point;
                    middle /= landings.Count;
                    landings.Clear(); landings.Add(middle);
                }
                for (int landing = 0; landing < landings.Count; landing++)
                {
                    Vector3 point = landings[landing];
                    float height = s.warriorAction == WarriorSkillAction.Execution && landing > 0 ? 1.4f : 2.6f;
                    var blade = Sprite(s.warriorSword, point + Vector3.up * (3f + height * .5f), height * s.warriorSword.rect.height / 25f, "Descending Sword");
                    blade.transform.rotation = Quaternion.Euler(0, 0, 180);
                    blade.color = new Color(1f, .94f, .77f);
                    visuals.Add(blade);
                }
                for (float t = 0; t < .4f; t += Time.deltaTime)
                {
                    if (owner == null || owner.Stats.IsDead) yield break;
                    float u = Mathf.Clamp01(t / .4f);
                    for (int i = 0; i < visuals.Count; i++)
                    {
                        float height = s.warriorAction == WarriorSkillAction.Execution && i > 0 ? 1.4f : 2.6f;
                        visuals[i].transform.position = landings[i] + Vector3.up * (height * .5f + 3f * (1f - u * u));
                    }
                    yield return null;
                }
                var camera = Object.FindAnyObjectByType<CameraFollow>();
                if (camera != null) camera.Shake(s.warriorAction == WarriorSkillAction.Execution ? .11f : .06f, .18f);
            }
        }
        finally
        {
            if (body != null) body.SetAttackPose(Vector3.zero, 0);
            foreach (var view in visuals) if (view != null) Object.Destroy(view.gameObject);
        }
    }
}
